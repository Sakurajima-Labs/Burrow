using System.Diagnostics;

namespace Burrow.Startup.Helpers;

// Helps to faciliate process management/respecting cancellation tokens
public static class ProcessHelper
{
    public static async Task<(int ExitCode, string Output)> RunAsync(string fileName, string arguements, CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguements,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process
        {
            StartInfo = psi
        };
        process.Start();

        try
        {
            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);


            await Task.WhenAll(process.WaitForExitAsync(cancellationToken), stdoutTask, stderrTask);

            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            return (process.ExitCode, $"{stdout}\n{stderr}".Trim());
        }
        catch (OperationCanceledException)
        {
            // Forcibly kill the AWS CLI process and its subprocess tree if cancelled
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            throw;
        }
    }

    public static Process StartLongRunning(string fileName, IEnumerable<string> arguments, Action<string>? onOutput = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }
        
        var process = new Process
        {
            StartInfo = psi,
            EnableRaisingEvents = true
        };
        
        process.Start();
        
        // Spawn background tasks to read StandardOutput and Error output
        // Read line by line to keep memory usage minimal
        _ = Task.Run(async () =>
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
            {
                onOutput?.Invoke(line);
            }
        });
        
        _ = Task.Run(async () =>
        {
            string? line;
            while ((line = await process.StandardError.ReadLineAsync()) is not null)
            {
                onOutput?.Invoke(line);
            }
        });

        return process;
    }
    
    public static void KillTunnel(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
        process.Dispose();
    }

    public static bool OpenInShell(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            return false;
        }
    }
}