using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Results;

namespace Burrow.Startup.Services;

public class TunnelManagerService : ITunnelManagerService
{
    private readonly ConcurrentDictionary<string, Process> _tunnels = new();
    public event Action<string>? TunnelExited;
    
    public bool IsTunnelActive(string tunnelName) => 
    _tunnels.TryGetValue(tunnelName, out var process) && !process.HasExited;


    public async Task<IReadOnlyDictionary<string, TunnelSpawnResult>> SpawnTunnelConnections(string selectedAwsProfile, List<SsmConnectionConfiguration> ssmConnectionConfigurations)
    {
        var spawns = ssmConnectionConfigurations.ToDictionary(c => c.Name, c => SpawnTunnelConnection(selectedAwsProfile,c));
        var results = await Task.WhenAll(spawns.Values);
        return spawns.Keys
            .Zip(results, (name, result) => (name, result))
            .ToDictionary(x => x.name, x => x.result);
    }
    

    public async Task<TunnelSpawnResult> SpawnTunnelConnection(string selectedAwsProfile, SsmConnectionConfiguration ssmConnection)
    {
        await CloseTunnelConnection(ssmConnection.Name); // Close and restart upon every attempt for a fresh/reset connection

        var startupOutput = new StringBuilder();

        try
        {
            var process = ProcessHelper.StartLongRunning("aws", BuildConnectionCommand(selectedAwsProfile,ssmConnection), line =>
            {

                lock (startupOutput)
                {
                    if (startupOutput.Length < 4096)
                    {
                        startupOutput.AppendLine(line); // bounded, for error reporting only
                    }
                }
            });

            // Probe: failure modes (port in use, bad creds, unreachable target)
            // all exit fast, so a process still alive after the window is up.
            var startedAt = Environment.TickCount64;
            while (!process.HasExited && Environment.TickCount64 - startedAt < TimeSpan.FromSeconds(5).TotalMilliseconds)
            {
                await Task.Delay(250);
            }
            // Process immediate crashes
            if (process.HasExited)
            {
                string capturedOutput = string.Empty;

                lock (startupOutput)
                {
                    capturedOutput = startupOutput.ToString().Trim();
                }

                var error = startupOutput.Length == 0
                    ? $"Tunnel exited with code {process.ExitCode} before becoming ready."
                    : capturedOutput;

                process.Dispose();
                return TunnelSpawnResult.AsFailure(error);
            }

            
            var registered = process;
            _tunnels.TryAdd(ssmConnection.Name, registered);
            registered.Exited += (_, _) =>
            {
                if (_tunnels.TryGetValue(ssmConnection.Name, out var current)
                    && current == registered
                    && _tunnels.TryRemove(new KeyValuePair<string, Process>(ssmConnection.Name, registered)))
                {
                    registered.Dispose();
                    TunnelExited?.Invoke(ssmConnection.Name);
                }
            };
            return TunnelSpawnResult.AsSuccess();
        }
        catch (Exception ex)
        {
            return TunnelSpawnResult.AsFailure(ex.Message);
        }
    }

    public Task CloseTunnelConnection(string connectionName)
    {
        if (_tunnels.TryRemove(connectionName, out var process))
        {
            ProcessHelper.KillTunnel(process);
        }
        return Task.CompletedTask;
    }

    public Task CloseAllTunnels()
    {
        foreach (var (name, process) in _tunnels)
        {
            if (_tunnels.TryRemove(name, out var p))
            {
                ProcessHelper.KillTunnel(p);
            }
        }
        return Task.CompletedTask;
    }
    


    private string[] BuildConnectionCommand(string selectedAwsProfile,SsmConnectionConfiguration ssmConnection)
    {
        return
        [
            "ssm",
            "start-session",
            "--target", ssmConnection.BastianInstanceId,
            "--document-name", "AWS-StartPortForwardingSessionToRemoteHost",
            "--parameters", BuildCommandParameters(ssmConnection),
            "--region", ssmConnection.Region,
            "--profile", selectedAwsProfile
        ];
    }

    private string BuildCommandParameters(SsmConnectionConfiguration ssmConnection)
    {
        return $$"""{"host":["{{ssmConnection.DatabaseUrl}}"],"portNumber":["{{ssmConnection.DatabaseRemotePort}}"],"localPortNumber":["{{ssmConnection.DatabaseLocalPort}}"]}""";
    }
}