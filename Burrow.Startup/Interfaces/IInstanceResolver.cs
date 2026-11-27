namespace Burrow.Startup.Interfaces;

public interface IInstanceResolver
{

    Task<string> ResolveInstanceByAsgTags(Dictionary<string, string> asgTags, CancellationToken cancellationToken);
}