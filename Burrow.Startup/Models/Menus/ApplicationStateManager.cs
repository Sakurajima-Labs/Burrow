using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Models.Menus;

public class ApplicationStateManager : IApplicationStateManager
{
    //TODO add proper abstractions to this
    private SsmConnectionConfiguration? PendingEditConfiguration { get; set; }

    public SsmConnectionConfiguration? GetPendingEditConfiguration()
    {
        return PendingEditConfiguration;
    }

    public void SetPendingEditConfiguration(SsmConnectionConfiguration configuration)
    {
        PendingEditConfiguration = configuration;
    }
    
    
    private string? SelectedAwsProfileName { get; set; }

    public string? GetSelectedAwsProfileName()
    {
        return SelectedAwsProfileName;
    }
    
    public void SetSelectedAwsProfileName(string profileName)
    {
        SelectedAwsProfileName = profileName;
    }
    
    public void ClearPendingEditConfiguration() => PendingEditConfiguration = null;
    public void ClearSelectedAwsProfileName() => SelectedAwsProfileName = null;
    
    private readonly Dictionary<string, TunnelStatusEntry> _tunnelStates = new();

    public event Action? TunnelStatesChanged;

    public IReadOnlyDictionary<string, TunnelStatusEntry> TunnelStates => _tunnelStates;

    public void UpdateTunnelState(string name, TunnelStateStatus status, string? detail = null, int? localPort = null)
    {
        var current = _tunnelStates.GetValueOrDefault(name);
        _tunnelStates[name] = new TunnelStatusEntry(name, localPort ?? current?.LocalPort ?? 0, status, detail);
        TunnelStatesChanged?.Invoke();
    }

    public void ClearTunnelStates()
    {
        _tunnelStates.Clear();
        TunnelStatesChanged?.Invoke();
    }

    public void ClearTunnel(string connectionName)
    {
        _tunnelStates.Remove(connectionName);
        TunnelStatesChanged?.Invoke();
    }
}