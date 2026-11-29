using System.Collections.Concurrent;
using System.Diagnostics;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Services;


// Service Layer for Interacting with Granted as well as AWS CLI and AWS SSM Manager Plugin
// Granted helps with AWS Profile Management/Session refresh
// https://github.com/fwdcloudsec/granted
public class AwsService : IAwsService
{
    // Ensures only 1 authentication attempt runs at a time across concurrent threads/tasks
    private readonly SemaphoreSlim _authLock = new(1, 1);
    private readonly ITunnelManagerService _tunnelManagerService;
    private readonly ISsmConnectionConfigurationManager _ssmConnectionConfigurationManager;
    private readonly IDialogService _dialogService;
    private readonly IMenuNavigationManager _menuNavigationManager;
    private readonly IApplicationStateManager _applicationStateManager;
    private readonly IProcessRunner _processRunner;
    private readonly string _awsConfigPath;
    private readonly TimeSpan _reconnectDelay;
    
    private const int MaxReconnectAttempts = 3;
    private static readonly TimeSpan DefaultReconnectDelay = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<string, (string? Profile, SsmConnectionConfiguration Config, int Attempts)> _spawnSpecs = new();
    
    public AwsService(ITunnelManagerService tunnelManagerService, ISsmConnectionConfigurationManager ssmConnectionConfigurationManager, 
        IDialogService dialogService, IMenuNavigationManager menuNavigationManager, IApplicationStateManager applicationStateManager,
        IProcessRunner? processRunner = null, string? awsConfigPath = null, TimeSpan? reconnectDelay = null)
    {
        _tunnelManagerService = tunnelManagerService;
        _ssmConnectionConfigurationManager = ssmConnectionConfigurationManager;
        _dialogService = dialogService;
        _menuNavigationManager = menuNavigationManager;
        _applicationStateManager = applicationStateManager;
        _processRunner = processRunner ?? new ProcessRunner();
        _awsConfigPath = awsConfigPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aws", "config");
        _reconnectDelay = reconnectDelay ?? DefaultReconnectDelay;
        
        _tunnelManagerService.TunnelExited += name => _ = HandleTunnelExitedAsync(name);
    }
    
