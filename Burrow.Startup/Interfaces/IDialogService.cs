using Burrow.Startup.Models.Results;
using Terminal.Gui.ViewBase;

namespace Burrow.Startup.Interfaces;

public interface IDialogService
{
    void SetRootView(View rootView);
    /// Show a static modal alert requiring the user to press OK
    void ShowAlert(string title, string message);

    /// Show or update an active progress/status dialog on screen
    void ShowStatus(string title, string message);

    /// Dismiss the active status dialog
    void CloseStatus();

    void ShowAboutInfo();
    bool ShowConfirm(string title, string message, string yestText = "Yes", string noText = "No");
    string BuildPostTunnelOpenMessasge(IReadOnlyDictionary<string, TunnelSpawnResult> results);
}
