using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;

namespace Burrow.Tests.Unit.Models;

[TestFixture]
public class MenuNavigationManagerTests
{
    private MenuNavigationManager _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new MenuNavigationManager(MainMenuOptions.OpenSsmTunnels);
    }

    [Test]
    public void Constructor_InitializesWithInitialMenuAndCannotGoBack()
    {
        Assert.That(_sut.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(_sut.CanGoBack, Is.False);
    }

    [Test]
    public void NavigateTo_PushesNewStateUpdatesCanGoBackAndFiresEvent()
    {
        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        _sut.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);

        Assert.That(_sut.CurrentMenuState, Is.EqualTo(OpenSsmTunnelsSubMenu.SelectAwsProfile));
        Assert.That(_sut.CanGoBack, Is.True);
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void Push_PushesNewStateAndFiresEvent()
    {
        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        _sut.Push(ProgramOptionsSubMenu.ToggleAutoReconnect);

        Assert.That(_sut.CurrentMenuState, Is.EqualTo(ProgramOptionsSubMenu.ToggleAutoReconnect));
        Assert.That(_sut.CanGoBack, Is.True);
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void Pop_WhenAtRoot_ReturnsFalseAndDoesNotFireEvent()
    {
        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        var result = _sut.Pop();

        Assert.That(result, Is.False);
        Assert.That(_sut.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void Pop_WhenNested_RestoresPreviousMenuReturnsTrueAndFiresEvent()
    {
        _sut.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
        _sut.NavigateTo(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);

        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        Assert.That(_sut.Pop(), Is.True);
        Assert.That(_sut.CurrentMenuState, Is.EqualTo(OpenSsmTunnelsSubMenu.SelectAwsProfile));
        Assert.That(_sut.CanGoBack, Is.True);

        Assert.That(_sut.Pop(), Is.True);
        Assert.That(_sut.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(_sut.CanGoBack, Is.False);
        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public void ResetToRoot_WhenAtRoot_DoesNotFireEvent()
    {
        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        _sut.ResetToRoot();

        Assert.That(_sut.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void ResetToRoot_WhenMultipleLevelsDeep_UnwindsToRootAndFiresEventOnce()
    {
        _sut.NavigateTo(OpenSsmTunnelsSubMenu.SelectAwsProfile);
        _sut.NavigateTo(OpenSsmTunnelsSubMenu.SelectTunnelsToOpen);
        _sut.NavigateTo(SsmConfigurationScreenOptions.EditSsmConfiguration);

        int changes = 0;
        _sut.NavigationChanged += () => changes++;

        _sut.ResetToRoot();

        Assert.That(_sut.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(_sut.CanGoBack, Is.False);
        Assert.That(changes, Is.EqualTo(1));
    }
}
