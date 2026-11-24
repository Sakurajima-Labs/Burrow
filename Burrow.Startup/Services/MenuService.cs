using System.Collections.ObjectModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class MenuService : IMenuService
{
    private readonly ApplicationLifecycleManager _lifecycleManager;
    private readonly IDialogService _dialogService;
    private readonly IAwsService _awsService;

    public event Action? RequestQuit;
    public event Action<string, string>? RequestMessage;

    // TODO this service is getting a bit messy, need to split it off so it doesn't callback from MenuViewFactory
    // Maybe make a MenuService and MenuAction handler?
    public MenuService(ApplicationLifecycleManager lifecycleManager, IDialogService dialogService, IAwsService awsService)
    {
        _lifecycleManager = lifecycleManager;
        _dialogService = dialogService;
        _awsService = awsService;
    }
    

    public void HandleMainMenuSelection(MainMenuOptions option)
    {
        switch (option)
        {
            case MainMenuOptions.OpenSsmTunnels:
                _lifecycleManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
                break;

            case MainMenuOptions.ModifySsmTunnelConfigurations:
                _lifecycleManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
                break;

            case MainMenuOptions.ProgramOptions:
                _lifecycleManager.NavigateTo(ProgramOptionsSubMenu.ToggleAutoReconnect);
                break;

            case MainMenuOptions.Exit:
                RequestQuit?.Invoke();
                break;

            default:
                RequestMessage?.Invoke("Selection", $"Selected: {option}");
                break;
        }
    }

    // TODO clean this up and implement properly
    public void HandleAwsProfileSelection(string profileName)
    {
        _ = AuthenticateAndConnectAsync(profileName);
    }
    
    private async Task AuthenticateAndConnectAsync(string profileName)
    {
        try
        {
            _dialogService.ShowMessageDebug("Authentication", $"Checking credentials for profile '{profileName}'...");
        
            // Non-blocking call that prompts SSO login if needed
            await _awsService.EnsureCredentialsAsync(profileName, cancellationToken: CancellationToken.None);

            _dialogService.ShowMessageDebug("Success", $"Authenticated successfully as '{profileName}'!");
            
        }
        catch (Exception ex)
        {
            _dialogService.ShowMessageDebug("Authentication Failed", ex.Message);
        }
    }

    public void HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu option)
    {
        RequestMessage?.Invoke("SubMenu Action", $"Selected: {option}");
    }

    public void HandleProgramSubMenuSelection(ProgramOptionsSubMenu option)
    {
        RequestMessage?.Invoke("SubMenu Action", $"Selected: {option}");
    }

    public void ShowAbout()
    {
        _dialogService.ShowAboutInfo();
    }

}
