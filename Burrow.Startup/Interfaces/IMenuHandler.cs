using Burrow.Startup.Models;
using Terminal.Gui.Views;

namespace Burrow.Startup.Interfaces;

public interface IMenuHandler
{
    event Action? RequestQuit;
    event Action<string, string>? RequestMessage;

    void HandleMainMenuSelection(MainMenuOptions option);
    void HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu option);
    void HandleProgramSubMenuSelection(ProgramOptionsSubMenu option);
    void HandleAddSsmConfigurationOptionSubOptions(AddNewSsmConfigurationOptionSubOptionsMenu option);
    
    bool TryCancelActiveOperation();
    void ShowAbout();
    void OpenConfigFileLocation();
    Task HandleNavigateToEditConfiguration(string configName);

}
