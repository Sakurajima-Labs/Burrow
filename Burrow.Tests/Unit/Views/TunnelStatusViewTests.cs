using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Views;
using Burrow.Tests.TestHelpers;
using Terminal.Gui.App;
using Terminal.Gui.Views;

namespace Burrow.Tests.Unit.Views;

[TestFixture]
public class TunnelStatusViewTests
{
    private IApplication _app = null!;
    private ApplicationStateManager _stateManager = null!;

    [SetUp]
    public void SetUp()
    {
        _app = Substitute.For<IApplication>();
        _app.When(a => a.Invoke(Arg.Any<Action>())).Do(ci => ci.Arg<Action>().Invoke());
        _stateManager = new ApplicationStateManager();
    }

    [TearDown]
    public void TearDown()
    {
        _app.Dispose();
    }

    [Test]
    public void Constructor_WhenNoTunnels_DisplaysPlaceholderText()
    {
        using var view = new TunnelStatusView(_stateManager, _app);
        var label = ViewTreeHelpers.FindFirst<Label>(view);

        Assert.That(view.Title, Is.EqualTo("Tunnel Status"));
        Assert.That(label.Text, Is.EqualTo("(No tunnels open)"));
    }

    [Test]
    public void TunnelStatesChanged_RendersStatusGlyphsPortsAndDetails()
    {
        using var view = new TunnelStatusView(_stateManager, _app);
        var label = ViewTreeHelpers.FindFirst<Label>(view);

        _stateManager.UpdateTunnelState("uat", TunnelStateStatus.Connecting, localPort: 5432);
        Assert.That(label.Text, Does.Contain("⏳ uat:5432 (Connecting)"));

        _stateManager.UpdateTunnelState("uat", TunnelStateStatus.Connected);
        Assert.That(label.Text, Does.Contain("✅ uat:5432 (Connected)"));

        _stateManager.UpdateTunnelState("prod", TunnelStateStatus.Failed, detail: "Port busy", localPort: 5433);
        Assert.That(label.Text, Does.Contain("❌ prod:5433 (Failed)"));
        Assert.That(label.Text, Does.Contain("  Port busy"));

        _stateManager.UpdateTunnelState("staging", TunnelStateStatus.Reconnecting, localPort: 5434);
        Assert.That(label.Text, Does.Contain("🔄 staging:5434 (Reconnecting)"));

        _stateManager.UpdateTunnelState("dev", TunnelStateStatus.Disconnected, localPort: 5435);
        Assert.That(label.Text, Does.Contain("⚪ dev:5435 (Disconnected)"));

        _stateManager.ClearTunnelStates();
        Assert.That(label.Text, Is.EqualTo("(No tunnels open)"));
    }
}
