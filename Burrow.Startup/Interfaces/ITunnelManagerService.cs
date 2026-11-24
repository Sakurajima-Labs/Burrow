using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Interfaces;

public interface ITunnelManagerService
{
    event Action<string>? TunnelExited;
    Task<IReadOnlyDictionary<string, TunnelSpawnResult>> SpawnTunnelConnections(string selectedAwsProfile,
        List<SsmConnectionConfiguration> ssmConnectionConfigurations);

    Task<TunnelSpawnResult> SpawnTunnelConnection(string selectedAwsProfile, SsmConnectionConfiguration ssmConnection);

    Task CloseAllTunnels();
    Task CloseTunnelConnection(string connectionName);
}