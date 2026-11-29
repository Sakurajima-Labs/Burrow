using Burrow.Startup.Models.Results;
using Burrow.Startup.Services;
using Burrow.Tests.TestHelpers;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Tests.Unit.Services;

[TestFixture]
public class DialogServiceTests
{
    private IApplication _app = null!;
    private DialogService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _app = Substitute.For<IApplication>();
        _app.When(a => a.Invoke(Arg.Any<Action>())).Do(ci => ci.Arg<Action>().Invoke());
        _sut = new DialogService(_app);
    }

    [TearDown]
    public void TearDown()
    {
        _app.Dispose();
    }

    [Test]
    public void BuildPostTunnelOpenMessasge_FormatsSuccessAndFailureEntries()
    {
        var results = new Dictionary<string, TunnelSpawnResult>
        {
            ["uat-db"] = TunnelSpawnResult.AsSuccess(),
            ["prod-db"] = TunnelSpawnResult.AsFailure("Access denied")
        };

        var message = _sut.BuildPostTunnelOpenMessasge(results);

        Assert.That(message, Does.Contain("Profile: uat-db opened successfully"));
        Assert.That(message, Does.Contain("Profile: prod-db failed to open, error: Access denied"));
    }

    [Test]
    public void BuildPostTunnelOpenMessasge_WhenEmpty_ReturnsEmptyString()
    {
        var message = _sut.BuildPostTunnelOpenMessasge(new Dictionary<string, TunnelSpawnResult>());

        Assert.That(message, Is.EqualTo(string.Empty));
    }

    [Test]
    public void ShowStatus_AddsOverlayDialogToRootViewAndUpdatesInPlaceOnSecondCall()
    {
        using var root = new View();
        _sut.SetRootView(root);

        _sut.ShowStatus("Connecting", "Opening tunnel...");

        var dialogs = ViewTreeHelpers.FindAll<Dialog>(root);
        Assert.That(dialogs, Has.Count.EqualTo(1));
        Assert.That(dialogs[0].Title, Is.EqualTo("Connecting"));
        var label = ViewTreeHelpers.FindFirst<Label>(dialogs[0]);
        Assert.That(label.Text, Is.EqualTo("Opening tunnel..."));

        _sut.ShowStatus("Still Working", "Almost done...");

        Assert.That(ViewTreeHelpers.FindAll<Dialog>(root), Has.Count.EqualTo(1));
        Assert.That(dialogs[0].Title, Is.EqualTo("Still Working"));
        Assert.That(label.Text, Is.EqualTo("Almost done..."));

        _sut.CloseStatus();
        Assert.That(ViewTreeHelpers.FindAll<Dialog>(root), Is.Empty);
    }

    [Test]
    public void CloseStatus_WhenNoStatusActive_DoesNotThrow()
    {
        using var root = new View();
        _sut.SetRootView(root);

        Assert.DoesNotThrow(() => _sut.CloseStatus());
    }
}
