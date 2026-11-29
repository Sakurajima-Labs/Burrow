using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Integration;

[TestFixture]
public class ConfigurationLifecycleIntegrationTests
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
    private MenuHandler _menuHandler = null!;

    [SetUp]
    public async Task SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Burrow_ConfigFlow_{Guid.NewGuid():N}");
        _configManager = new SsmConnectionConfigurationManager(_tempDir);
        await _configManager.LoadConfigurationAsync();

        _navigationManager = new MenuNavigationManager(MainMenuOptions.OpenSsmTunnels);
        _stateManager = new ApplicationStateManager();
        _dialogService = Substitute.For<IDialogService>();
        _processRunner = Substitute.For<IProcessRunner>();
        _tunnelManager = new TunnelManagerService(_processRunner, TimeSpan.FromMilliseconds(30), TimeSpan.FromMilliseconds(5));
        _awsService = new AwsService(
            _tunnelManager,
            _configManager,
            _dialogService,
            _navigationManager,
            _stateManager,
            _processRunner,
            Path.Combine(_tempDir, "aws-config"),
            TimeSpan.FromMilliseconds(5));
        _menuService = new MenuService(
            _dialogService,
            _awsService,
            _configManager,
            _navigationManager,
            _stateManager,
            _tunnelManager,
            _processRunner);
        _menuHandler = new MenuHandler(
            _navigationManager,
            _configManager,
            _stateManager,
            _dialogService,
            _menuService,
            _processRunner);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public async Task FullCrudFlow_AddEditRenameAndDeleteConfiguration_PersistsAcrossReloads()
    {
        // Navigate: Main -> Modify Menu -> Add -> Link by InstanceId
        _menuHandler.HandleMainMenuSelection(MainMenuOptions.ModifySsmTunnelConfigurations);
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu));

        _menuHandler.HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration));

        _menuHandler.HandleAddSsmConfigurationOptionSubOptions(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId);
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId));

        // Add config
        await _menuService.OnAddNewConfigurationSubmitted(TestDataFactory.CreateInstanceIdConfig("uat-db", localPort: 5432));
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration));
        Assert.That(_configManager.GetTunnelConfigNames(), Is.EqualTo(new[] { "uat-db" }));

        // Navigate to edit & rename
        await _menuHandler.HandleNavigateToEditConfiguration("uat-db");
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(SsmConfigurationScreenOptions.EditSsmConfiguration));
        Assert.That(_stateManager.GetPendingEditConfiguration()?.Name, Is.EqualTo("uat-db"));

        await _menuService.OnEditConfigurationSubmitted(TestDataFactory.CreateInstanceIdConfig("staging-db", localPort: 15432));
        Assert.That(_stateManager.GetPendingEditConfiguration(), Is.Null);

        // Verify disk state after rename
        var afterEdit = new SsmConnectionConfigurationManager(_tempDir);
        await afterEdit.LoadConfigurationAsync();
        Assert.That(afterEdit.GetTunnelConfigNames(), Is.EqualTo(new[] { "staging-db" }));
        Assert.That(afterEdit.Config.SsmConnectionConfigurations[0].DatabaseLocalPort, Is.EqualTo(15432));

        // Delete with confirmation
        _dialogService.ShowConfirm("Confirm Deletion", Arg.Any<string>(), "Delete", "Cancel").Returns(true);
        await _menuService.OnDeleteConfigurationSubmitted("staging-db");

        var afterDelete = new SsmConnectionConfigurationManager(_tempDir);
        await afterDelete.LoadConfigurationAsync();
        Assert.That(afterDelete.GetTunnelConfigNames(), Is.Empty);
    }

    [Test]
    public async Task ToggleAutoReconnect_ViaProgramOptionsFlow_PersistsToDisk()
    {
        Assert.That(_configManager.Config.AutoReconnect, Is.True);

        _menuHandler.HandleMainMenuSelection(MainMenuOptions.ProgramOptions);
        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(ProgramOptionsSubMenu.ToggleAutoReconnect));

        await _menuService.HandleToggleAutoReconnect();

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();
        Assert.That(reloaded.Config.AutoReconnect, Is.False);
    }
}
