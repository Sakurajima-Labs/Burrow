using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Services;

public class TunnelManagerService : ITunnelManagerService
{
    private readonly ConcurrentDictionary<string, IProcessHandle> _tunnels = new();
    private readonly IProcessRunner _processRunner;
    private readonly TimeSpan _startupProbeWindow;
    private readonly TimeSpan _startupPollInterval;
    public event Action<string>? TunnelExited;

    public TunnelManagerService(
        IProcessRunner? processRunner = null,
        TimeSpan? startupProbeWindow = null,
        TimeSpan? startupPollInterval = null)
    {
        _processRunner = processRunner ?? new ProcessRunner();
        _startupProbeWindow = startupProbeWindow ?? TimeSpan.FromSeconds(5);
        _startupPollInterval = startupPollInterval ?? TimeSpan.FromMilliseconds(250);
    }
    
    public bool IsTunnelActive(string tunnelName) => 
    _tunnels.TryGetValue(tunnelName, out var process) && !process.HasExited;


    public async Task<IReadOnlyDictionary<string, TunnelSpawnResult>> SpawnTunnelConnections(string selectedAwsProfile, List<SsmConnectionConfiguration> ssmConnectionConfigurations)
    {
        var spawns = ssmConnectionConfigurations.ToDictionary(c => c.Name, c => SpawnTunnelConnection(selectedAwsProfile,c));
        var results = await Task.WhenAll(spawns.Values);
        return spawns.Keys
            .Zip(results, (name, result) => (name, result))
            .ToDictionary(x => x.name, x => x.result);
    }
    

    public async Task<TunnelSpawnResult> SpawnTunnelConnection(string selectedAwsProfile, SsmConnectionConfiguration ssmConnection)
    {
        await CloseTunnelConnection(ssmConnection.Name); // Close and restart upon every attempt for a fresh/reset connection

        var startupOutput = new StringBuilder();
        var localInstanceId = ssmConnection.BastianInstanceId;
        try
        {
            if (ssmConnection.UseAsgTagsForPairing)
            {
                var resolveInstanceCommand = InstanceResolver.BuildResolveEc2InstanceIdByAsgTagsCommand(selectedAwsProfile, ssmConnection);

                var (stsCode, stsOutput) = await _processRunner.RunAsync("aws", resolveInstanceCommand, CancellationToken.None);
                if (stsCode == 0)
                {
                    var deserialisedIds = JsonSerializer.Deserialize<List<string>>(stsOutput) ?? [];

                    if (deserialisedIds.Count > 0)
                    {
                        // Pick a random index. Having set logic might screw us over in the future if we keep connecting to an Instance having issues
                        // Random pick at least helps to avoid consecutive failures
                        int randomIndex = Random.Shared.Next(deserialisedIds.Count);
                        localInstanceId = deserialisedIds[randomIndex];
                    }
                    else
                    {
                        return TunnelSpawnResult.AsFailure($"Config has connect by AsgTags enabled & failed to resolve InstanceId from ASG tags: {stsOutput}");
                    }
                }
                else
                {
                    return TunnelSpawnResult.AsFailure($"Config has connect by AsgTags enabled & unexpected error occured when attempting to resolve InstanceId, output: {stsOutput}");
                }
            }
            
            var process = _processRunner.StartLongRunning("aws", BuildConnectionCommand(selectedAwsProfile,ssmConnection, localInstanceId ), line =>
            {

                lock (startupOutput)
                {
                    if (startupOutput.Length < 4096)
                    {
                        startupOutput.AppendLine(line); // bounded, for error reporting only
                    }
                }
            });

            // Probe: failure modes (port in use, bad creds, unreachable target)
            // all exit fast, so a process still alive after the window is up.
            var startedAt = Environment.TickCount64;
            while (!process.HasExited && Environment.TickCount64 - startedAt < _startupProbeWindow.TotalMilliseconds)
            {
                await Task.Delay(_startupPollInterval);
            }
            // Process immediate crashes
            if (process.HasExited)
            {
                string capturedOutput = string.Empty;

                lock (startupOutput)
                {
                    capturedOutput = startupOutput.ToString().Trim();
                }

                var error = startupOutput.Length == 0
                    ? $"Tunnel exited with code {process.ExitCode} before becoming ready."
                    : capturedOutput;

                process.Dispose();
                return TunnelSpawnResult.AsFailure(error);
            }

            
            var registered = process;
            _tunnels.TryAdd(ssmConnection.Name, registered);
            registered.Exited += (_, _) =>
            {
                if (_tunnels.TryGetValue(ssmConnection.Name, out var current)
                    && current == registered
                    && _tunnels.TryRemove(new KeyValuePair<string, IProcessHandle>(ssmConnection.Name, registered)))
                {
                    registered.Dispose();
                    TunnelExited?.Invoke(ssmConnection.Name);
                }
            };
            return TunnelSpawnResult.AsSuccess();
        }
        catch (Exception ex)
        {
            return TunnelSpawnResult.AsFailure(ex.Message);
        }
    }

    public Task CloseTunnelConnection(string connectionName)
    {
        if (_tunnels.TryRemove(connectionName, out var process))
        {
            process.Kill();
        }
        return Task.CompletedTask;
    }

    public Task CloseAllTunnels()
    {
        foreach (var (name, process) in _tunnels)
        {
            if (_tunnels.TryRemove(name, out var p))
            {
                p.Kill();
            }
        }
        return Task.CompletedTask;
    }
    


    private string[] BuildConnectionCommand(string selectedAwsProfile,SsmConnectionConfiguration ssmConnection, string instanceId)
    {
        return
        [
            "ssm",
            "start-session",
            "--target", instanceId,
            "--document-name", "AWS-StartPortForwardingSessionToRemoteHost",
            "--parameters", BuildCommandParameters(ssmConnection),
            "--region", ssmConnection.Region,
            "--profile", selectedAwsProfile
        ];
    }

    private string BuildCommandParameters(SsmConnectionConfiguration ssmConnection)
    {
        return $$"""{"host":["{{ssmConnection.DatabaseUrl}}"],"portNumber":["{{ssmConnection.DatabaseRemotePort}}"],"localPortNumber":["{{ssmConnection.DatabaseLocalPort}}"]}""";
    }
}