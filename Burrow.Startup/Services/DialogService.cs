using System.Text;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models.Results;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class DialogService : IDialogService
{
    private readonly IApplication _app;

    private View? _rootView;
    private Dialog? _activeStatusDialog;
    private Label? _activeStatusLabel;

    public DialogService(IApplication app)
    {
        _app = app;
    }
    
    // Root Dialog View
    // Otherwise if we just ran MessageBox.Query each time, the overlay/dialogs queue up on top of each other
    // And don't update the content
    public void SetRootView(View rootView)
    {
        _rootView = rootView;
    }
    
    // Modal Alert - Requires Ok/Acknowledgement to proceed 
    public void ShowAlert(string title, string message)
    {
        _app.Invoke(() =>
        {
            CloseStatusInternal(); // Close any progress dialog first
            MessageBox.Query(_app, title, message, "OK");
        });
    }

    // Visual overlay/message
    public void ShowStatus(string title, string message)
    {
        _app.Invoke(() =>
        {
            // If status dialog is already visible, update text dynamically
            if (_activeStatusDialog != null && _activeStatusLabel != null)
            {
                _activeStatusDialog.Title = title;
                _activeStatusLabel.Text = message;
                _activeStatusDialog.SetNeedsDraw();
                return;
            }

            // TODO Look at stream lining these initialisations into a factory/extension
            _activeStatusLabel = new Label()
            {
                Text = message,
                X = 1,
                Y = 1,
                Width = Dim.Fill(1),
                Height = Dim.Fill(1)
            };

            _activeStatusDialog = new Dialog()
            {
                Title = title,
                X = Pos.Center(),
                Y = Pos.Center(),
                Width = Dim.Percent(60),
                Height = 7
            };

            _activeStatusDialog.Add(_activeStatusLabel);

            // Adds directly to MainWindow as a centered overlay child view by updating content of existing one
            if (_rootView != null)
            {
                _rootView.Add(_activeStatusDialog);
                _rootView.SetNeedsDraw();
            }
        });
    }

    public bool ShowConfirm(string title, string message, string yestText = "Yes", string noText = "No")
    {
        // 0 corresponds to the first button (Yes)
        int? selectedButton = MessageBox.Query(_app, title,message,yestText,noText);
        if  (selectedButton.HasValue && selectedButton.Value == 0)
        {
            return true;
        }
        return false;
    }

    public void CloseStatus()
    {
        _app.Invoke(CloseStatusInternal);
    }

    private void CloseStatusInternal()
    {
        if (_activeStatusDialog != null)
        {
            if (_rootView != null)
            {
                _rootView.Remove(_activeStatusDialog);
                _rootView.SetNeedsDraw();
            }

            _activeStatusDialog.Dispose();
            _activeStatusDialog = null;
            _activeStatusLabel = null;
        }
    }

    public void ShowAboutInfo()
    {
        string title = "About";
        string message = "TUI designed for the specific purpose of creating tunnels via AWS Session Manager.\nUtilises AWS CLI + Session Manager Plugin and Granted under the hood.\nBuilt with Terminal.Gui v2.";
        
        ShowAlert(title, message);
    }

    public string BuildPostTunnelOpenMessasge(IReadOnlyDictionary<string, TunnelSpawnResult> results)
    {
        StringBuilder message = new StringBuilder();
        foreach (var result in results)
        {
            if (!result.Value.IsSuccess)
            {
                message.AppendLine($"Profile: {result.Key} failed to open, error: {result.Value.ErrorMessage}");
            }
            else
            {
                message.AppendLine($"Profile: {result.Key} opened successfully");
            }
        }
        return message.ToString();
    }
}