using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class MenuServiceTests
{
    private IDialogService _dialogService = null!;
    private IAwsService _awsService = null!;
    private ISsmConnectionConfigurationManager _configManager = null!;
    private IMenuNavigationManager _navigationManager = null!;
    private IApplicationStateManager _stateManager = null!;
    private ITunnelManagerService _tunnelManager = null!;
    private IProcessRunner _processRunner = null!;
    private MenuService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _dialogService = Substitute.For<IDialogService>();
        _awsService = Substitute.For<IAwsService>();
        _configManager = Substitute.For<ISsmConnectionConfigurationManager>();
        _navigationManager = Substitute.For<IMenuNavigationManager>();
        _stateManager = Substitute.For<IApplicationStateManager>();
        _tunnelManager = Substitute.For<ITunnelManagerService>();
        _processRunner = Substitute.For<IProcessRunner>();

        _configManager.Config.Returns(new ConfigFile());

        _sut = new MenuService(
            _dialogService,
            _awsService,
            _configManager,
            _navigationManager,
            _stateManager,
            _tunnelManager,
            _processRunner);
    }

    [Test]
    public void GetConfigFileLocation_DelegatesToConfigManager()
    {
        _configManager.GetConfigFileLocation().Returns("/tmp/burrow/config.json");

        Assert.That(_sut.GetConfigFileLocation(), Is.EqualTo("/tmp/burrow/config.json"));
    }

    [Test]
    public async Task HandleAwsProfileSelection_WhenCredentialsValid_StoresProfileShowsAlertAndNavigates()
    {
        var completed = new TaskCompletionSource();
        _navigationManager
            .When(n => n.NavigateTo(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen))
            .Do(_ => completed.TrySetResult());

        _awsService.EnsureCredentialsAsync("dev", Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        _sut.HandleAwsProfileSelection("dev");
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Received.InOrder(() =>
        {
            _dialogService.ShowStatus("Authentication", Arg.Is<string>(s => s.Contains("dev")));
            _stateManager.SetSelectedAwsProfileName("dev");
            _dialogService.CloseStatus();
            _dialogService.ShowAlert("Success", "Authenticated successfully as 'dev'!");
            _navigationManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);
        });
        Assert.That(_sut.TryCancelActiveOperation(), Is.False);
    }

    [Test]
    public async Task HandleAwsProfileSelection_WhenCancelledByUser_ShowsCancelledAlertAndDoesNotNavigate()
    {
        var authStarted = new TaskCompletionSource();
        var alertShown = new TaskCompletionSource();

        _awsService.EnsureCredentialsAsync("dev", Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                var token = callInfo.Arg<CancellationToken>();
                authStarted.TrySetResult();
                await Task.Delay(Timeout.Infinite, token);
            });

        _dialogService
            .When(d => d.ShowAlert("Authentication Cancelled", Arg.Any<string>()))
            .Do(_ => alertShown.TrySetResult());

        _sut.HandleAwsProfileSelection("dev");
        await authStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(_sut.TryCancelActiveOperation(), Is.True);
        await alertShown.Task.WaitAsync(TimeSpan.FromSeconds(5));

        _dialogService.Received(1).CloseStatus();
        _dialogService.Received(1).ShowAlert("Authentication Cancelled", "Authentication was cancelled by the user.");
        _stateManager.DidNotReceive().SetSelectedAwsProfileName(Arg.Any<string>());
        _navigationManager.DidNotReceive().NavigateTo(Arg.Any<OpenSsmTunnelsSubMenu>());
    }

    [Test]
    public async Task HandleAwsProfileSelection_WhenEnsureCredentialsThrows_ShowsFailureAlert()
    {
        var alertShown = new TaskCompletionSource();
        _awsService.EnsureCredentialsAsync("dev", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("SSO expired")));

        _dialogService
            .When(d => d.ShowAlert("Authentication Failed", "SSO expired"))
            .Do(_ => alertShown.TrySetResult());

        _sut.HandleAwsProfileSelection("dev");
        await alertShown.Task.WaitAsync(TimeSpan.FromSeconds(5));

        _dialogService.Received(1).CloseStatus();
        _dialogService.Received(1).ShowAlert("Authentication Failed", "SSO expired");
        _navigationManager.DidNotReceive().NavigateTo(Arg.Any<OpenSsmTunnelsSubMenu>());
    }

    [Test]
    public void TryCancelActiveOperation_WhenNoActiveOperation_ReturnsFalse()
    {
        Assert.That(_sut.TryCancelActiveOperation(), Is.False);
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_ValidInstanceIdConfig_SavesShowsSuccessAndPops()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");

        await _sut.OnAddNewConfigurationSubmitted(config);

        await _configManager.Received(1).AddOrUpdateTunnelConfigurationAsync(config, null, Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert("Success", "Tunnel configuration 'uat-db' added successfully!");
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_MissingBastionId_ShowsValidationErrorAndDoesNotSave()
    {
        var config = TestDataFactory.CreateInstanceIdConfig(bastionInstanceId: "");

        await _sut.OnAddNewConfigurationSubmitted(config);

        await _configManager.DidNotReceive().AddOrUpdateTunnelConfigurationAsync(
            Arg.Any<SsmConnectionConfiguration>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert(
            "Validation Error",
            Arg.Is<string>(m => m.Contains("Mandatory BastionId is not provided for this config type")));
        _navigationManager.DidNotReceive().Pop();
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_AsgTagConfigWithWhitespaceTags_TrimsAndSaves()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            name: "prod-db",
            asgTags: new Dictionary<string, string> { [" Env "] = " prod " });

        await _sut.OnAddNewConfigurationSubmitted(config);

        Assert.That(config.AsgTags["Env"], Is.EqualTo("prod"));
        await _configManager.Received(1).AddOrUpdateTunnelConfigurationAsync(config, null, Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert("Success", "Tunnel configuration 'prod-db' added successfully!");
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_AsgTagConfigWithNoTags_ShowsValidationError()
    {
        var config = TestDataFactory.CreateAsgTagConfig(asgTags: new Dictionary<string, string>());

        await _sut.OnAddNewConfigurationSubmitted(config);

        await _configManager.DidNotReceive().AddOrUpdateTunnelConfigurationAsync(
            Arg.Any<SsmConnectionConfiguration>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert(
            "Validation Error",
            Arg.Is<string>(m => m.Contains("Asg Tags are required for this config type")));
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_AsgTagConfigWithEmptyTagValue_ShowsValidationError()
    {
        var config = TestDataFactory.CreateAsgTagConfig(
            asgTags: new Dictionary<string, string> { ["Env"] = "   " });

        await _sut.OnAddNewConfigurationSubmitted(config);

        await _configManager.DidNotReceive().AddOrUpdateTunnelConfigurationAsync(
            Arg.Any<SsmConnectionConfiguration>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert(
            "Validation Error",
            Arg.Is<string>(m => m.Contains("Asg Tags with the following Keys are not valid: Env")));
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_MissingRequiredFields_ShowsDataAnnotationErrors()
    {
        var config = new SsmConnectionConfiguration { BastianInstanceId = "i-123" };

        await _sut.OnAddNewConfigurationSubmitted(config);

        _dialogService.Received(1).ShowAlert(
            "Validation Error",
            Arg.Is<string>(m =>
                m.Contains("Connection Name is required.") &&
                m.Contains("Database URL is required.") &&
                m.Contains("AWS Region is required.")));
    }

    [Test]
    public async Task OnAddNewConfigurationSubmitted_WhenSaveThrows_ShowsErrorAlertAndDoesNotPop()
    {
        var config = TestDataFactory.CreateInstanceIdConfig("uat-db");
        _configManager
            .AddOrUpdateTunnelConfigurationAsync(config, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Disk full")));

        await _sut.OnAddNewConfigurationSubmitted(config);

        _dialogService.Received(1).ShowAlert("Error", "Failed to save configuration: Disk full");
        _navigationManager.DidNotReceive().Pop();
    }

    [Test]
    public async Task OnEditConfigurationSubmitted_ValidConfig_UsesOriginalNameClearsPendingEditAndPops()
    {
        var original = TestDataFactory.CreateInstanceIdConfig("old-name");
        var updated = TestDataFactory.CreateInstanceIdConfig("new-name");
        _stateManager.GetPendingEditConfiguration().Returns(original);

        await _sut.OnEditConfigurationSubmitted(updated);

        await _configManager.Received(1).AddOrUpdateTunnelConfigurationAsync(updated, "old-name", Arg.Any<CancellationToken>());
        _stateManager.Received(1).ClearPendingEditConfiguration();
        _dialogService.Received(1).ShowAlert("Success", "Tunnel configuration 'new-name' updated successfully!");
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public async Task OnEditConfigurationSubmitted_InvalidAsgConfig_ShowsValidationErrorAndKeepsPendingEdit()
    {
        var updated = TestDataFactory.CreateAsgTagConfig(asgTags: new Dictionary<string, string>());

        await _sut.OnEditConfigurationSubmitted(updated);

        await _configManager.DidNotReceive().AddOrUpdateTunnelConfigurationAsync(
            Arg.Any<SsmConnectionConfiguration>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        _stateManager.DidNotReceive().ClearPendingEditConfiguration();
        _dialogService.Received(1).ShowAlert("Validation Error", Arg.Is<string>(m => m.Contains("Asg Tags are required")));
    }

    [Test]
    public async Task OnEditConfigurationSubmitted_WhenSaveThrows_ShowsErrorAndDoesNotClearPendingEdit()
    {
        var updated = TestDataFactory.CreateInstanceIdConfig("uat");
        _configManager
            .AddOrUpdateTunnelConfigurationAsync(updated, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new UnauthorizedAccessException("Read-only")));

        await _sut.OnEditConfigurationSubmitted(updated);

        _dialogService.Received(1).ShowAlert("Error", "Failed to save configuration: Read-only");
        _stateManager.DidNotReceive().ClearPendingEditConfiguration();
        _navigationManager.DidNotReceive().Pop();
    }

    [Test]
    public async Task OnConfirmSsmConfigurationChanges_WhenInvalid_ShowsValidationError()
    {
        var invalid = new SsmConnectionConfiguration();

        await _sut.OnConfirmSsmConfigurationChanges(invalid);

        _dialogService.Received(1).ShowAlert("Validation Error", Arg.Is<string>(m => m.Contains("Connection Name is required.")));
    }

    [Test]
    public async Task OnConfirmSsmConfigurationChanges_WhenValid_DoesNotShowAlert()
    {
        var valid = TestDataFactory.CreateInstanceIdConfig();

        await _sut.OnConfirmSsmConfigurationChanges(valid);

        _dialogService.DidNotReceive().ShowAlert(Arg.Any<string>(), Arg.Any<string>());
    }

    [Test]
    public async Task OnDeleteConfigurationSubmitted_WhenNameNullOrEmpty_DoesNothing()
    {
        await _sut.OnDeleteConfigurationSubmitted(string.Empty);

        _dialogService.DidNotReceive().ShowConfirm(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await _configManager.DidNotReceive().RemoveTunnelConfigurationAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task OnDeleteConfigurationSubmitted_WhenUserCancels_DoesNotDelete()
    {
        _dialogService.ShowConfirm("Confirm Deletion", Arg.Any<string>(), "Delete", "Cancel").Returns(false);

        await _sut.OnDeleteConfigurationSubmitted("uat-db");

        await _configManager.DidNotReceive().RemoveTunnelConfigurationAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _navigationManager.DidNotReceive().Pop();
    }

    [Test]
    public async Task OnDeleteConfigurationSubmitted_WhenUserConfirms_RemovesConfigShowsSuccessAndPops()
    {
        _dialogService.ShowConfirm("Confirm Deletion", Arg.Is<string>(m => m.Contains("uat-db")), "Delete", "Cancel").Returns(true);

        await _sut.OnDeleteConfigurationSubmitted("uat-db");

        await _configManager.Received(1).RemoveTunnelConfigurationAsync("uat-db", Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert("Success", "Tunnel configuration 'uat-db' deleted successfully!");
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public async Task OnDeleteConfigurationSubmitted_WhenRemoveThrows_ShowsErrorAndDoesNotPop()
    {
        _dialogService.ShowConfirm(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _configManager
            .RemoveTunnelConfigurationAsync("uat-db", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Locked")));

        await _sut.OnDeleteConfigurationSubmitted("uat-db");

        _dialogService.Received(1).ShowAlert("Error", "Failed to delete configuration: Locked");
        _navigationManager.DidNotReceive().Pop();
    }

    [Test]
    public async Task HandleKillAllTunnels_WhenCancelled_DoesNotCloseTunnels()
    {
        _dialogService.ShowConfirm("Kill all tunnels", Arg.Any<string>(), "Kill", "Cancel").Returns(false);

        await _sut.HandleKillAllTunnels();

        await _tunnelManager.DidNotReceive().CloseAllTunnels();
        _stateManager.DidNotReceive().ClearTunnelStates();
    }

    [Test]
    public async Task HandleKillAllTunnels_WhenConfirmed_ClosesAllTunnelsClearsStateAndAlerts()
    {
        _dialogService.ShowConfirm("Kill all tunnels", Arg.Any<string>(), "Kill", "Cancel").Returns(true);

        await _sut.HandleKillAllTunnels();

        await _tunnelManager.Received(1).CloseAllTunnels();
        _stateManager.Received(1).ClearTunnelStates();
        _dialogService.Received(1).ShowAlert("Tunnels Killed", "Tunnels have been successfully closed");
    }

    [Test]
    public async Task HandleKillTunnel_WhenCancelled_DoesNotCloseTunnel()
    {
        _dialogService.ShowConfirm("Kill tunnel", Arg.Is<string>(m => m.Contains("uat")), "Kill", "Cancel").Returns(false);

        await _sut.HandleKillTunnel("uat");

        await _tunnelManager.DidNotReceive().CloseTunnelConnection(Arg.Any<string>());
        _stateManager.DidNotReceive().ClearTunnel(Arg.Any<string>());
    }

    [Test]
    public async Task HandleKillTunnel_WhenConfirmed_ClosesTunnelClearsStateAndAlerts()
    {
        _dialogService.ShowConfirm("Kill tunnel", Arg.Is<string>(m => m.Contains("uat")), "Kill", "Cancel").Returns(true);

        await _sut.HandleKillTunnel("uat");

        await _tunnelManager.Received(1).CloseTunnelConnection("uat");
        _stateManager.Received(1).ClearTunnel("uat");
        _dialogService.Received(1).ShowAlert("Tunnel Killed", "Tunnel 'uat' has been successfully closed");
    }

    [Test]
    public async Task CheckDependencyInstallation_WhenAllPresent_ShowsSuccessAlertAndClosesStatus()
    {
        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((0, "aws-cli/2.15"));
        _processRunner.RunAsync("granted", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((0, "v0.25.0"));
        _processRunner.RunAsync("session-manager-plugin", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((0, "The Session Manager plugin was installed successfully."));

        await _sut.CheckDependencyInstallation();

        _dialogService.Received(1).ShowStatus("Checking Dependencies installed", Arg.Any<string>());
        _dialogService.Received(1).CloseStatus();
        _dialogService.Received(1).ShowAlert("System Package Requirements", "All required third party packages are installed!");
    }

    [Test]
    public async Task CheckDependencyInstallation_WhenSomeMissing_ListsAllMissingDependencies()
    {
        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((-1, "not found"));
        _processRunner.RunAsync("granted", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((0, "ok"));
        _processRunner.RunAsync("session-manager-plugin", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns((1, "missing"));

        await _sut.CheckDependencyInstallation();

        _dialogService.Received(1).CloseStatus();
        _dialogService.Received(1).ShowAlert(
            "Checking Dependencies installed",
            Arg.Is<string>(m =>
                m.Contains("AWS CLI is not installed or not in the system path.") &&
                !m.Contains("Granted is not installed") &&
                m.Contains("Session Manager Plugin is not installed or not in the system path.")));
    }

    [Test]
    public async Task CheckDependencyInstallation_WhenRunnerThrows_ClosesStatusAndReportsUnexpectedError()
    {
        _processRunner.RunAsync("aws", Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(int, string)>(new InvalidOperationException("Boom")));

        await _sut.CheckDependencyInstallation();

        _dialogService.Received(1).CloseStatus();
        _dialogService.Received(1).ShowAlert(
            "Checking Dependencies installed",
            Arg.Is<string>(m => m.Contains("Unexpected error checking dependencies: Boom")));
    }

    [Test]
    public async Task HandleToggleAutoReconnect_TogglesBooleanSavesAndAlerts()
    {
        var configFile = new ConfigFile { AutoReconnect = true };
        _configManager.Config.Returns(configFile);

        await _sut.HandleToggleAutoReconnect();

        Assert.That(configFile.AutoReconnect, Is.False);
        await _configManager.Received(1).SaveFullConfigAsync(Arg.Any<CancellationToken>());
        _dialogService.Received(1).ShowAlert("Program Options", "Auto Reconnect is now Disabled");

        await _sut.HandleToggleAutoReconnect();

        Assert.That(configFile.AutoReconnect, Is.True);
        _dialogService.Received(1).ShowAlert("Program Options", "Auto Reconnect is now Enabled");
    }

    [Test]
    public async Task HandleToggleAutoReconnect_WhenSaveThrows_ShowsErrorAlert()
    {
        _configManager.SaveFullConfigAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Denied")));

        await _sut.HandleToggleAutoReconnect();

        _dialogService.Received(1).ShowAlert("Error", "Failed to update Auto Reconnect setting: Denied");
    }
}
