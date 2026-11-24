using System.Collections.ObjectModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class MenuHandler : IMenuHandler
{
    private readonly ApplicationStateManager _stateManager;
    private readonly IDialogService _dialogService;

    private CancellationTokenSource? _activeCancellationTokenSource;
    public event Action? RequestQuit;
    public event Action<string, string>? RequestMessage;

    // Maybe make a MenuService and MenuAction handler?
    public MenuHandler(ApplicationStateManager stateManager, IDialogService dialogService)
    {
        _stateManager = stateManager;
        _dialogService = dialogService;
    }

    public bool TryCancelActiveOperation()
    {
        if (_activeCancellationTokenSource != null && !_activeCancellationTokenSource.IsCancellationRequested)
        {
            _activeCancellationTokenSource.Cancel();
            return true; // Active Operation was canceled
        }

        return false; // No active operation running
    }


    public void HandleMainMenuSelection(MainMenuOptions option)
    {
        switch (option)
        {
            case MainMenuOptions.OpenSsmTunnels:
                _stateManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
                break;

            case MainMenuOptions.ModifySsmTunnelConfigurations:
                _stateManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration);
                break;

            case MainMenuOptions.ProgramOptions:
                _stateManager.NavigateTo(ProgramOptionsSubMenu.ToggleAutoReconnect);
                break;

            case MainMenuOptions.Exit:
                RequestQuit?.Invoke();
                break;

            default:
                RequestMessage?.Invoke("Selection", $"Selected: {option}");
                break;
        }
    }
    
    public void HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu option)
    {
        switch (option)
        {
            case ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration:
                _stateManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
                break;
            case ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration:
                RequestMessage?.Invoke("SubMenu Action", $"Selected: {option}");
                break;
            case ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration:
                _stateManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);
                break;
            default:
                RequestMessage?.Invoke("Selection", $"Selected: {option}");
                break;
        }
    }

    public void HandleProgramSubMenuSelection(ProgramOptionsSubMenu option)
    {
        RequestMessage?.Invoke("SubMenu Action", $"Selected: {option}");
    }
    
    public void ShowAbout()
    {
        _dialogService.ShowAboutInfo();
    }
    
    public void OpenConfigFileLocation()
    {
        _stateManager.GetConfigFileLocation();
        ProcessHelper.OpenInShell(_stateManager.GetConfigFileLocation());
    }
    

}
