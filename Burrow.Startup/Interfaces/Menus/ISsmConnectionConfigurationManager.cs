using Burrow.Startup.Models;

namespace Burrow.Startup.Interfaces.Menus;

public interface ISsmConnectionConfigurationManager
{
    ConfigFile Config { get; }
    string GetConfigFileLocation();
    IList<string> GetTunnelConfigNames();
    Task<ConfigFile> LoadConfigurationAsync(CancellationToken cancellationToken = default);
    Task AddOrUpdateTunnelConfigurationAsync(SsmConnectionConfiguration item, string? originalName, CancellationToken cancellationToken = default);
    Task RemoveTunnelConfigurationAsync(string name, CancellationToken cancellationToken = default);
    Task SaveFullConfigAsync(CancellationToken cancellationToken = default);
    List<SsmConnectionConfiguration> GetTunnelConfigurationsById(List<string> names);
}