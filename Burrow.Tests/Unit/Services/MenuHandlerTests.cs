using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class MenuHandlerTests
{
    private IMenuNavigationManager _navigationManager = null!;
    private ISsmConnectionConfigurationManager _configManager = null!;
    private IApplicationStateManager _stateManager = null!;
    private IDialogService _dialogService = null!;
    private IMenuService _menuService = null!;
    private IProcessRunner _processRunner = null!;
    private MenuHandler _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _navigationManager = Substitute.For<IMenuNavigationManager>();
        _configManager = Substitute.For<ISsmConnectionConfigurationManager>();
        _stateManager = Substitute.For<IApplicationStateManager>();
        _dialogService = Substitute.For<IDialogService>();
        _menuService = Substitute.For<IMenuService>();
        _processRunner = Substitute.For<IProcessRunner>();

        _configManager.Config.Returns(new ConfigFile());

        _sut = new MenuHandler(
            _navigationManager,
            _configManager,
            _stateManager,
            _dialogService,
            _menuService,
            _processRunner);
    }

    [Test]
    public void TryCancelActiveOperation_DelegatesToMenuService()
    {
        _menuService.TryCancelActiveOperation().Returns(true);

        var cancelled = _sut.TryCancelActiveOperation();

        Assert.That(cancelled, Is.True);
        _menuService.Received(1).TryCancelActiveOperation();
    }

    [Test]
    public void HandleMainMenuSelection_OpenSsmTunnels_NavigatesToSelectAwsProfile()
    {
        _sut.HandleMainMenuSelection(MainMenuOptions.OpenSsmTunnels);

        _navigationManager.Received(1).NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
    }

    [Test]
    public void HandleMainMenuSelection_ModifySsmTunnelConfigurations_NavigatesToConfigScreenMenu()
    {
        _sut.HandleMainMenuSelection(MainMenuOptions.ModifySsmTunnelConfigurations);

        _navigationManager.Received(1).NavigateTo(SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu);
    }

    [Test]
    public void HandleMainMenuSelection_CloseAllTunnels_InvokesHandleKillAllTunnels()
    {
        _sut.HandleMainMenuSelection(MainMenuOptions.CloseAllTunnels);

        _menuService.Received(1).HandleKillAllTunnels();
    }

    [Test]
    public void HandleMainMenuSelection_ProgramOptions_NavigatesToProgramOptionsSubMenu()
    {
        _sut.HandleMainMenuSelection(MainMenuOptions.ProgramOptions);

        _navigationManager.Received(1).NavigateTo(ProgramOptionsSubMenu.ToggleAutoReconnect);
    }

    [Test]
    public void HandleMainMenuSelection_Exit_RaisesRequestQuit()
    {
        bool quitRaised = false;
        _sut.RequestQuit += () => quitRaised = true;

        _sut.HandleMainMenuSelection(MainMenuOptions.Exit);

        Assert.That(quitRaised, Is.True);
    }

    [Test]
    public void HandleMainMenuSelection_UnknownOption_RaisesRequestMessage()
    {
        (string Title, string Message)? captured = null;
        _sut.RequestMessage += (t, m) => captured = (t, m);

        _sut.HandleMainMenuSelection((MainMenuOptions)999);

        Assert.That(captured, Is.EqualTo(("Selection", "Selected: 999")));
    }

    [Test]
    public void HandleModifySubMenuSelection_AddNew_ClearsPendingEditAndNavigates()
    {
        _sut.HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);

        Received.InOrder(() =>
        {
            _stateManager.ClearPendingEditConfiguration();
            _navigationManager.NavigateTo(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
        });
    }

    [Test]
    public void HandleModifySubMenuSelection_Modify_NavigatesToModifyList()
    {
        _sut.HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration);

        _navigationManager.Received(1).NavigateTo(ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration);
    }

    [Test]
    public void HandleModifySubMenuSelection_Delete_NavigatesToDeleteList()
    {
        _sut.HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);

        _navigationManager.Received(1).NavigateTo(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);
    }

    [Test]
    public void HandleModifySubMenuSelection_Unknown_RaisesRequestMessage()
    {
        (string Title, string Message)? captured = null;
        _sut.RequestMessage += (t, m) => captured = (t, m);

        _sut.HandleModifySubMenuSelection((ModifySsmTunnelConfigurationsSubMenu)99);

        Assert.That(captured, Is.EqualTo(("Selection", "Selected: 99")));
    }

    [Test]
    public async Task HandleNavigateToEditConfiguration_SetsMatchingConfigAndNavigatesToEdit()
    {
        var target = TestDataFactory.CreateInstanceIdConfig("staging-db");
        _configManager.Config.Returns(new ConfigFile
        {
            SsmConnectionConfigurations = [TestDataFactory.CreateInstanceIdConfig("uat-db"), target]
        });

        await _sut.HandleNavigateToEditConfiguration("staging-db");

        Received.InOrder(() =>
        {
            _stateManager.SetPendingEditConfiguration(target);
            _navigationManager.NavigateTo(SsmConfigurationScreenOptions.EditSsmConfiguration);
        });
    }

    [Test]
    public async Task HandleNavigateToEditConfiguration_WhenConfigNotFound_SetsNullPendingEditAndNavigates()
    {
        await _sut.HandleNavigateToEditConfiguration("missing");

        _stateManager.Received(1).SetPendingEditConfiguration(null);
        _navigationManager.Received(1).NavigateTo(SsmConfigurationScreenOptions.EditSsmConfiguration);
    }

    [Test]
    public void HandleProgramSubMenuSelection_ToggleAutoReconnect_CallsMenuService()
    {
        _sut.HandleProgramSubMenuSelection(ProgramOptionsSubMenu.ToggleAutoReconnect);

        _menuService.Received(1).HandleToggleAutoReconnect();
    }

    [Test]
    public void HandleProgramSubMenuSelection_Unknown_RaisesRequestMessage()
    {
        (string Title, string Message)? captured = null;
        _sut.RequestMessage += (t, m) => captured = (t, m);

        _sut.HandleProgramSubMenuSelection((ProgramOptionsSubMenu)77);

        Assert.That(captured, Is.EqualTo(("SubMenu Action", "Selected: 77")));
    }

    [TestCase(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId)]
    [TestCase(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags)]
    public void HandleAddSsmConfigurationOptionSubOptions_NavigatesToSelectedOption(
        AddNewSsmConfigurationOptionSubOptionsMenu option)
    {
        _sut.HandleAddSsmConfigurationOptionSubOptions(option);

        _navigationManager.Received(1).NavigateTo(option);
    }

    [Test]
    public void ShowAbout_DelegatesToDialogService()
    {
        _sut.ShowAbout();

        _dialogService.Received(1).ShowAboutInfo();
    }

    [Test]
    public void OpenConfigFileLocation_OpensConfiguredPathInShell()
    {
        _configManager.GetConfigFileLocation().Returns(@"C:\Temp\Burrow\config.json");

        _sut.OpenConfigFileLocation();

        _processRunner.Received(1).OpenInShell(@"C:\Temp\Burrow\config.json");
    }
}
