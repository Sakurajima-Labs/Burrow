using Burrow.Startup.Interfaces;
using Terminal.Gui.App;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class DialogService : IDialogService
{
    private readonly IApplication _app;

    public DialogService(IApplication app)
    {
        _app = app;
    }

    private void SpawnMessage(string title, string message)
    {
        _app.Invoke(() =>
        {
            MessageBox.Query(_app, title, message, "OK");
        });
    }
    
    public void ShowMessageDebug(string title, string message)
    {
        SpawnMessage(title, message);   
    }

    public void ShowAboutInfo()
    {
        string title = "About";
        string message =
            "TUI designed for the specific purpose of creating tunnels via AWS Session Manager.\nUtilises AWS CLI + Session Manager Plugin and Granted under the hood.\nBuilt with Terminal.Gui v2.";
        SpawnMessage(title, message);
    }
}
