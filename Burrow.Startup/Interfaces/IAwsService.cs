namespace Burrow.Startup.Interfaces;

public interface IAwsService
{
    IReadOnlyList<string> GetAwsProfileNames();
    Task EnsureCredentialsAsync(string profile, CancellationToken cancellationToken);
    Task HandleOpenSsmTunnels(List<string> profiles);
}