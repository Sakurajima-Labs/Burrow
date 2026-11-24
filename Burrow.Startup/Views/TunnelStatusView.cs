using System.Text;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Views;


public sealed class TunnelStatusView : FrameView
{
    private readonly IApplicationStateManager _state;
    private readonly IApplication _app;
    private readonly Label _statusLabel;

    public TunnelStatusView(IApplicationStateManager state, IApplication app)
    {
        _state = state;
        _app = app;
        Title = "Tunnel Status";

        _statusLabel = new Label
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            Text = BuildStatusText()
        };

        _state.TunnelStatesChanged += () => _app.Invoke(() =>
        {
            _statusLabel.Text = BuildStatusText();
            _statusLabel.SetNeedsDraw();
        });

        Add(_statusLabel);
    }

    private string BuildStatusText()
    {
        if (_state.TunnelStates.Count == 0)
        {
            return "(No tunnels open)";
        }

        var builder = new StringBuilder();
        foreach (var entry in _state.TunnelStates.Values)
        {
            builder.AppendLine(FormatEntry(entry));
            if (!string.IsNullOrWhiteSpace(entry.Detail))
            {
                builder.AppendLine($"  {entry.Detail}");
            }
        }
        return builder.ToString();
    }

    private static string FormatEntry(TunnelStatusEntry entry)
    {
        var glyph = entry.Status switch
        {
            TunnelStateStatus.Connecting => "⏳",
            TunnelStateStatus.Connected => "✅",
            TunnelStateStatus.Failed => "❌",
            TunnelStateStatus.Reconnecting => "🔄",
            TunnelStateStatus.Disconnected => "⚪",
            _ => "❔"
        };

        return $"{glyph} {entry.Name}:{entry.LocalPort} ({entry.Status})";
    }
}
