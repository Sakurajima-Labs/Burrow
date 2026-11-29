using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class AwsServiceTests
{
    private ITunnelManagerService _tunnelManager = null!;
    private ISsmConnectionConfigurationManager _configManager = null!;
    private IDialogService _dialogService = null!;
    private IMenuNavigationManager _navigationManager = null!;
    private IApplicationStateManager _stateManager = null!;
    private IProcessRunner _processRunner = null!;
    private string _tempDir = null!;
    private string _awsConfigPath = null!;

    [SetUp]
    public void SetUp()
    {
        _tunnelManager = Substitute.For<ITunnelManagerService>();
        _configManager = Substitute.For<ISsmConnectionConfigurationManager>();
        _dialogService = Substitute.For<IDialogService>();
        _navigationManager = Substitute.For<IMenuNavigationManager>();
        _stateManager = Substitute.For<IApplicationStateManager>();
        _processRunner = Substitute.For<IProcessRunner>();

        _configManager.Config.Returns(new ConfigFile { AutoReconnect = true });
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>());

        _tempDir = Path.Combine(Path.GetTempPath(), $"Burrow_AwsTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _awsConfigPath = Path.Combine(_tempDir, "config");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private AwsService CreateSut(TimeSpan? reconnectDelay = null) => new(
        _tunnelManager,
        _configManager,
        _dialogService,
        _navigationManager,
        _stateManager,
        _processRunner,
        _awsConfigPath,
        reconnectDelay ?? TimeSpan.FromMilliseconds(5));

    [Test]
    public void GetAwsProfileNames_WhenConfigFileDoesNotExist_ReturnsDefaultOnly()
    {
        var sut = CreateSut();

        var profiles = sut.GetAwsProfileNames();

        Assert.That(profiles, Is.EqualTo(new[] { "default" }));
    }

    [Test]
    public void GetAwsProfileNames_ParsesProfilesCaseInsensitivelyDeduplicatesAndIgnoresOtherSections()
    {
        File.WriteAllText(_awsConfigPath, """
            [default]
            region = ap-southeast-2

            [profile dev]
            region = ap-southeast-2

            [PROFILE Staging ]
            region = us-east-1

            [profile DEV]
            region = eu-west-1

            [profile    ]
            region = us-west-2

            [sso-session corp]
            sso_start_url = https://example.awsapps.com/start

            [profile default]
            region = ap-southeast-2
            """);

        var sut = CreateSut();

        var profiles = sut.GetAwsProfileNames();

        Assert.That(profiles, Is.EqualTo(new[] { "default", "dev", "Staging" }));
    }

    [Test]
    public async Task EnsureCredentialsAsync_WhenStsSucceeds_DoesNotInvokeSsoLogin()
    {
        _processRunner.RunAsync(
                "aws",
                Arg.Is<IEnumerable<string>>(a => a.SequenceEqual(new[] { "sts", "get-caller-identity", "--profile", "dev" })),
                Arg.Any<CancellationToken>())
            .Returns((0, "{}"));

        var sut = CreateSut();

        await sut.EnsureCredentialsAsync("dev");

        await _processRunner.Received(1).RunAsync("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task EnsureCredentialsAsync_WhenStsFailsThenSsoLoginAndRecheckSucceed_CompletesSuccessfully()
    {
        int stsCalls = 0;
        _processRunner.RunAsync(
                "aws",
                Arg.Is<IEnumerable<string>>(a => a.First() == "sts"),
                Arg.Any<CancellationToken>())
            .Returns(_ => ++stsCalls == 1 ? (255, "ExpiredToken") : (0, "ok"));

        _processRunner.RunAsync(
                "aws",
                Arg.Is<IEnumerable<string>>(a => a.SequenceEqual(new[] { "sso", "login", "--profile", "dev" })),
                Arg.Any<CancellationToken>())
            .Returns((0, "Successfully logged in"));

        var sut = CreateSut();

        await sut.EnsureCredentialsAsync("dev");

        Assert.That(stsCalls, Is.EqualTo(2));
        await _processRunner.Received(1).RunAsync(
            "aws",
            Arg.Is<IEnumerable<string>>(a => a.SequenceEqual(new[] { "sso", "login", "--profile", "dev" })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public void EnsureCredentialsAsync_WhenSsoLoginFails_ThrowsInvalidOperationException()
    {
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sts"), Arg.Any<CancellationToken>())
            .Returns((255, "Expired"));
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sso"), Arg.Any<CancellationToken>())
            .Returns((1, "Browser closed"));

        var sut = CreateSut();

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => sut.EnsureCredentialsAsync("dev"));
        Assert.That(ex!.Message, Is.EqualTo("AWS SSO login failed: Browser closed"));
    }

    [Test]
    public void EnsureCredentialsAsync_WhenRecheckAfterLoginFails_ThrowsInvalidOperationException()
    {
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sts"), Arg.Any<CancellationToken>())
            .Returns((255, "Still invalid"));
        _processRunner.RunAsync("aws", Arg.Is<IEnumerable<string>>(a => a.First() == "sso"), Arg.Any<CancellationToken>())
            .Returns((0, "Logged in"));

        var sut = CreateSut();

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => sut.EnsureCredentialsAsync("dev"));
        Assert.That(ex!.Message, Is.EqualTo("Credentials still invalid after SSO login: Still invalid"));
    }

    [Test]
    public async Task HandleOpenSsmTunnels_WhenNoProfilesSelected_ShowsAlertAndReturns()
    {
        var sut = CreateSut();

        await sut.HandleOpenSsmTunnels([]);

        _dialogService.Received(1).ShowAlert("No Tunnels Selected", "Please mark at least one tunnel to open");
        await _tunnelManager.DidNotReceive().SpawnTunnelConnections(Arg.Any<string>(), Arg.Any<List<SsmConnectionConfiguration>>());
    }

    [Test]
    public async Task HandleOpenSsmTunnels_WhenAwsProfileNotSelected_ShowsAlertAndReturns()
    {
        _stateManager.GetSelectedAwsProfileName().Returns((string?)null);
        var sut = CreateSut();

        await sut.HandleOpenSsmTunnels(["uat"]);

        _dialogService.Received(1).ShowAlert("No Aws Profile Found", "Failed to get config matching the selected profile name");
        await _tunnelManager.DidNotReceive().SpawnTunnelConnections(Arg.Any<string>(), Arg.Any<List<SsmConnectionConfiguration>>());
    }

    [Test]
    public async Task HandleOpenSsmTunnels_WithMixedResults_UpdatesTunnelStatesShowsSummaryAndResetsToRoot()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat", localPort: 5432);
        var prod = TestDataFactory.CreateInstanceIdConfig("prod", localPort: 5433);

        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat, prod]);

        IReadOnlyDictionary<string, TunnelSpawnResult> spawnResults = new Dictionary<string, TunnelSpawnResult>
        {
            ["uat"] = TunnelSpawnResult.AsSuccess(),
            ["prod"] = TunnelSpawnResult.AsFailure("Port already in use")
        };
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(spawnResults);
        _dialogService.BuildPostTunnelOpenMessasge(spawnResults).Returns("summary text");

        var sut = CreateSut();

        await sut.HandleOpenSsmTunnels(["uat", "prod"]);

        _stateManager.Received(1).UpdateTunnelState("uat", TunnelStateStatus.Connecting, null, 5432);
        _stateManager.Received(1).UpdateTunnelState("prod", TunnelStateStatus.Connecting, null, 5433);
        _stateManager.Received(1).UpdateTunnelState("uat", TunnelStateStatus.Connected, null, null);
        _stateManager.Received(1).UpdateTunnelState("prod", TunnelStateStatus.Failed, "Port already in use", null);
        _dialogService.Received(1).ShowStatus("Connecting", Arg.Is<string>(s => s.Contains("uat, prod")));
        _dialogService.Received().CloseStatus();
        _dialogService.Received(1).ShowAlert("Open Tunnel Results", "summary text");
        _navigationManager.Received(1).ResetToRoot();
    }

    [Test]
    public async Task HandleOpenSsmTunnels_WhenSpawnThrows_ShowsErrorAlertAndClosesStatus()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat]);
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(Task.FromException<IReadOnlyDictionary<string, TunnelSpawnResult>>(new InvalidOperationException("Crash")));

        var sut = CreateSut();

        await sut.HandleOpenSsmTunnels(["uat"]);

        _dialogService.Received(1).ShowAlert("Error", "Failed to spawn tunnel connections: Crash");
        _dialogService.Received(1).CloseStatus();
        _navigationManager.DidNotReceive().ResetToRoot();
    }

    [Test]
    public async Task TunnelExited_WhenDeliberatelyClosedNotInTunnelStates_DoesNotReconnect()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat]);
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(new Dictionary<string, TunnelSpawnResult> { ["uat"] = TunnelSpawnResult.AsSuccess() });

        // Empty TunnelStates simulates deliberate removal before TunnelExited fires
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>());

        var sut = CreateSut();
        await sut.HandleOpenSsmTunnels(["uat"]);

        _tunnelManager.TunnelExited += Raise.Event<Action<string>>("uat");
        await Task.Delay(50);

        await _tunnelManager.DidNotReceive().SpawnTunnelConnection(Arg.Any<string>(), Arg.Any<SsmConnectionConfiguration>());
    }

    [Test]
    public async Task TunnelExited_WhenAutoReconnectDisabled_ClearsTunnelWithoutReconnecting()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        _configManager.Config.Returns(new ConfigFile { AutoReconnect = false });
        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat]);
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(new Dictionary<string, TunnelSpawnResult> { ["uat"] = TunnelSpawnResult.AsSuccess() });
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>
        {
            ["uat"] = new("uat", 5432, TunnelStateStatus.Connected)
        });

        var cleared = new TaskCompletionSource();
        _stateManager.When(s => s.ClearTunnel("uat")).Do(_ => cleared.TrySetResult());

        var sut = CreateSut();
        await sut.HandleOpenSsmTunnels(["uat"]);

        _tunnelManager.TunnelExited += Raise.Event<Action<string>>("uat");
        await cleared.Task.WaitAsync(TimeSpan.FromSeconds(5));

        _stateManager.Received(1).ClearTunnel("uat");
        await _tunnelManager.DidNotReceive().SpawnTunnelConnection(Arg.Any<string>(), Arg.Any<SsmConnectionConfiguration>());
    }

    [Test]
    public async Task TunnelExited_WhenAutoReconnectEnabledAndSecondAttemptSucceeds_TransitionsToConnected()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat]);
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(new Dictionary<string, TunnelSpawnResult> { ["uat"] = TunnelSpawnResult.AsSuccess() });
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>
        {
            ["uat"] = new("uat", 5432, TunnelStateStatus.Connected)
        });

        int attempts = 0;
        _tunnelManager.SpawnTunnelConnection("aws-dev", uat)
            .Returns(_ => ++attempts == 1 ? TunnelSpawnResult.AsFailure("transient") : TunnelSpawnResult.AsSuccess());

        var reconnected = new TaskCompletionSource();
        int connectedCalls = 0;
        _stateManager
            .When(s => s.UpdateTunnelState("uat", TunnelStateStatus.Connected, Arg.Any<string?>(), Arg.Any<int?>()))
            .Do(_ =>
            {
                if (++connectedCalls == 2)
                {
                    reconnected.TrySetResult();
                }
            });

        var sut = CreateSut();
        await sut.HandleOpenSsmTunnels(["uat"]);

        _tunnelManager.TunnelExited += Raise.Event<Action<string>>("uat");
        await reconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(attempts, Is.EqualTo(2));
        _stateManager.Received(2).UpdateTunnelState("uat", TunnelStateStatus.Reconnecting, null, null);
    }

    [Test]
    public async Task TunnelExited_WhenAllThreeReconnectAttemptsFail_MarksDisconnectedWithDetail()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        _stateManager.GetSelectedAwsProfileName().Returns("aws-dev");
        _configManager.GetTunnelConfigurationsById(Arg.Any<List<string>>()).Returns([uat]);
        _tunnelManager.SpawnTunnelConnections("aws-dev", Arg.Any<List<SsmConnectionConfiguration>>())
            .Returns(new Dictionary<string, TunnelSpawnResult> { ["uat"] = TunnelSpawnResult.AsSuccess() });
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>
        {
            ["uat"] = new("uat", 5432, TunnelStateStatus.Connected)
        });
        _tunnelManager.SpawnTunnelConnection("aws-dev", uat)
            .Returns(TunnelSpawnResult.AsFailure("still down"));

        var disconnected = new TaskCompletionSource<string?>();
        _stateManager
            .When(s => s.UpdateTunnelState("uat", TunnelStateStatus.Disconnected, Arg.Any<string?>(), Arg.Any<int?>()))
            .Do(ci => disconnected.TrySetResult(ci.ArgAt<string?>(2)));

        var sut = CreateSut();
        await sut.HandleOpenSsmTunnels(["uat"]);

        _tunnelManager.TunnelExited += Raise.Event<Action<string>>("uat");
        var detail = await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await _tunnelManager.Received(3).SpawnTunnelConnection("aws-dev", uat);
        Assert.That(detail, Is.EqualTo("uat could not be reconnected after 3 attempts."));
    }
}
