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

    public void SetPendingEditConfiguration(SsmConnectionConfiguration configuration)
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
    
    public IReadOnlyDictionary<string, TunnelSpawnResult> TunnelStates {get; set; }
    
    
    
}