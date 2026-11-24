using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Interfaces;

public interface ITunnelManagerService
{
    Task<IReadOnlyDictionary<string, TunnelSpawnResult>> SpawnTunnelConnections(string selectedAwsProfile,
        List<SsmConnectionConfiguration> ssmConnectionConfigurations);

    Task CloseAllTunnels();
    Task CloseTunnelConnection(string connectionName);
}