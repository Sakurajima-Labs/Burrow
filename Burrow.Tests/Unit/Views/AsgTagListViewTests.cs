using Burrow.Startup.Views;
using Burrow.Tests.TestHelpers;
using Terminal.Gui.Input;
using Terminal.Gui.Views;

namespace Burrow.Tests.Unit.Views;

[TestFixture]
public class AsgTagListViewTests
{
    [Test]
    public void Constructor_WithoutInitialTags_CreatesOneBlankRowAndGetTagsReturnsEmpty()
    {
        using var view = new AsgTagListView();

        var textFields = ViewTreeHelpers.FindAll<TextField>(view);
        Assert.That(textFields, Has.Count.EqualTo(2));
        Assert.That(view.GetTags(), Is.Empty);
    }

    [Test]
    public void Constructor_WithInitialTags_PopulatesRowsAndReturnsAllTags()
    {
        var initial = new Dictionary<string, string>
        {
            ["Environment"] = "prod",
            ["Role"] = "bastion"
        };

        using var view = new AsgTagListView(initial);

        var tags = view.GetTags();
        Assert.That(tags, Has.Count.EqualTo(2));
        Assert.That(tags["Environment"], Is.EqualTo("prod"));
        Assert.That(tags["Role"], Is.EqualTo("bastion"));
    }

    [Test]
    public void AddTagButton_AppendsNewRowAndPreservesExistingValues()
    {
        using var view = new AsgTagListView(new Dictionary<string, string> { ["Env"] = "uat" });
        var addButton = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_+ Add Tag");

        addButton.InvokeCommand(Command.Accept);

        var fields = ViewTreeHelpers.FindAll<TextField>(view);
        Assert.That(fields, Has.Count.EqualTo(4));
        fields[2].Text = "  Service  ";
        fields[3].Text = "  api  ";

        var tags = view.GetTags();
        Assert.That(tags, Has.Count.EqualTo(2));
        Assert.That(tags["Env"], Is.EqualTo("uat"));
        Assert.That(tags["Service"], Is.EqualTo("api"));
    }

    [Test]
    public void RemoveButton_WhenMultipleRows_RemovesTargetRow()
    {
        using var view = new AsgTagListView(new Dictionary<string, string>
        {
            ["First"] = "1",
            ["Second"] = "2"
        });

        var removeButtons = ViewTreeHelpers.FindAll<Button>(view, b => b.Text == "X");
        Assert.That(removeButtons, Has.Count.EqualTo(2));

        removeButtons[0].InvokeCommand(Command.Accept);

        var tags = view.GetTags();
        Assert.That(tags, Has.Count.EqualTo(1));
        Assert.That(tags["Second"], Is.EqualTo("2"));
    }

    [Test]
    public void RemoveButton_WhenOnlyOneRowRemains_ClearsFieldsInsteadOfRemovingRow()
    {
        using var view = new AsgTagListView(new Dictionary<string, string> { ["Only"] = "value" });
        var removeBtn = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "X");

        removeBtn.InvokeCommand(Command.Accept);

        var fields = ViewTreeHelpers.FindAll<TextField>(view);
        Assert.That(fields, Has.Count.EqualTo(2));
        Assert.That(fields[0].Text, Is.EqualTo(string.Empty));
        Assert.That(fields[1].Text, Is.EqualTo(string.Empty));
        Assert.That(view.GetTags(), Is.Empty);
    }

    [Test]
    public void GetTags_IgnoresBlankRowsAndRetainsHalfFilledRowsForValidation()
    {
        using var view = new AsgTagListView();
        var addButton = ViewTreeHelpers.FindFirst<Button>(view, b => b.Text == "_+ Add Tag");
        addButton.InvokeCommand(Command.Accept);

        var fields = ViewTreeHelpers.FindAll<TextField>(view);
        fields[0].Text = "   ";
        fields[1].Text = "   ";
        fields[2].Text = "KeyOnly";
        fields[3].Text = "";

        var tags = view.GetTags();
        Assert.That(tags, Has.Count.EqualTo(1));
        Assert.That(tags.ContainsKey("KeyOnly"), Is.True);
        Assert.That(tags["KeyOnly"], Is.EqualTo(string.Empty));
    }
}
