using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Services;
using Burrow.Startup.Views;
using Burrow.Tests.TestHelpers;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class ViewFactoryTests
{
    private IMenuNavigationManager _navigationManager = null!;
    private IMenuHandler _menuHandler = null!;
    private IMenuService _menuService = null!;
    private IAwsService _awsService = null!;
    private ISsmConnectionConfigurationManager _configManager = null!;
    private IApplicationStateManager _stateManager = null!;
    private ViewFactory _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _navigationManager = Substitute.For<IMenuNavigationManager>();
        _menuHandler = Substitute.For<IMenuHandler>();
        _menuService = Substitute.For<IMenuService>();
        _awsService = Substitute.For<IAwsService>();
        _configManager = Substitute.For<ISsmConnectionConfigurationManager>();
        _stateManager = Substitute.For<IApplicationStateManager>();

        _awsService.GetAwsProfileNames().Returns(["default", "dev"]);
        _configManager.GetTunnelConfigNames().Returns(["uat-db", "prod-db"]);

        _sut = new ViewFactory(
            _navigationManager,
            _menuHandler,
            _menuService,
            _awsService,
            _configManager,
            _stateManager);
    }

    [Test]
    public void CreateCurrentMenuView_MainMenuOptions_RendersListViewAndRoutesSelectionToMenuHandler()
    {
        _navigationManager.CurrentMenuState.Returns(MainMenuOptions.OpenSsmTunnels);

        using var view = _sut.CreateCurrentMenuView();
        var listView = view as ListView;

        Assert.That(listView, Is.Not.Null);
        Assert.That(listView!.Source!.Count, Is.EqualTo(Enum.GetValues<MainMenuOptions>().Length));

        listView.SelectedItem = (int)MainMenuOptions.ProgramOptions;
        listView.InvokeCommand(Command.Accept);

        _menuHandler.Received(1).HandleMainMenuSelection(MainMenuOptions.ProgramOptions);
    }

    [Test]
    public void CreateCurrentMenuView_SelectAwsProfile_PopulatesProfilesAndRoutesSelectionToMenuService()
    {
        _navigationManager.CurrentMenuState.Returns(OpenSsmTunnelsSubMenu.SelectAwsProfile);

        using var view = _sut.CreateCurrentMenuView();
        var listView = view as ListView;

        Assert.That(listView, Is.Not.Null);
        Assert.That(listView!.Source!.Count, Is.EqualTo(2));

        listView.SelectedItem = 1;
        listView.InvokeCommand(Command.Accept);

        _menuService.Received(1).HandleAwsProfileSelection("dev");
    }

    [Test]
    public void CreateCurrentMenuView_SelectTunnelsToOpen_WhenEmpty_ShowsPlaceholder()
    {
        _navigationManager.CurrentMenuState.Returns(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);
        _configManager.GetTunnelConfigNames().Returns(new List<string>());

        using var view = _sut.CreateCurrentMenuView();
        var label = ViewTreeHelpers.FindFirst<Label>(view);

        Assert.That(label.Text, Is.EqualTo("(No options found.)"));
    }

    [Test]
    public void CreateCurrentMenuView_SelectTunnelsToOpen_ConfirmSubmitsOnlyMarkedItemsAndCancelPops()
    {
        _navigationManager.CurrentMenuState.Returns(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);
        List<string>? submitted = null;
        _awsService.HandleOpenSsmTunnels(Arg.Do<List<string>>(items => submitted = items))
            .Returns(Task.CompletedTask);

        using var view = _sut.CreateCurrentMenuView();
        var listView = ViewTreeHelpers.FindFirst<ListView>(view);
        var confirmBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Confirm");
        var cancelBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Cancel");

        listView.Source!.SetMark(1, true);
        confirmBtn.InvokeCommand(Command.Accept);

        Assert.That(submitted, Is.EqualTo(new[] { "prod-db" }));

        cancelBtn.InvokeCommand(Command.Accept);
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public void CreateCurrentMenuView_LinkByInstanceId_SubmitPassesPopulatedConfigAndCancelPops()
    {
        _navigationManager.CurrentMenuState.Returns(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId);
        SsmConnectionConfiguration? submitted = null;
        _menuService.OnAddNewConfigurationSubmitted(Arg.Do<SsmConnectionConfiguration>(c => submitted = c))
            .Returns(Task.CompletedTask);

        using var view = _sut.CreateCurrentMenuView();
        var fields = ViewTreeHelpers.FindAll<TextField>(view);
        // Order: Name, Bastion, DbUrl, RemotePort, LocalPort, Region
        fields[0].Text = "staging";
        fields[1].Text = "i-999999";
        fields[2].Text = "staging.rds.local";
        fields[3].Text = "5432";
        fields[4].Text = "15432";
        fields[5].Text = "us-east-1";

        var saveBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Save");
        saveBtn.InvokeCommand(Command.Accept);

        Assert.That(submitted, Is.Not.Null);
        Assert.That(submitted!.Name, Is.EqualTo("staging"));
        Assert.That(submitted.BastianInstanceId, Is.EqualTo("i-999999"));
        Assert.That(submitted.DatabaseUrl, Is.EqualTo("staging.rds.local"));
        Assert.That(submitted.DatabaseRemotePort, Is.EqualTo(5432));
        Assert.That(submitted.DatabaseLocalPort, Is.EqualTo(15432));
        Assert.That(submitted.Region, Is.EqualTo("us-east-1"));
        Assert.That(submitted.UseAsgTagsForPairing, Is.False);

        var cancelBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Cancel");
        cancelBtn.InvokeCommand(Command.Accept);
        _navigationManager.Received(1).Pop();
    }

    [Test]
    public void CreateCurrentMenuView_LinkByAsgTags_SubmitBuildsAsgConfig()
    {
        _navigationManager.CurrentMenuState.Returns(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags);
        SsmConnectionConfiguration? submitted = null;
        _menuService.OnAddNewConfigurationSubmitted(Arg.Do<SsmConnectionConfiguration>(c => submitted = c))
            .Returns(Task.CompletedTask);

        using var view = _sut.CreateCurrentMenuView();
        var asgView = ViewTreeHelpers.FindFirst<AsgTagListView>(view);
        var tagFields = ViewTreeHelpers.FindAll<TextField>(asgView);
        tagFields[0].Text = "Env";
        tagFields[1].Text = "uat";

        var saveBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Save");
        saveBtn.InvokeCommand(Command.Accept);

        Assert.That(submitted, Is.Not.Null);
        Assert.That(submitted!.UseAsgTagsForPairing, Is.True);
        Assert.That(submitted.AsgTags["Env"], Is.EqualTo("uat"));
    }

    [Test]
    public void CreateCurrentMenuView_EditSsmConfiguration_WhenNoPendingEdit_ShowsPlaceholder()
    {
        _navigationManager.CurrentMenuState.Returns(SsmConfigurationScreenOptions.EditSsmConfiguration);
        _stateManager.GetPendingEditConfiguration().Returns((SsmConnectionConfiguration?)null);

        using var view = _sut.CreateCurrentMenuView();
        var label = ViewTreeHelpers.FindFirst<Label>(view);

        Assert.That(label.Text, Is.EqualTo("No configuration selected."));
    }

    [Test]
    public void CreateCurrentMenuView_EditSsmConfiguration_InstanceIdConfig_PrepopulatesAndSubmits()
    {
        var existing = TestDataFactory.CreateInstanceIdConfig(
            name: "existing-db",
            bastionInstanceId: "i-existing",
            databaseUrl: "existing.db",
            remotePort: 3306,
            localPort: 13306,
            region: "eu-west-1");
        _navigationManager.CurrentMenuState.Returns(SsmConfigurationScreenOptions.EditSsmConfiguration);
        _stateManager.GetPendingEditConfiguration().Returns(existing);

        SsmConnectionConfiguration? submitted = null;
        _menuService.OnEditConfigurationSubmitted(Arg.Do<SsmConnectionConfiguration>(c => submitted = c))
            .Returns(Task.CompletedTask);

        using var view = _sut.CreateCurrentMenuView();
        var updateBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Update");
        updateBtn.InvokeCommand(Command.Accept);

        Assert.That(submitted, Is.Not.Null);
        Assert.That(submitted!.Name, Is.EqualTo("existing-db"));
        Assert.That(submitted.BastianInstanceId, Is.EqualTo("i-existing"));
        Assert.That(submitted.DatabaseRemotePort, Is.EqualTo(3306));
        Assert.That(submitted.DatabaseLocalPort, Is.EqualTo(13306));
        Assert.That(submitted.Region, Is.EqualTo("eu-west-1"));
        Assert.That(submitted.UseAsgTagsForPairing, Is.False);
    }

    [Test]
    public void CreateCurrentMenuView_EditSsmConfiguration_AsgTagConfig_PrepopulatesAsgViewAndSubmits()
    {
        var existing = TestDataFactory.CreateAsgTagConfig(
            name: "asg-db",
            asgTags: new Dictionary<string, string> { ["Tier"] = "bastion" });
        _navigationManager.CurrentMenuState.Returns(SsmConfigurationScreenOptions.EditSsmConfiguration);
        _stateManager.GetPendingEditConfiguration().Returns(existing);

        SsmConnectionConfiguration? submitted = null;
        _menuService.OnEditConfigurationSubmitted(Arg.Do<SsmConnectionConfiguration>(c => submitted = c))
            .Returns(Task.CompletedTask);

        using var view = _sut.CreateCurrentMenuView();
        Assert.That(ViewTreeHelpers.FindAll<AsgTagListView>(view), Has.Count.EqualTo(1));

        var updateBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_Update");
        updateBtn.InvokeCommand(Command.Accept);

        Assert.That(submitted, Is.Not.Null);
        Assert.That(submitted!.UseAsgTagsForPairing, Is.True);
        Assert.That(submitted.AsgTags["Tier"], Is.EqualTo("bastion"));
    }

    [Test]
    public void CreateCurrentMenuView_ModifyAndDeleteConfigLists_RouteToExpectedHandlers()
    {
        _navigationManager.CurrentMenuState.Returns(ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration);
        using (var modifyView = (ListView)_sut.CreateCurrentMenuView())
        {
            modifyView.SelectedItem = 0;
            modifyView.InvokeCommand(Command.Accept);
        }
        _menuHandler.Received(1).HandleNavigateToEditConfiguration("uat-db");

        _navigationManager.CurrentMenuState.Returns(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);
        using (var deleteView = (ListView)_sut.CreateCurrentMenuView())
        {
            deleteView.SelectedItem = 1;
            deleteView.InvokeCommand(Command.Accept);
        }
        _menuService.Received(1).OnDeleteConfigurationSubmitted("prod-db");
    }

    [Test]
    public void CreateCurrentMenuView_SubMenus_RenderExpectedEnumMenus()
    {
        _navigationManager.CurrentMenuState.Returns(SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu);
        using (var v = (ListView)_sut.CreateCurrentMenuView())
        {
            v.SelectedItem = (int)ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration;
            v.InvokeCommand(Command.Accept);
        }
        _menuHandler.Received(1).HandleModifySubMenuSelection(ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration);

        _navigationManager.CurrentMenuState.Returns(ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration);
        using (var v = (ListView)_sut.CreateCurrentMenuView())
        {
            v.SelectedItem = (int)AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags;
            v.InvokeCommand(Command.Accept);
        }
        _menuHandler.Received(1).HandleAddSsmConfigurationOptionSubOptions(AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags);

        _navigationManager.CurrentMenuState.Returns(ProgramOptionsSubMenu.ToggleAutoReconnect);
        using (var v = (ListView)_sut.CreateCurrentMenuView())
        {
            v.SelectedItem = 0;
            v.InvokeCommand(Command.Accept);
        }
        _menuHandler.Received(1).HandleProgramSubMenuSelection(ProgramOptionsSubMenu.ToggleAutoReconnect);
    }
}
