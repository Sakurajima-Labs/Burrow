using System.Diagnostics;
using Burrow.Startup.Interfaces;

namespace Burrow.Startup.Services;


// Service Layer for Interacting with Granted as well as AWS CLI and AWS SSM Manager Plugin
// Granted helps with AWS Profile Management/Session refresh
// https://github.com/fwdcloudsec/granted
public class AwsService : IAwsService
{
    // Ensures only 1 authentication attempt runs at a time across concurrent threads/tasks
    private readonly SemaphoreSlim _authLock = new(1, 1);
    
    public IReadOnlyList<string> GetAwsProfileNames()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var configPath = Path.Combine(home, ".aws", "config");

        var profiles = new List<string> { "default" };

        if (!File.Exists(configPath))
        {
            return profiles;
        }

        try
        {
            foreach (var rawLine in File.ReadLines(configPath))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[profile ", StringComparison.OrdinalIgnoreCase) && line.EndsWith(']'))
                {
                    var name = line[9..^1].Trim();
                    if (!string.IsNullOrWhiteSpace(name) && !profiles.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        profiles.Add(name);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // TODO
            throw new NotImplementedException($"Error when attempting to read AWS config: {ex.Message}");
        }

        return profiles;
    }

    // TODO implement proper cancellation via cancellationToken during the process execution
    public async Task EnsureCredentialsAsync(string profile, CancellationToken cancellationToken)
    {
        await _authLock.WaitAsync(cancellationToken);
        try
        {
            var (stsCode, stsOutput) = await RunProcessAsync("aws", $"sts get-caller-identity --profile \"{profile}\"", cancellationToken);
            if (stsCode == 0)
            {
                return; // Credentials valid
            }
            
            // Token expired -> Trigger SSO Login (opens browser)
            var (loginCode, loginOutput) = await RunProcessAsync("aws", $"sso login --profile \"{profile}\"", cancellationToken);
            if (loginCode != 0)
            {
                throw new InvalidOperationException($"AWS SSO login failed: {loginOutput}");
            }

            // Re-verify after login
            var (recheckCode, recheckOutput) = await RunProcessAsync("aws", $"sts get-caller-identity --profile \"{profile}\"", cancellationToken);
            if (recheckCode != 0)
            {
                throw new InvalidOperationException($"Credentials still invalid after SSO login: {recheckOutput}");
            }
        }
        finally
        {
            _authLock.Release();
        }
    }
    
    
    private static async Task<(int ExitCode, string Output)> RunProcessAsync(
        string fileName, 
        string arguments, 
        CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process();
        process.StartInfo = psi;
        process.Start();
        
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        await process.WaitForExitAsync(cancellationToken);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        
        var combinedOutput = $"{stdout}\n{stderr}".Trim();
        return (process.ExitCode, combinedOutput);
    }
}