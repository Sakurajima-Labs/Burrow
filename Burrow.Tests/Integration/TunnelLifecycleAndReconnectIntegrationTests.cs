using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Integration;

[TestFixture]
public class TunnelLifecycleAndReconnectIntegrationTests
{
    private string _tempDir = null!;
    private SsmConnectionConfigurationManager _configManager = null!;
    private MenuNavigationManager _navigationManager = null!;
    private ApplicationStateManager _stateManager = null!;
    private IDialogService _dialogService = null!;
    private IProcessRunner _processRunner = null!;
    private TunnelManagerService _tunnelManager = null!;
    private AwsService _awsService = null!;
    private MenuService _menuService = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Burrow_TunnelFlow_{Guid.NewGuid():N}");
        _configManager = new SsmConnectionConfigurationManager(_tempDir);
        await _configManager.LoadConfigurationAsync();

        _navigationManager = new MenuNavigationManager(MainMenuOptions.OpenSsmTunnels);
        _stateManager = new ApplicationStateManager();
        _dialogService = Substitute.For<IDialogService>();
        _dialogService.BuildPostTunnelOpenMessasge(Arg.Any<IReadOnlyDictionary<string, Startup.Models.Results.TunnelSpawnResult>>())
            .Returns("ok");
        _processRunner = Substitute.For<IProcessRunner>();
        _tunnelManager = new TunnelManagerService(
            _processRunner,
            startupProbeWindow: TimeSpan.FromMilliseconds(35),
            startupPollInterval: TimeSpan.FromMilliseconds(10));
        _awsService = new AwsService(
            _tunnelManager,
            _configManager,
            _dialogService,
            _navigationManager,
            _stateManager,
            _processRunner,
            Path.Combine(_tempDir, "aws-config"),
            reconnectDelay: TimeSpan.FromMilliseconds(10));
        _menuService = new MenuService(
            _dialogService,
            _awsService,
            _configManager,
            _navigationManager,
            _stateManager,
            _tunnelManager,
            _processRunner);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _tunnelManager.CloseAllTunnels();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public async Task AuthThenOpenTunnels_UpdatesStateTracksActiveProcessesAndResetsNavigation()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat-db", localPort: 5432);
        var prod = TestDataFactory.CreateAsgTagConfig("prod-db", localPort: 15432);
        await _configManager.AddOrUpdateTunnelConfigurationAsync(uat, null);
        await _configManager.AddOrUpdateTunnelConfigurationAsync(prod, null);

        // Auth flow: initial sts fails -> sso login succeeds -> sts recheck succeeds
        int stsCalls = 0;
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sts"), Arg.Any<CancellationToken>())
            .Returns(_ => ++stsCalls == 1 ? (255, "Expired") : (0, "ok"));
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sso"), Arg.Any<CancellationToken>())
            .Returns((0, "ok"));
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "autoscaling"), Arg.Any<CancellationToken>())
            .Returns((0, """["i-asg-healthy"]"""));

        var uatProcess = new FakeProcessHandle(hasExited: false);
        var prodProcess = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(ci =>
            {
                var args = ci.ArgAt<IEnumerable<string>>(1).ToArray();
                return args.Contains("i-asg-healthy") ? prodProcess : uatProcess;
            });

        // Step 1: Select AWS profile
        var navigatedToTunnels = new TaskCompletionSource();
        _navigationManager.NavigationChanged += () =>
        {
            if (_navigationManager.CurrentMenuState.Equals(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen))
            {
                navigatedToTunnels.TrySetResult();
            }
        };

        _menuService.HandleAwsProfileSelection("corp-dev");
        await navigatedToTunnels.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(_stateManager.GetSelectedAwsProfileName(), Is.EqualTo("corp-dev"));

        // Step 2: Open both tunnels
        await _awsService.HandleOpenSsmTunnels(["uat-db", "prod-db"]);

        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(_tunnelManager.IsTunnelActive("uat-db"), Is.True);
        Assert.That(_tunnelManager.IsTunnelActive("prod-db"), Is.True);
        Assert.That(_stateManager.TunnelStates["uat-db"].Status, Is.EqualTo(TunnelStateStatus.Connected));
        Assert.That(_stateManager.TunnelStates["uat-db"].LocalPort, Is.EqualTo(5432));
        Assert.That(_stateManager.TunnelStates["prod-db"].Status, Is.EqualTo(TunnelStateStatus.Connected));
        Assert.That(_stateManager.TunnelStates["prod-db"].LocalPort, Is.EqualTo(15432));
    }

    [Test]
    public async Task UnexpectedTunnelCrash_WithAutoReconnectEnabled_AutomaticallyRespawnsAndRestoresConnectedState()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat-db", localPort: 5432);
        await _configManager.AddOrUpdateTunnelConfigurationAsync(uat, null);
        _stateManager.SetSelectedAwsProfileName("corp-dev");

        var initialHandle = new FakeProcessHandle(hasExited: false);
        var respawnedHandle = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(initialHandle, respawnedHandle);

        await _awsService.HandleOpenSsmTunnels(["uat-db"]);
        Assert.That(_stateManager.TunnelStates["uat-db"].Status, Is.EqualTo(TunnelStateStatus.Connected));

        var sawReconnecting = false;
        var reconnected = new TaskCompletionSource();
        _stateManager.TunnelStatesChanged += () =>
        {
            if (_stateManager.TunnelStates.TryGetValue("uat-db", out var state))
            {
                if (state.Status == TunnelStateStatus.Reconnecting)
                {
                    sawReconnecting = true;
                }
                else if (sawReconnecting && state.Status == TunnelStateStatus.Connected)
                {
                    reconnected.TrySetResult();
                }
            }
        };

        initialHandle.SimulateExit(exitCode: 1);
        await reconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(sawReconnecting, Is.True);
        Assert.That(_tunnelManager.IsTunnelActive("uat-db"), Is.True);
        Assert.That(_stateManager.TunnelStates["uat-db"].Status, Is.EqualTo(TunnelStateStatus.Connected));
        Assert.That(_stateManager.TunnelStates["uat-db"].LocalPort, Is.EqualTo(5432));
    }

    [Test]
    public async Task DeliberateKillTunnel_KillsProcessClearsStateAndDoesNotTriggerAutoReconnect()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat-db", localPort: 5432);
        await _configManager.AddOrUpdateTunnelConfigurationAsync(uat, null);
        _stateManager.SetSelectedAwsProfileName("corp-dev");

        var handle = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(handle);

        await _awsService.HandleOpenSsmTunnels(["uat-db"]);

        _dialogService.ShowConfirm("Kill tunnel", Arg.Any<string>(), "Kill", "Cancel").Returns(true);
        await _menuService.HandleKillTunnel("uat-db");
        await Task.Delay(50);

        Assert.That(handle.KillCount, Is.EqualTo(1));
        Assert.That(_tunnelManager.IsTunnelActive("uat-db"), Is.False);
        Assert.That(_stateManager.TunnelStates.ContainsKey("uat-db"), Is.False);
        _processRunner.Received(1).StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>());
    }
}
