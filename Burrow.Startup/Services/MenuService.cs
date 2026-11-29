using System.ComponentModel.DataAnnotations;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;

namespace Burrow.Startup.Services;

public class MenuService : IMenuService
{
    private readonly IDialogService _dialogService;
    private readonly IAwsService _awsService;
    private CancellationTokenSource? _activeCancellationTokenSource;
    private readonly ISsmConnectionConfigurationManager _configManager;
    private readonly IMenuNavigationManager _navigationManager;
    private readonly IApplicationStateManager _applicationStateManager;
    private readonly ITunnelManagerService _tunnelManagerService;
    private readonly IProcessRunner _processRunner;
    
    public MenuService(
        IDialogService dialogService,
        IAwsService awsService,
        ISsmConnectionConfigurationManager configManager,
        IMenuNavigationManager navigationManager,
        IApplicationStateManager applicationStateManager,
        ITunnelManagerService tunnelManagerService,
        IProcessRunner? processRunner = null)
    {
        _dialogService = dialogService;
        _awsService = awsService;
        _configManager = configManager;
        _navigationManager = navigationManager;
        _applicationStateManager = applicationStateManager;
        _tunnelManagerService = tunnelManagerService;
        _processRunner = processRunner ?? new ProcessRunner();
    }
    
    public string GetConfigFileLocation()
    {
        return _configManager.GetConfigFileLocation();
    }
    
    public void HandleAwsProfileSelection(string profileName)
    {
        _ = AuthenticateAndConnectAsync(profileName);
    }
    
