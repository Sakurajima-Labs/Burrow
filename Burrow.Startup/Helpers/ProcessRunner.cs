using System.Diagnostics;
using Burrow.Startup.Interfaces.Helpers;

namespace Burrow.Startup.Helpers;

public sealed class ProcessHandle : IProcessHandle
{
    private readonly Process _process;

    public ProcessHandle(Process process)
    {
        _process = process;
    }

    public bool HasExited => _process.HasExited;

    public int ExitCode => _process.ExitCode;

    public event EventHandler? Exited
    {
        add => _process.Exited += value;
        remove => _process.Exited -= value;
    }

    public void Kill()
    {
        ProcessHelper.KillTunnel(_process);
    }

    public void Dispose()
    {
        _process.Dispose();
    }
}

public sealed class ProcessRunner : IProcessRunner
{
    public Task<(int ExitCode, string Output)> RunAsync(string fileName, IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        return ProcessHelper.RunAsync(fileName, arguments, cancellationToken);
    }

    public IProcessHandle StartLongRunning(string fileName, IEnumerable<string> arguments, Action<string>? onOutput = null)
    {
        var process = ProcessHelper.StartLongRunning(fileName, arguments, onOutput);
        return new ProcessHandle(process);
    }

    public bool OpenInShell(string path)
    {
        return ProcessHelper.OpenInShell(path);
    }
}
