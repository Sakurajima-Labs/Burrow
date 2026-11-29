using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Tests.TestHelpers;

namespace Burrow.Tests.Integration;

[TestFixture]
public class SsmConnectionConfigurationManagerIntegrationTests
{
    private string _tempDir = null!;
    private SsmConnectionConfigurationManager _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Burrow_ConfigTests_{Guid.NewGuid():N}");
        _sut = new SsmConnectionConfigurationManager(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public async Task LoadConfigurationAsync_WhenFileDoesNotExist_CreatesDirectoryAndDefaultConfigFile()
    {
        var config = await _sut.LoadConfigurationAsync();

        Assert.That(File.Exists(_sut.GetConfigFileLocation()), Is.True);
        Assert.That(File.Exists(_sut.GetConfigFileLocation() + ".tmp"), Is.False);
        Assert.That(config.AutoReconnect, Is.True);
        Assert.That(config.SsmConnectionConfigurations, Is.Empty);
    }

    [Test]
    public async Task LoadConfigurationAsync_WhenJsonIsCorrupt_FallsBackToDefaultConfigWithoutThrowing()
    {
        Directory.CreateDirectory(_tempDir);
        await File.WriteAllTextAsync(_sut.GetConfigFileLocation(), "{ invalid json !!!");

        var config = await _sut.LoadConfigurationAsync();

        Assert.That(config.AutoReconnect, Is.True);
        Assert.That(config.SsmConnectionConfigurations, Is.Empty);
    }

    [Test]
    public async Task LoadConfigurationAsync_IsCaseInsensitiveOnPropertyNames()
    {
        Directory.CreateDirectory(_tempDir);
        await File.WriteAllTextAsync(_sut.GetConfigFileLocation(), """
            {
              "autoReconnect": false,
              "ssmConnectionConfigurations": [
                {
                  "name": "uat-db",
                  "bastianInstanceId": "i-abc123",
                  "databaseUrl": "db.local",
                  "databaseRemotePort": 5432,
                  "databaseLocalPort": 15432,
                  "region": "ap-southeast-2",
                  "useAsgTagsForPairing": false
                }
              ]
            }
            """);

        var config = await _sut.LoadConfigurationAsync();

        Assert.That(config.AutoReconnect, Is.False);
        Assert.That(config.SsmConnectionConfigurations, Has.Count.EqualTo(1));
        Assert.That(config.SsmConnectionConfigurations[0].Name, Is.EqualTo("uat-db"));
        Assert.That(config.SsmConnectionConfigurations[0].DatabaseLocalPort, Is.EqualTo(15432));
    }

    [Test]
    public async Task AddOrUpdateTunnelConfigurationAsync_PersistsAndReloadsBothInstanceIdAndAsgTagConfigs()
    {
        var instanceConfig = TestDataFactory.CreateInstanceIdConfig("uat-db");
        var asgConfig = TestDataFactory.CreateAsgTagConfig("prod-db");

        await _sut.AddOrUpdateTunnelConfigurationAsync(instanceConfig, null);
        await _sut.AddOrUpdateTunnelConfigurationAsync(asgConfig, null);

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();

        Assert.That(reloaded.GetTunnelConfigNames(), Is.EquivalentTo(new[] { "uat-db", "prod-db" }));
        var prod = reloaded.GetTunnelConfigurationsById(["prod-db"]).Single();
        Assert.That(prod.UseAsgTagsForPairing, Is.True);
        Assert.That(prod.AsgTags["Environment"], Is.EqualTo("prod"));
    }

    [Test]
    public async Task AddOrUpdateTunnelConfigurationAsync_WhenUpdatingOrRenaming_ReplacesCaseInsensitively()
    {
        await _sut.AddOrUpdateTunnelConfigurationAsync(TestDataFactory.CreateInstanceIdConfig("uat-db", localPort: 5432), null);

        var renamed = TestDataFactory.CreateInstanceIdConfig("staging-db", localPort: 6432);
        await _sut.AddOrUpdateTunnelConfigurationAsync(renamed, originalName: "UAT-DB");

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();

        Assert.That(reloaded.GetTunnelConfigNames(), Is.EqualTo(new[] { "staging-db" }));
        Assert.That(reloaded.Config.SsmConnectionConfigurations[0].DatabaseLocalPort, Is.EqualTo(6432));
    }

    [Test]
    public async Task RemoveTunnelConfigurationAsync_RemovesCaseInsensitivelyAndPersists()
    {
        await _sut.AddOrUpdateTunnelConfigurationAsync(TestDataFactory.CreateInstanceIdConfig("uat-db"), null);
        await _sut.AddOrUpdateTunnelConfigurationAsync(TestDataFactory.CreateInstanceIdConfig("prod-db"), null);

        await _sut.RemoveTunnelConfigurationAsync("UAT-DB");

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();
        Assert.That(reloaded.GetTunnelConfigNames(), Is.EqualTo(new[] { "prod-db" }));
    }

    [Test]
    public async Task SaveFullConfigAsync_PersistsAutoReconnectToggle()
    {
        await _sut.LoadConfigurationAsync();
        _sut.Config.AutoReconnect = false;

        await _sut.SaveFullConfigAsync();

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();
        Assert.That(reloaded.Config.AutoReconnect, Is.False);
    }

    [Test]
    public async Task ConcurrentAddOrUpdateCalls_SerializeSafelyWithoutLosingEntries()
    {
        var tasks = Enumerable.Range(1, 10)
            .Select(i => _sut.AddOrUpdateTunnelConfigurationAsync(
                TestDataFactory.CreateInstanceIdConfig($"tunnel-{i}", localPort: 15000 + i), null));

        await Task.WhenAll(tasks);

        var reloaded = new SsmConnectionConfigurationManager(_tempDir);
        await reloaded.LoadConfigurationAsync();
        Assert.That(reloaded.Config.SsmConnectionConfigurations, Has.Count.EqualTo(10));
        Assert.That(File.Exists(_sut.GetConfigFileLocation() + ".tmp"), Is.False);
    }
}
