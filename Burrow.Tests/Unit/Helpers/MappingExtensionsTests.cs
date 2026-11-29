using Burrow.Startup.Helpers;

namespace Burrow.Tests.Unit.Helpers;

[TestFixture]
public class MappingExtensionsTests
{
    [Test]
    public void ConvertToObservableCollection_CopiesAllItemsInOrder()
    {
        IEnumerable<string> source = ["alpha", "beta", "gamma"];

        var result = source.ConvertToObservableCollection();

        Assert.That(result, Is.EqualTo(new[] { "alpha", "beta", "gamma" }));
    }

    [Test]
    public void ConvertToObservableCollection_WhenEmpty_ReturnsEmptyCollection()
    {
        var result = Array.Empty<string>().ConvertToObservableCollection();

        Assert.That(result, Is.Empty);
    }

    [Test]
    public void ConvertListToString_JoinsItemsWithCommaAndSpace()
    {
        var result = MappingExtensions.ConvertListToString(["uat", "staging", "prod"]);

        Assert.That(result, Is.EqualTo("uat, staging, prod"));
    }

    [Test]
    public void ConvertListToString_WhenSingleItem_ReturnsItemWithoutSeparator()
    {
        var result = MappingExtensions.ConvertListToString(["uat"]);

        Assert.That(result, Is.EqualTo("uat"));
    }

    [Test]
    public void ConvertListToString_WhenEmpty_ReturnsEmptyString()
    {
        var result = MappingExtensions.ConvertListToString([]);

        Assert.That(result, Is.EqualTo(string.Empty));
    }
}
