using Burrow.Startup.Models;
using Terminal.Gui.Views;

namespace Burrow.Startup.Interfaces;

public interface IMenuService
{
    event Action? RequestQuit;
    event Action<string, string>? RequestMessage;

    void HandleMainMenuSelection(MainMenuOptions option);
    void HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu option);
    void HandleProgramSubMenuSelection(ProgramOptionsSubMenu option);
    void ShowAbout();
    void HandleAwsProfileSelection(string profileName);

    bool TryCancelActiveOperation();
}
