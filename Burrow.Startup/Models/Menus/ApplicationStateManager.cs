using System.Collections.Concurrent;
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

    public void SetPendingEditConfiguration(SsmConnectionConfiguration? configuration)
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
    
    private readonly ConcurrentDictionary<string, TunnelStatusEntry> _tunnelStates = new();

    public event Action? TunnelStatesChanged;

    public IReadOnlyDictionary<string, TunnelStatusEntry> TunnelStates => _tunnelStates;

    public void UpdateTunnelState(string name, TunnelStateStatus status, string? detail = null, int? localPort = null)
    {
        _tunnelStates.AddOrUpdate(name, _ => new TunnelStatusEntry(name, localPort ?? 0, status, detail),
            (_, current) => new TunnelStatusEntry(name, localPort ?? current.LocalPort, status, detail));
        TunnelStatesChanged?.Invoke();
    }

    public void ClearTunnelStates()
    {
        _tunnelStates.Clear();
        TunnelStatesChanged?.Invoke();
    }

    public void ClearTunnel(string connectionName)
    {
        _tunnelStates.TryRemove(connectionName, out _);
        TunnelStatesChanged?.Invoke();
    }
}