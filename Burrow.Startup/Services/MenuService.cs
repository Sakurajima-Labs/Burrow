using System.ComponentModel.DataAnnotations;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;

namespace Burrow.Startup.Services;

public class MenuService : IMenuService
{
    private readonly IDialogService _dialogService;
    private readonly IAwsService _awsService;
    private CancellationTokenSource _activeCancellationTokenSource;
    private readonly ApplicationStateManager _stateManager;
    
    public MenuService(IDialogService dialogService, IAwsService awsService, ApplicationStateManager stateManager)
    {
        _dialogService = dialogService;
        _awsService = awsService;
        _activeCancellationTokenSource = new CancellationTokenSource();
        _stateManager = stateManager;
    }
    
    public string GetConfigFileLocation()
    {
        return _stateManager.GetConfigFileLocation();
    }
    
    // TODO clean this up and implement properly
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

            _dialogService.CloseStatus();
            _dialogService.ShowAlert("Success", $"Authenticated successfully as '{profileName}'!");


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

    // TODO Add validation and stuff here
    // Fix Error handling and stuff
    public async Task OnAddNewConfigurationSubmitted(SsmConnectionConfiguration config)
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
        
        try
        { 
            await _stateManager.AddOrUpdateTunnelConfigurationAsync(config);
            _dialogService.ShowAlert("Success", $"Tunnel configuration '{config.Name}' added successfully!");
            _stateManager.GoBack();
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to save configuration: {ex.Message}");
        }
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
            await _stateManager.RemoveTunnelConfigurationAsync(configTunnelName);
            _dialogService.ShowAlert("Success", $"Tunnel configuration '{configTunnelName}' deleted successfully!");
            _stateManager.GoBack();
        }
        catch (Exception ex)
        {
            _dialogService.ShowAlert("Error", $"Failed to delete configuration: {ex.Message}");
        }
    }
}