using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Models;

[TestFixture]
public class ApplicationStateManagerTests
{
    private ApplicationStateManager _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new ApplicationStateManager();
    }

    [Test]
    public void PendingEditConfiguration_SetGetAndClear_BehavesAsExpected()
    {
        Assert.That(_sut.GetPendingEditConfiguration(), Is.Null);

        var config = TestDataFactory.CreateInstanceIdConfig("uat");
        _sut.SetPendingEditConfiguration(config);
        Assert.That(_sut.GetPendingEditConfiguration(), Is.SameAs(config));

        _sut.ClearPendingEditConfiguration();
        Assert.That(_sut.GetPendingEditConfiguration(), Is.Null);
    }

    [Test]
    public void SelectedAwsProfileName_SetGetAndClear_BehavesAsExpected()
    {
        Assert.That(_sut.GetSelectedAwsProfileName(), Is.Null);

        _sut.SetSelectedAwsProfileName("prod-readonly");
        Assert.That(_sut.GetSelectedAwsProfileName(), Is.EqualTo("prod-readonly"));

        _sut.ClearSelectedAwsProfileName();
        Assert.That(_sut.GetSelectedAwsProfileName(), Is.Null);
    }

    [Test]
    public void UpdateTunnelState_WhenNewTunnel_AddsEntryAndRaisesEvent()
    {
        int eventCount = 0;
        _sut.TunnelStatesChanged += () => eventCount++;

        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connecting, detail: "Starting", localPort: 5432);

        Assert.That(eventCount, Is.EqualTo(1));
        Assert.That(_sut.TunnelStates.ContainsKey("uat"), Is.True);
        var entry = _sut.TunnelStates["uat"];
        Assert.That(entry.Name, Is.EqualTo("uat"));
        Assert.That(entry.LocalPort, Is.EqualTo(5432));
        Assert.That(entry.Status, Is.EqualTo(TunnelStateStatus.Connecting));
        Assert.That(entry.Detail, Is.EqualTo("Starting"));
    }

    [Test]
    public void UpdateTunnelState_WhenNewTunnelWithoutPort_DefaultsLocalPortToZero()
    {
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connecting);

        Assert.That(_sut.TunnelStates["uat"].LocalPort, Is.EqualTo(0));
    }

    [Test]
    public void UpdateTunnelState_WhenUpdatingWithoutLocalPort_PreservesExistingLocalPort()
    {
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connecting, localPort: 15432);
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connected, detail: null, localPort: null);

        var entry = _sut.TunnelStates["uat"];
        Assert.That(entry.LocalPort, Is.EqualTo(15432));
        Assert.That(entry.Status, Is.EqualTo(TunnelStateStatus.Connected));
        Assert.That(entry.Detail, Is.Null);
    }

    [Test]
    public void UpdateTunnelState_WhenUpdatingWithNewLocalPort_OverwritesLocalPort()
    {
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connecting, localPort: 5432);
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Reconnecting, detail: "retry", localPort: 5433);

        var entry = _sut.TunnelStates["uat"];
        Assert.That(entry.LocalPort, Is.EqualTo(5433));
        Assert.That(entry.Status, Is.EqualTo(TunnelStateStatus.Reconnecting));
        Assert.That(entry.Detail, Is.EqualTo("retry"));
    }

    [Test]
    public void ClearTunnel_RemovesOnlyTargetTunnelAndRaisesEvent()
    {
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connected, localPort: 5432);
        _sut.UpdateTunnelState("prod", TunnelStateStatus.Connected, localPort: 5433);

        int eventCount = 0;
        _sut.TunnelStatesChanged += () => eventCount++;

        _sut.ClearTunnel("uat");

        Assert.That(eventCount, Is.EqualTo(1));
        Assert.That(_sut.TunnelStates.ContainsKey("uat"), Is.False);
        Assert.That(_sut.TunnelStates.ContainsKey("prod"), Is.True);
    }

    [Test]
    public void ClearTunnelStates_RemovesAllTunnelsAndRaisesEvent()
    {
        _sut.UpdateTunnelState("uat", TunnelStateStatus.Connected, localPort: 5432);
        _sut.UpdateTunnelState("prod", TunnelStateStatus.Connected, localPort: 5433);

        int eventCount = 0;
        _sut.TunnelStatesChanged += () => eventCount++;

        _sut.ClearTunnelStates();

        Assert.That(eventCount, Is.EqualTo(1));
        Assert.That(_sut.TunnelStates, Is.Empty);
    }
}
