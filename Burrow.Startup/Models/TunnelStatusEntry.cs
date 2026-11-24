namespace Burrow.Startup.Models;

public sealed record TunnelStatusEntry(string Name, int LocalPort, TunnelStateStatus Status, string? Detail = null);
