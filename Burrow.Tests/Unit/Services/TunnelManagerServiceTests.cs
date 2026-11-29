using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class TunnelManagerServiceTests
{
    private IProcessRunner _processRunner = null!;
    private TunnelManagerService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _processRunner = Substitute.For<IProcessRunner>();
        _sut = new TunnelManagerService(
            _processRunner,
            startupProbeWindow: TimeSpan.FromMilliseconds(40),
            startupPollInterval: TimeSpan.FromMilliseconds(10));
    }

    [Test]
    public async Task SpawnTunnelConnection_DirectInstanceId_BuildsExactAwsSsmCommandAndMarksActive()
    {
        var config = TestDataFactory.CreateInstanceIdConfig(
            name: "uat-db",
            bastionInstanceId: "i-abc123",
            databaseUrl: "db.internal",
            remotePort: 5432,
            localPort: 15432,
            region: "ap-southeast-2");

        string[]? capturedArgs = null;
        var handle = new FakeProcessHandle(hasExited: false);
        _processRunner
            .StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(ci =>
            {
                capturedArgs = ci.ArgAt<IEnumerable<string>>(1).ToArray();
                return handle;
            });

        var result = await _sut.SpawnTunnelConnection("dev-profile", config);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_sut.IsTunnelActive("uat-db"), Is.True);
        Assert.That(capturedArgs, Is.EqualTo(new[]
        {
            "ssm",
            "start-session",
            "--target", "i-abc123",
            "--document-name", "AWS-StartPortForwardingSessionToRemoteHost",
            "--parameters", """{"host":["db.internal"],"portNumber":["5432"],"localPortNumber":["15432"]}""",
            "--region", "ap-southeast-2",
            "--profile", "dev-profile"
        }));
    }

    [Test]
    public async Task SpawnTunnelConnection_WithAsgTags_ResolvesInstanceIdAndUsesItAsTarget()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            name: "prod-db",
            asgTags: new Dictionary<string, string> { ["Env"] = "prod" },
            region: "ap-southeast-2");

        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), CancellationToken.None)
            .Returns((0, """["i-resolved-1", "i-resolved-2"]"""));

        string? resolvedTarget = null;
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(ci =>
            {
                var args = ci.ArgAt<IEnumerable<string>>(1).ToArray();
                resolvedTarget = args[Array.IndexOf(args, "--target") + 1];
                return new FakeProcessHandle(hasExited: false);
            });

        var result = await _sut.SpawnTunnelConnection("prod-profile", config);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(resolvedTarget, Is.AnyOf("i-resolved-1", "i-resolved-2"));
    }

    [Test]
    public async Task SpawnTunnelConnection_WithAsgTagsReturningEmptyList_ReturnsFailureWithoutStartingTunnel()
    {
        var config = TestDataFactory.CreateAsgTagConfig();
        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), CancellationToken.None)
            .Returns((0, "[]"));

        var result = await _sut.SpawnTunnelConnection("prod-profile", config);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Does.Contain("failed to resolve InstanceId from ASG tags"));
        _processRunner.DidNotReceive().StartLongRunning(Arg.Any<string>(), Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>());
    }

    [Test]
    public async Task SpawnTunnelConnection_WithAsgTagsCliError_ReturnsFailureWithOutput()
    {
        var config = TestDataFactory.CreateAsgTagConfig();
        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), CancellationToken.None)
            .Returns((255, "AccessDenied"));

        var result = await _sut.SpawnTunnelConnection("prod-profile", config);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Does.Contain("AccessDenied"));
    }

    [Test]
    public async Task SpawnTunnelConnection_WhenProcessExitsImmediatelyWithOutput_ReturnsFailureWithCapturedOutput()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var handle = new FakeProcessHandle(hasExited: true, exitCode: 255);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(ci =>
            {
                var onOutput = ci.ArgAt<Action<string>?>(2);
                onOutput?.Invoke("Port 5432 already in use");
                return handle;
            });

        var result = await _sut.SpawnTunnelConnection("dev", config);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Is.EqualTo("Port already in use").Or.EqualTo("Port 5432 already in use"));
        Assert.That(handle.DisposeCount, Is.EqualTo(1));
        Assert.That(_sut.IsTunnelActive("uat-db"), Is.False);
    }

    [Test]
    public async Task SpawnTunnelConnection_WhenProcessExitsImmediatelyWithoutOutput_ReturnsExitCodeMessage()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var handle = new FakeProcessHandle(hasExited: true, exitCode: 137);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(handle);

        var result = await _sut.SpawnTunnelConnection("dev", config);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Is.EqualTo("Tunnel exited with code 137 before becoming ready."));
        Assert.That(handle.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SpawnTunnelConnection_WhenRespawningExistingTunnel_KillsPreviousProcessFirst()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var first = new FakeProcessHandle(hasExited: false);
        var second = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(first, second);

        await _sut.SpawnTunnelConnection("dev", config);
        await _sut.SpawnTunnelConnection("dev", config);

        Assert.That(first.KillCount, Is.EqualTo(1));
        Assert.That(second.KillCount, Is.EqualTo(0));
        Assert.That(_sut.IsTunnelActive("uat-db"), Is.True);
    }

    [Test]
    public async Task ProcessUnexpectedExit_RaisesTunnelExitedDisposesHandleAndMarksInactive()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var handle = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(handle);

        string? exitedTunnel = null;
        _sut.TunnelExited += name => exitedTunnel = name;

        await _sut.SpawnTunnelConnection("dev", config);
        handle.SimulateExit(exitCode: 1);

        Assert.That(exitedTunnel, Is.EqualTo("uat-db"));
        Assert.That(handle.DisposeCount, Is.EqualTo(1));
        Assert.That(_sut.IsTunnelActive("uat-db"), Is.False);
    }

    [Test]
    public async Task CloseTunnelConnection_KillsProcessAndDoesNotRaiseTunnelExited()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var handle = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(handle);

        bool exitedRaised = false;
        _sut.TunnelExited += _ => exitedRaised = true;

        await _sut.SpawnTunnelConnection("dev", config);
        await _sut.CloseTunnelConnection("uat-db");
        handle.SimulateExit(); // Late OS Exited event after removal

        Assert.That(handle.KillCount, Is.EqualTo(1));
        Assert.That(exitedRaised, Is.False);
        Assert.That(_sut.IsTunnelActive("uat-db"), Is.False);
    }

    [Test]
    public async Task SpawnTunnelConnections_SpawnsMultipleInParallelAndMapsResultsByName()
    {
        var uat = TestDataFactory.CreateInstanceIdConfig("uat");
        var prod = TestDataFactory.CreateInstanceIdConfig("prod");

        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(
                new FakeProcessHandle(hasExited: false),
                new FakeProcessHandle(hasExited: true, exitCode: 1));

        var results = await _sut.SpawnTunnelConnections("dev", [uat, prod]);

        Assert.That(results.Keys, Is.EquivalentTo(new[] { "uat", "prod" }));
        Assert.That(results.Values.Count(r => r.IsSuccess), Is.EqualTo(1));
        Assert.That(results.Values.Count(r => !r.IsSuccess), Is.EqualTo(1));
    }

    [Test]
    public async Task CloseAllTunnels_KillsAllTrackedTunnels()
    {
        var h1 = new FakeProcessHandle(hasExited: false);
        var h2 = new FakeProcessHandle(hasExited: false);
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(h1, h2);

        await _sut.SpawnTunnelConnection("dev", TestDataFactory.CreateInstanceIdConfig("uat"));
        await _sut.SpawnTunnelConnection("dev", TestDataFactory.CreateInstanceIdConfig("prod"));

        await _sut.CloseAllTunnels();

        Assert.That(h1.KillCount, Is.EqualTo(1));
        Assert.That(h2.KillCount, Is.EqualTo(1));
        Assert.That(_sut.IsTunnelActive("uat"), Is.False);
        Assert.That(_sut.IsTunnelActive("prod"), Is.False);
    }

    [Test]
    public async Task SpawnTunnelConnection_WhenRunnerThrows_ReturnsFailureWithExceptionMessage()
    {
        _processRunner.StartLongRunning("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<Action<string>?>())
            .Returns(_ => throw new InvalidOperationException("aws binary missing"));

        var result = await _sut.SpawnTunnelConnection("dev", TestDataFactory.CreateInstanceIdConfig());

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Is.EqualTo("aws binary missing"));
    }
}
