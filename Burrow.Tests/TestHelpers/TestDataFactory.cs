using Burrow.Startup.Models;

namespace Burrow.Tests.TestHelpers;

internal static class TestDataFactory
{
    public static SsmConnectionConfiguration CreateInstanceIdConfig(
        string name = "uat-db",
        string bastionInstanceId = "i-0123456789abcdef0",
        string databaseUrl = "uat.cluster.ap-southeast-2.rds.amazonaws.com",
        int remotePort = 5432,
        int localPort = 5432,
        string region = "ap-southeast-2") => new()
    {
        Name = name,
        BastianInstanceId = bastionInstanceId,
        DatabaseUrl = databaseUrl,
        DatabaseRemotePort = remotePort,
        DatabaseLocalPort = localPort,
        Region = region,
        UseAsgTagsForPairing = false
    };

    public static SsmConnectionConfiguration CreateAsgTagConfig(
        string name = "prod-db",
        Dictionary<string, string>? asgTags = null,
        string databaseUrl = "prod.cluster.ap-southeast-2.rds.amazonaws.com",
        int remotePort = 5432,
        int localPort = 15432,
        string region = "ap-southeast-2") => new()
    {
        Name = name,
        AsgTags = asgTags ?? new Dictionary<string, string>
        {
            ["Environment"] = "prod",
            ["Role"] = "bastion"
        },
        DatabaseUrl = databaseUrl,
        DatabaseRemotePort = remotePort,
        DatabaseLocalPort = localPort,
        Region = region,
        UseAsgTagsForPairing = true
    };
}