    private async Task AuthenticateAndConnectAsync(string profileName)
    {
        _activeCancellationTokenSource?.Dispose();
        _activeCancellationTokenSource = new CancellationTokenSource();
        try
        {
            _dialogService.ShowStatus("Authentication", $"Checking credentials for profile '{profileName}'... \n Please do not close this window");
            
            await _awsService.EnsureCredentialsAsync(profileName, _activeCancellationTokenSource.Token);
            _applicationStateManager.SetSelectedAwsProfileName(profileName);
            _dialogService.CloseStatus();
            _dialogService.ShowAlert("Success", $"Authenticated successfully as '{profileName}'!");
            _navigationManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);
        }
        catch (OperationCanceledException)
        {
            _dialogService.CloseStatus();
            _dialogService.ShowAlert("Authentication Cancelled", "Authentication was cancelled by the user.");
        }
        catch (Exception ex)
        {
            _dialogService.CloseStatus();
            _dialogService.ShowAlert("Authentication Failed", ex.Message);
        }
        finally
        {
            _activeCancellationTokenSource?.Dispose();
            _activeCancellationTokenSource = null;
        }
    }

    public async Task OnAddNewConfigurationSubmitted(SsmConnectionConfiguration config)
    { 
        
        var context = new ValidationContext(config);
        var results = new List<ValidationResult>();
        
        if (config.UseAsgTagsForPairing == true)
        {
            var errorMessage = string.Empty;
            if (config.AsgTags.Count != 0)
            {
                config.AsgTags = config.AsgTags.ToDictionary(
                    kvp => kvp.Key.Trim(),
                    kvp => kvp.Value.Trim());
            
                var emptyKeys = config.AsgTags
                    .Where(kvp => string.IsNullOrEmpty(kvp.Key) || string.IsNullOrEmpty(kvp.Value))
                    .Select(kvp => kvp.Key).ToList();

                if (emptyKeys.Count != 0)
                {
                    errorMessage = $"Asg Tags with the following Keys are not valid: {string.Join(", ", emptyKeys)}";
                }

            }
            else
            {
                errorMessage = $"Asg Tags are required for this config type";
            }

            if (errorMessage != string.Empty)
            {
                ValidationResult error = new ValidationResult(errorMessage);
                results.Add(error);
            }
        }
        else
        {
            if (string.IsNullOrEmpty(config.BastianInstanceId))
            {
                ValidationResult error = new ValidationResult(" \"Mandatory BastionId is not provided for this config type\"");
                results.Add(error);
            }
        }
        
        bool isValid = Validator.TryValidateObject(config, context, results, validateAllProperties: true);


        if (!isValid || results.Count > 0)
        {
            string errorMessage = string.Join("\n", results.Select(r => r.ErrorMessage));
            _dialogService.ShowAlert("Validation Error", errorMessage);
            return;
        }
        
        try
        {
            await _configManager.AddOrUpdateTunnelConfigurationAsync(config, null);
            _dialogService.ShowAlert("Success", $"Tunnel configuration '{config.Name}' added successfully!");
            _navigationManager.Pop();
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to save configuration: {ex.Message}");
        }
    }

    public async Task OnEditConfigurationSubmitted(SsmConnectionConfiguration config)
    { 
        var context = new ValidationContext(config);
        var results = new List<ValidationResult>();
        
        if (config.UseAsgTagsForPairing == true)
        {
            var errorMessage = string.Empty;
            if (config.AsgTags.Count != 0)
            {
                config.AsgTags = config.AsgTags.ToDictionary(
                    kvp => kvp.Key.Trim(),
                    kvp => kvp.Value.Trim());
            
                var emptyKeys = config.AsgTags
                    .Where(kvp => string.IsNullOrEmpty(kvp.Key) || string.IsNullOrEmpty(kvp.Value))
                    .Select(kvp => kvp.Key).ToList();

                if (emptyKeys.Count != 0)
                {
                    errorMessage = $"Asg Tags with the following Keys are not valid: {string.Join(", ", emptyKeys)}";
                }

            }
            else
            {
                errorMessage = $"Asg Tags are required for this config type";
            }

            if (errorMessage != string.Empty)
            {
                ValidationResult error = new ValidationResult(errorMessage);
                results.Add(error);
            }
        }        
        else
        {
            if (string.IsNullOrEmpty(config.BastianInstanceId))
            {
                ValidationResult error = new ValidationResult(" \"Mandatory BastionId is not provided for this config type\"");
                results.Add(error);
            }
        }
        
        bool isValid = Validator.TryValidateObject(config, context, results, validateAllProperties: true);

        if (!isValid || results.Count > 0)
        {
            string errorMessage = string.Join("\n", results.Select(r => r.ErrorMessage));
            _dialogService.ShowAlert("Validation Error", errorMessage);
            return;
        }
        
        try
        { 
            var originalName = _applicationStateManager.GetPendingEditConfiguration()?.Name;
            await _configManager.AddOrUpdateTunnelConfigurationAsync(config, originalName);
            _applicationStateManager.ClearPendingEditConfiguration();
            _dialogService.ShowAlert("Success", $"Tunnel configuration '{config.Name}' updated successfully!");
            _navigationManager.Pop();
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to save configuration: {ex.Message}");
        }
    }

    public async Task OnConfirmSsmConfigurationChanges(SsmConnectionConfiguration config)
    {
        var context = new ValidationContext(config);
        var results = new List<ValidationResult>();
        
        bool isValid = Validator.TryValidateObject(config, context, results, validateAllProperties: true);

        if (!isValid)
        {
            string errorMessage = string.Join("\n", results.Select(r => r.ErrorMessage));
            _dialogService.ShowAlert("Validation Error", errorMessage);
            return;
        }

        await Task.CompletedTask;
    }

    public async Task OnDeleteConfigurationSubmitted(string configTunnelName)
    {
        if (string.IsNullOrEmpty(configTunnelName))
        {
            return;
        }

        bool confirmed = _dialogService.ShowConfirm(
            "Confirm Deletion",
            $"Are you sure you want to delete the tunnel configuration '{configTunnelName}'?",
            "Delete",
            "Cancel"
            );

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _configManager.RemoveTunnelConfigurationAsync(configTunnelName);
            _dialogService.ShowAlert("Success", $"Tunnel configuration '{configTunnelName}' deleted successfully!");
            _navigationManager.Pop();
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to delete configuration: {ex.Message}");
        }
    }

    public async Task HandleKillAllTunnels()
    {
        var dialogOption = _dialogService.ShowConfirm("Kill all tunnels", "Are you sure you want to kill all tunnels?", "Kill", "Cancel");

        if (!dialogOption)
        {
            return;
        }

        await _tunnelManagerService.CloseAllTunnels();
        _applicationStateManager.ClearTunnelStates();
        _dialogService.ShowAlert("Tunnels Killed", "Tunnels have been successfully closed");
    }

    public async Task HandleKillTunnel(string tunnelName)
    {
        var dialogOption = _dialogService.ShowConfirm("Kill tunnel", $"Are you sure you want to kill the tunnel '{tunnelName}'?", "Kill", "Cancel");

        if (!dialogOption)
        {
            return;
        }
        await _tunnelManagerService.CloseTunnelConnection(tunnelName);
        _applicationStateManager.ClearTunnel(tunnelName);
        _dialogService.ShowAlert("Tunnel Killed", $"Tunnel '{tunnelName}' has been successfully closed");
    }

    public async Task CheckDependencyInstallation()
    {
        List<string> errorMessages = new List<string>();
        try
        {
            _dialogService.ShowStatus("Checking Dependencies installed",
                "Checking system to ensure third party packages (AWS CLI, Granted & Session Manager Plugin) are installed on the system... Please wait");
            var (awsCliStsCode, awsCliStsOutput) = await _processRunner.RunAsync("aws", ["--version"]);
            if (awsCliStsCode != 0)
            {
                errorMessages.Add("AWS CLI is not installed or not in the system path.");
            }

            var (grantedStsCode, grantedStsOutput) = await _processRunner.RunAsync("granted", ["-v"]);
            if (grantedStsCode != 0)
            {
                errorMessages.Add("Granted is not installed or not in the system path.");
            }

            var (ssmStsCode, ssmStsOutput) = await _processRunner.RunAsync("session-manager-plugin", []);
            if (ssmStsCode != 0)
            {
                errorMessages.Add("Session Manager Plugin is not installed or not in the system path.");
            }
        }
        catch (Exception ex)
        {
            errorMessages.Add($"Unexpected error checking dependencies: {ex.Message}");
        }
        finally
        {
            _dialogService.CloseStatus();
        }
        
        if (errorMessages.Any())
        {

            _dialogService.ShowAlert("Checking Dependencies installed", string.Join("\n", errorMessages));
        }
        else
        {
            _dialogService.ShowAlert("System Package Requirements",
                "All required third party packages are installed!");
        }
    }

    public bool TryCancelActiveOperation()
    {
        if (_activeCancellationTokenSource != null && !_activeCancellationTokenSource.IsCancellationRequested)
        {
            _activeCancellationTokenSource.Cancel();
            return true;
        }
        return false;
    }

    public async Task HandleToggleAutoReconnect()
    {
        try
        {
            _configManager.Config.AutoReconnect = !_configManager.Config.AutoReconnect;
            await _configManager.SaveFullConfigAsync();
            var state = _configManager.Config.AutoReconnect ? "Enabled" : "Disabled";
            _dialogService.ShowAlert("Program Options", $"Auto Reconnect is now {state}");
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to update Auto Reconnect setting: {ex.Message}");
        }
    }
    
    
}
