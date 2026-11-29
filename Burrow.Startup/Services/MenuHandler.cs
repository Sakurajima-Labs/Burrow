using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class MenuHandler : IMenuHandler
{
    private readonly IMenuNavigationManager _navigationManager;
    private readonly ISsmConnectionConfigurationManager _configManager;
    private readonly IApplicationStateManager _editContext;
    private readonly IDialogService _dialogService;
    private readonly IMenuService _menuService;
    private readonly IProcessRunner _processRunner;
    
    public event Action? RequestQuit;
    public event Action<string, string>? RequestMessage;

    public MenuHandler(
        IMenuNavigationManager navigationManager,
        ISsmConnectionConfigurationManager configManager,
        IApplicationStateManager editContext,
        IDialogService dialogService, 
        IMenuService menuService,
        IProcessRunner? processRunner = null)
    {
        _navigationManager = navigationManager;
        _configManager = configManager;
        _editContext = editContext;
        _dialogService = dialogService;
        _menuService = menuService;
        _processRunner = processRunner ?? new ProcessRunner();
    }

    public bool TryCancelActiveOperation()
    {
        return _menuService.TryCancelActiveOperation();
    }

    public void HandleMainMenuSelection(MainMenuOptions option)
    {
        switch (option)
        {
            case MainMenuOptions.OpenSsmTunnels:
                _navigationManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
                break;

            case MainMenuOptions.ModifySsmTunnelConfigurations:
                _navigationManager.NavigateTo(SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu);
                break;
            
            case MainMenuOptions.CloseAllTunnels:
                _menuService.HandleKillAllTunnels();
                break;

            case MainMenuOptions.ProgramOptions:
                _navigationManager.NavigateTo(ProgramOptionsSubMenu.ToggleAutoReconnect);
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
                _editContext.ClearPendingEditConfiguration();
                _navigationManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
                break;
            case ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration:
                _navigationManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration);
                break;
            case ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration:
                _navigationManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);
                break;
            default:
                RequestMessage?.Invoke("Selection", $"Selected: {option}");
                break;
        }
    }
    
    public async Task HandleNavigateToEditConfiguration(string configName)
    {
        var ssmConfig = _configManager.Config.SsmConnectionConfigurations
            .FirstOrDefault(c => c.Name == configName);
        _editContext.SetPendingEditConfiguration(ssmConfig);
        _navigationManager.NavigateTo(SsmConfigurationScreenOptions.EditSsmConfiguration);
        await Task.CompletedTask;
    }

    public void HandleProgramSubMenuSelection(ProgramOptionsSubMenu option)
    {
        switch (option)
        {
            case ProgramOptionsSubMenu.ToggleAutoReconnect:
                _ = _menuService.HandleToggleAutoReconnect();
                break;
            default:
                RequestMessage?.Invoke("SubMenu Action", $"Selected: {option}");
                break;
        }
    }

    public void HandleAddSsmConfigurationOptionSubOptions(AddNewSsmConfigurationOptionSubOptionsMenu option)
    {
        switch (option)
        {
            case AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId:
                _navigationManager.NavigateTo(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId);
                break;
            case AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags:
                _navigationManager.NavigateTo(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags);
                break;
        }
    }
    
    public void ShowAbout()
    {
        _dialogService.ShowAboutInfo();
    }
    
    public void OpenConfigFileLocation()
    {
        string location = _configManager.GetConfigFileLocation();
        _processRunner.OpenInShell(location);
    }

}
