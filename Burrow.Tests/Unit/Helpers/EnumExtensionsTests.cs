using System.ComponentModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Models;

namespace Burrow.Tests.Unit.Helpers;

[TestFixture]
public class EnumExtensionsTests
{
    private enum TestEnum
    {
        [System.ComponentModel.Description("Custom Description")]
        WithDescription = 0,
        WithoutDescription = 1
    }

    [Test]
    public void GetDescription_WhenAttributePresent_ReturnsDescriptionText()
    {
        var result = EnumExtensions.GetDescription(TestEnum.WithDescription);

        Assert.That(result, Is.EqualTo("Custom Description"));
    }

    [Test]
    public void GetDescription_WhenAttributeMissing_ReturnsEnumName()
    {
        var result = EnumExtensions.GetDescription(TestEnum.WithoutDescription);

        Assert.That(result, Is.EqualTo("WithoutDescription"));
    }

    [Test]
    public void GetDescription_WhenUndefinedEnumValue_ReturnsNumericString()
    {
        var undefined = (TestEnum)999;

        var result = EnumExtensions.GetDescription(undefined);

        Assert.That(result, Is.EqualTo("999"));
    }

    [TestCase(MainMenuOptions.OpenSsmTunnels, "Open SSM Tunnel")]
    [TestCase(MainMenuOptions.ModifySsmTunnelConfigurations, "Modify SSM Configurations")]
    [TestCase(MainMenuOptions.CloseAllTunnels, "Close All Tunnels")]
    [TestCase(MainMenuOptions.ProgramOptions, "Program Options")]
    [TestCase(MainMenuOptions.Exit, "Exit Program")]
    public void GetDescription_MainMenuOptions_MatchesExpectedLabels(MainMenuOptions option, string expected)
    {
        Assert.That(EnumExtensions.GetDescription(option), Is.EqualTo(expected));
    }
}
