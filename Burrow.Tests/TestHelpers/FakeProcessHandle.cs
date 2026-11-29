using Burrow.Startup.Interfaces.Helpers;

namespace Burrow.Tests.TestHelpers;

internal sealed class FakeProcessHandle : IProcessHandle
{
    public bool HasExited { get; private set; }
    public int ExitCode { get; set; }
    public int KillCount { get; private set; }
    public int DisposeCount { get; private set; }

    public event EventHandler? Exited;

    public FakeProcessHandle(bool hasExited = false, int exitCode = 0)
    {
        HasExited = hasExited;
        ExitCode = exitCode;
    }

    public void SimulateExit(int exitCode = 1)
    {
        ExitCode = exitCode;
        HasExited = true;
        Exited?.Invoke(this, EventArgs.Empty);
    }

    public void Kill()
    {
        KillCount++;
        HasExited = true;
        Dispose();
    }

    public void Dispose()
    {
        DisposeCount++;
    }
}
