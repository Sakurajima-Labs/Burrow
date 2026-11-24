using Burrow.Startup.Models;

namespace Burrow.Startup.Interfaces.Menus;

public interface IApplicationStateManager
{
    SsmConnectionConfiguration? GetPendingEditConfiguration();
    void SetPendingEditConfiguration(SsmConnectionConfiguration? configuration);
    string? GetSelectedAwsProfileName();
    void SetSelectedAwsProfileName(string profileName);

    public void ClearPendingEditConfiguration();
    void ClearSelectedAwsProfileName();

    event Action? TunnelStatesChanged;
    IReadOnlyDictionary<string, TunnelStatusEntry> TunnelStates { get; }
    void UpdateTunnelState(string name, TunnelStateStatus status, string? detail = null, int? localPort = null);
    void ClearTunnelStates();
    void ClearTunnel(string connectionName);
}