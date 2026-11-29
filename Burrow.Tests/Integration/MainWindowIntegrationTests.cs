using Burrow.Startup;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Services;
using Burrow.Startup.Views;
using Burrow.Tests.TestHelpers;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.Views;

namespace Burrow.Tests.Integration;

[TestFixture]
public class MainWindowIntegrationTests
{
    private IApplication _app = null!;
    private MenuNavigationManager _navigationManager = null!;
    private ApplicationStateManager _stateManager = null!;
    private ISsmConnectionConfigurationManager _configManager = null!;
    private IDialogService _dialogService = null!;
    private IMenuService _menuService = null!;
    private IAwsService _awsService = null!;
    private MenuHandler _menuHandler = null!;
    private ViewFactory _viewFactory = null!;
    private MenuBarHelper _menuBarHelper = null!;

    [SetUp]
    public void SetUp()
    {
        _app = Substitute.For<IApplication>();
        _app.When(a => a.Invoke(Arg.Any<Action>())).Do(ci => ci.Arg<Action>().Invoke());

        _navigationManager = new MenuNavigationManager(MainMenuOptions.OpenSsmTunnels);
        _stateManager = new ApplicationStateManager();
        _configManager = Substitute.For<ISsmConnectionConfigurationManager>();
        _configManager.Config.Returns(new ConfigFile());
        _configManager.GetTunnelConfigNames().Returns(["uat-db"]);

        _dialogService = Substitute.For<IDialogService>();
        _menuService = Substitute.For<IMenuService>();
        _awsService = Substitute.For<IAwsService>();
        _awsService.GetAwsProfileNames().Returns(["default", "dev"]);

        _menuHandler = new MenuHandler(_navigationManager, _configManager, _stateManager, _dialogService, _menuService);
        _viewFactory = new ViewFactory(_navigationManager, _menuHandler, _menuService, _awsService, _configManager, _stateManager);
        _menuBarHelper = new MenuBarHelper(_app, _menuHandler, _stateManager, _menuService);
    }

    [TearDown]
    public void TearDown()
    {
        _app.Dispose();
    }

    private MainWindow CreateWindow() => new(
        _navigationManager,
        _menuHandler,
        _menuService,
        _viewFactory,
        _dialogService,
        _stateManager,
        _app,
        _menuBarHelper);

    [Test]
    public void Constructor_WiresRootViewMenuBarStatusBarAndTunnelStatusPanel()
    {
        using var window = CreateWindow();

        Assert.That(window.Title, Is.EqualTo("Burrow 🦫"));
        _dialogService.Received(1).SetRootView(window);
        Assert.That(ViewTreeHelpers.FindAll<MenuBar>(window), Has.Count.EqualTo(1));
        Assert.That(ViewTreeHelpers.FindAll<StatusBar>(window), Has.Count.EqualTo(1));
        Assert.That(ViewTreeHelpers.FindAll<TunnelStatusView>(window), Has.Count.EqualTo(1));
    }

    [Test]
    public void NavigationChanged_RefreshesRenderedMenuView()
    {
        using var window = CreateWindow();
        window.BeginInit();
        window.EndInit();

        var initialList = ViewTreeHelpers.FindFirst<ListView>(window);
        Assert.That(initialList.Source!.Count, Is.EqualTo(Enum.GetValues<MainMenuOptions>().Length));

        _navigationManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);

        var profileList = ViewTreeHelpers.FindFirst<ListView>(window);
        Assert.That(profileList.Source!.Count, Is.EqualTo(2));
    }

    [Test]
    public void TunnelStatesChanged_UpdatesBothTunnelStatusViewAndCloseTunnelsMenuBar()
    {
        using var window = CreateWindow();

        _stateManager.UpdateTunnelState("uat-db", TunnelStateStatus.Connected, localPort: 5432);

        var statusView = ViewTreeHelpers.FindFirst<TunnelStatusView>(window);
        var statusLabel = ViewTreeHelpers.FindFirst<Label>(statusView);
        Assert.That(statusLabel.Text, Does.Contain("✅ uat-db:5432 (Connected)"));

        var menuBar = ViewTreeHelpers.FindFirst<MenuBar>(window);
        var closeTunnelsMenu = menuBar.SubViews.OfType<MenuBarItem>().ElementAt(1);
        var tunnelMenuItems = closeTunnelsMenu.PopoverMenu!.Root!.SubViews.OfType<MenuItem>().ToList();
        Assert.That(tunnelMenuItems.Select(i => i.Title), Is.EqualTo(new[] { "uat-db" }));
    }

    [Test]
    public void EscapeKey_CancelsActiveOperationBeforePoppingNavigation()
    {
        using var window = CreateWindow();
        _navigationManager.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
        _menuService.TryCancelActiveOperation().Returns(true);

        window.NewKeyDownEvent(Key.Esc);

        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(OpenSsmTunnelsSubMenu.SelectAwsProfile));

        _menuService.TryCancelActiveOperation().Returns(false);
        window.NewKeyDownEvent(Key.Esc);

        Assert.That(_navigationManager.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
    }

    [Test]
    public void MenuHandlerEvents_RouteQuitToAppAndMessageToDialogService()
    {
        using var window = CreateWindow();

        _menuHandler.HandleMainMenuSelection(MainMenuOptions.Exit);
        _app.Received(1).RequestStop();

        _menuHandler.HandleMainMenuSelection((MainMenuOptions)123);
        _dialogService.Received(1).ShowAlert("Selection", "Selected: 123");
    }
}
