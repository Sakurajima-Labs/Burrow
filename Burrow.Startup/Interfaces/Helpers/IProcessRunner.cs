namespace Burrow.Startup.Interfaces.Helpers;

public interface IProcessHandle : IDisposable
{
    bool HasExited { get; }
    int ExitCode { get; }
    event EventHandler? Exited;
    void Kill();
}

public interface IProcessRunner
{
    Task<(int ExitCode, string Output)> RunAsync(string fileName, IEnumerable<string> arguments, CancellationToken cancellationToken = default);
    IProcessHandle StartLongRunning(string fileName, IEnumerable<string> arguments, Action<string>? onOutput = null);
    bool OpenInShell(string path);
}
