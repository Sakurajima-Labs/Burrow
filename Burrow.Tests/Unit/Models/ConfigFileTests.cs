using System.ComponentModel.DataAnnotations;
using Burrow.Startup.Models;

namespace Burrow.Tests.Unit.Models;

[TestFixture]
public class ConfigFileTests
{
    [Test]
    public void ConfigFile_DefaultValues_AutoReconnectIsTrueAndConfigurationsEmpty()
    {
        var config = new ConfigFile();

        Assert.That(config.AutoReconnect, Is.True);
        Assert.That(config.SsmConnectionConfigurations, Is.Not.Null);
        Assert.That(config.SsmConnectionConfigurations, Is.Empty);
    }

    [Test]
    public void SsmConnectionConfiguration_StringProperties_TrimWhitespace()
    {
        var config = new SsmConnectionConfiguration
        {
            Name = "  uat-db  ",
            BastianInstanceId = "  i-12345  ",
            DatabaseUrl = "  db.internal.local  ",
            Region = "  ap-southeast-2  "
        };

        Assert.That(config.Name, Is.EqualTo("uat-db"));
        Assert.That(config.BastianInstanceId, Is.EqualTo("i-12345"));
        Assert.That(config.DatabaseUrl, Is.EqualTo("db.internal.local"));
        Assert.That(config.Region, Is.EqualTo("ap-southeast-2"));
    }

    [Test]
    public void SsmConnectionConfiguration_NullStringAssignments_CoerceToEmptyString()
    {
        var config = new SsmConnectionConfiguration
        {
            Name = null!,
            BastianInstanceId = null!,
            DatabaseUrl = null!,
            Region = null!
        };

        Assert.That(config.Name, Is.EqualTo(string.Empty));
        Assert.That(config.BastianInstanceId, Is.EqualTo(string.Empty));
        Assert.That(config.DatabaseUrl, Is.EqualTo(string.Empty));
        Assert.That(config.Region, Is.EqualTo(string.Empty));
    }

    [Test]
    public void SsmConnectionConfiguration_Defaults_HaveExpectedInitialValues()
    {
        var config = new SsmConnectionConfiguration();

        Assert.That(config.UseAsgTagsForPairing, Is.False);
        Assert.That(config.AsgTags, Is.Not.Null.And.Empty);
        Assert.That(config.DatabaseRemotePort, Is.EqualTo(0));
        Assert.That(config.DatabaseLocalPort, Is.EqualTo(0));
    }

    [Test]
    public void SsmConnectionConfiguration_DataAnnotations_ReportsRequiredStringErrors()
    {
        var config = new SsmConnectionConfiguration();
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(config, new ValidationContext(config), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results.Select(r => r.ErrorMessage), Is.EquivalentTo(new[]
        {
            "Connection Name is required.",
            "Database URL is required.",
            "AWS Region is required."
        }));
    }
}