    public IReadOnlyList<string> GetAwsProfileNames()
    {
        var configPath = _awsConfigPath;

        var profiles = new List<string> { "default" };

        if (!File.Exists(configPath))
        {
            return profiles;
        }

        try
        {
            foreach (var rawLine in File.ReadLines(configPath))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[profile ", StringComparison.OrdinalIgnoreCase) && line.EndsWith(']'))
                {
                    var name = line[9..^1].Trim();
                    if (!string.IsNullOrWhiteSpace(name) && !profiles.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        profiles.Add(name);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // TODO
            throw new NotImplementedException($"Error when attempting to read AWS config: {ex.Message}");
        }

        return profiles;
    }

    public async Task EnsureCredentialsAsync(string profile, CancellationToken cancellationToken = default)
    {
        await _authLock.WaitAsync(cancellationToken);
        try
        {
            var (stsCode, stsOutput) = await _processRunner.RunAsync("aws", ["sts", "get-caller-identity", "--profile", profile], cancellationToken);
            if (stsCode == 0)
            {
                return; // Credentials valid
            }
            
            // Token expired -> Trigger SSO Login (opens browser)
            var (loginCode, loginOutput) = await _processRunner.RunAsync("aws", ["sso", "login", "--profile", profile], cancellationToken);
            if (loginCode != 0)
            {
                throw new InvalidOperationException($"AWS SSO login failed: {loginOutput}");
            }

            // Re-verify after login
            var (recheckCode, recheckOutput) = await _processRunner.RunAsync("aws", ["sts", "get-caller-identity", "--profile", profile], cancellationToken);
            if (recheckCode != 0)
            {
                throw new InvalidOperationException($"Credentials still invalid after SSO login: {recheckOutput}");
            }
        }
        finally
        {
            _authLock.Release();
        }
    }
    
    public async Task HandleOpenSsmTunnels(List<string> profiles)
    {
        if (profiles.Count == 0)
        {
            _dialogService.ShowAlert("No Tunnels Selected", "Please mark at least one tunnel to open");
            return;
        }
        var connectionProfiles = _ssmConnectionConfigurationManager.GetTunnelConfigurationsById(profiles);
        var awsProfile = _applicationStateManager.GetSelectedAwsProfileName();

        if (string.IsNullOrEmpty(awsProfile))
        {
            _dialogService.ShowAlert("No Aws Profile Found", "Failed to get config matching the selected profile name");
            return;
        }

        foreach (var config in connectionProfiles)
        {
            _spawnSpecs[config.Name] = (awsProfile, config, 0);
            _applicationStateManager.UpdateTunnelState(config.Name, TunnelStateStatus.Connecting, localPort: config.DatabaseLocalPort);
        }
        _dialogService.ShowStatus("Connecting", $"Opening SSM tunnels for the following profiles '{MappingExtensions.ConvertListToString(profiles)}'... \n Please do not close this window");

        try
        {
            var results = await _tunnelManagerService.SpawnTunnelConnections(awsProfile, connectionProfiles);


            foreach (var result in results)
            {
                _applicationStateManager.UpdateTunnelState(result.Key,
                    result.Value.IsSuccess ? TunnelStateStatus.Connected : TunnelStateStatus.Failed,
                    detail: result.Value.IsSuccess ? null : result.Value.ErrorMessage);
            }

            _dialogService.CloseStatus();
            await HandlePostTunnelOpen(results);
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to spawn tunnel connections: {ex.Message}");
        }
        finally
        {
            _dialogService.CloseStatus();
        }
    }

    private async Task HandlePostTunnelOpen(IReadOnlyDictionary<string, TunnelSpawnResult> results)
    {
        _dialogService.ShowAlert("Open Tunnel Results",_dialogService.BuildPostTunnelOpenMessasge(results));
        _menuNavigationManager.ResetToRoot();
    }

    private async Task HandleTunnelExitedAsync(string name)
    {
        try
        {
            // Not tracked, deliberately closed. Avoid reconnecting
            if (!_applicationStateManager.TunnelStates.ContainsKey(name))
            {
                _spawnSpecs.TryRemove(name, out _);
                return;
            }

            if (!_spawnSpecs.TryGetValue(name, out var connectionConfig) || string.IsNullOrWhiteSpace(connectionConfig.Profile))
            {
                return;
            }

            if (!_ssmConnectionConfigurationManager.Config.AutoReconnect)
            {
                _spawnSpecs.TryRemove(name, out _);
                _applicationStateManager.ClearTunnel(name);
                return;
            }

            await Task.Delay(_reconnectDelay);

            // Bounded retry loop so a tunnel that dies on startup 
            // doesn't hammer forever. Fresh Process.Exited for a successful respawn
            // arrives later and starts its own attempt sequence (Attempts reset on success).
            for (var attempt = connectionConfig.Attempts; attempt < MaxReconnectAttempts; attempt++)
            {
                // User closed the tunnel mid-reconnect
                if (!_applicationStateManager.TunnelStates.ContainsKey(name))
                {
                    _spawnSpecs.TryRemove(name, out _);
                    return;
                }

                _spawnSpecs[name] = (connectionConfig.Profile, connectionConfig.Config, attempt + 1);
                _applicationStateManager.UpdateTunnelState(name, TunnelStateStatus.Reconnecting);

                var result = await _tunnelManagerService.SpawnTunnelConnection(connectionConfig.Profile, connectionConfig.Config);

                if (result.IsSuccess)
                {
                    _spawnSpecs[name] = (connectionConfig.Profile, connectionConfig.Config, 0);
                    _applicationStateManager.UpdateTunnelState(name, TunnelStateStatus.Connected);
                    return;
                }

                await Task.Delay(_reconnectDelay);
            }

            _spawnSpecs.TryRemove(name, out _);
            _applicationStateManager.UpdateTunnelState(name, TunnelStateStatus.Disconnected,
                detail: $"{connectionConfig.Config.Name} could not be reconnected after {MaxReconnectAttempts} attempts.");
        }
        catch (Exception ex)
        {
            _applicationStateManager.UpdateTunnelState(name, TunnelStateStatus.Disconnected, ex.Message);
        }
    }
}