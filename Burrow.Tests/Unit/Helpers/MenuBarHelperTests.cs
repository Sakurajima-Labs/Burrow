using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.Views;

namespace Burrow.Tests.Unit.Helpers;

[TestFixture]
public class MenuBarHelperTests
{
    private IApplication _app = null!;
    private IMenuHandler _menuHandler = null!;
    private IApplicationStateManager _stateManager = null!;
    private IMenuService _menuService = null!;
    private MenuBarHelper _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _app = Substitute.For<IApplication>();
        _menuHandler = Substitute.For<IMenuHandler>();
        _stateManager = Substitute.For<IApplicationStateManager>();
        _menuService = Substitute.For<IMenuService>();
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>());

        _sut = new MenuBarHelper(_app, _menuHandler, _stateManager, _menuService);
    }

    [TearDown]
    public void TearDown()
    {
        _app.Dispose();
    }

    [Test]
    public void BuildMenuBar_ReturnsFileCloseTunnelsAndHelpMenus()
    {
        var menus = _sut.BuildMenuBar();

        Assert.That(menus, Has.Length.EqualTo(3));
        Assert.That(menus[0].Title, Is.EqualTo("_File"));
        Assert.That(menus[1].Title, Is.EqualTo("_Close Tunnels"));
        Assert.That(menus[2].Title, Is.EqualTo("_Help"));
    }

    [Test]
    public void BuildMenuBar_FileQuitAction_RequestsAppStop()
    {
        var menus = _sut.BuildMenuBar();
        var fileItems = GetMenuItems(menus[0]);

        Assert.That(fileItems, Has.Count.EqualTo(1));
        Assert.That(fileItems[0].Title, Is.EqualTo("_Quit"));

        fileItems[0].Action!.Invoke();

        _app.Received(1).RequestStop();
    }

    [Test]
    public void BuildMenuBar_WhenNoActiveTunnels_ShowsDisabledPlaceholder()
    {
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>
        {
            ["failed-db"] = new("failed-db", 5432, TunnelStateStatus.Failed, "boom"),
            ["disconnected-db"] = new("disconnected-db", 5433, TunnelStateStatus.Disconnected)
        });

        var menus = _sut.BuildMenuBar();
        var tunnelItems = GetMenuItems(menus[1]);

        Assert.That(tunnelItems, Has.Count.EqualTo(1));
        Assert.That(tunnelItems[0].Title, Is.EqualTo("(No tunnels open)"));
        Assert.That(tunnelItems[0].Enabled, Is.False);
    }

    [Test]
    public void BuildMenuBar_WithActiveTunnels_IncludesConnectedConnectingAndReconnectingOnly()
    {
        _stateManager.TunnelStates.Returns(new Dictionary<string, TunnelStatusEntry>
        {
            ["conn-db"] = new("conn-db", 5432, TunnelStateStatus.Connected),
            ["starting-db"] = new("starting-db", 5433, TunnelStateStatus.Connecting),
            ["retry-db"] = new("retry-db", 5434, TunnelStateStatus.Reconnecting),
            ["dead-db"] = new("dead-db", 5435, TunnelStateStatus.Failed),
            ["closed-db"] = new("closed-db", 5436, TunnelStateStatus.Disconnected)
        });

        var menus = _sut.BuildMenuBar();
        var tunnelItems = GetMenuItems(menus[1]);

        Assert.That(tunnelItems.Select(i => i.Title), Is.EquivalentTo(new[] { "conn-db", "starting-db", "retry-db" }));
        var connItem = tunnelItems.Single(i => i.Title == "conn-db");
        Assert.That(connItem.HelpText, Is.EqualTo("5432"));

        connItem.Action!.Invoke();

        _menuService.Received(1).HandleKillTunnel("conn-db");
    }

    [Test]
    public void BuildMenuBar_HelpMenuItems_WireCheckDependenciesAndAbout()
    {
        var menus = _sut.BuildMenuBar();
        var helpItems = GetMenuItems(menus[2]);

        Assert.That(helpItems, Has.Count.EqualTo(2));
        Assert.That(helpItems[0].Title, Is.EqualTo("_Check Dependencies Installed"));
        Assert.That(helpItems[1].Title, Is.EqualTo("_About"));

        helpItems[0].Action!.Invoke();
        helpItems[1].Action!.Invoke();

        _menuService.Received(1).CheckDependencyInstallation();
        _menuHandler.Received(1).ShowAbout();
    }

    [Test]
    public void BuildStatusBar_ContainsF4OpenConfigAndF5QuitShortcuts()
    {
        using var statusBar = _sut.BuildStatusBar();
        var shortcuts = statusBar.SubViews.OfType<Shortcut>().ToList();

        Assert.That(shortcuts, Has.Count.EqualTo(2));
        Assert.That(shortcuts[0].Key, Is.EqualTo(Key.F4));
        Assert.That(shortcuts[0].Title, Is.EqualTo("Open Config File"));
        Assert.That(shortcuts[1].Key, Is.EqualTo(Key.F5));
        Assert.That(shortcuts[1].Title, Is.EqualTo("Quit"));

        shortcuts[0].Action!.Invoke();
        shortcuts[1].Action!.Invoke();

        _menuHandler.Received(1).OpenConfigFileLocation();
        _app.Received(1).RequestStop();
    }

    private static List<MenuItem> GetMenuItems(MenuBarItem menuBarItem)
    {
        return menuBarItem.PopoverMenu?.Root?.SubViews.OfType<MenuItem>().ToList() ?? [];
    }
}
