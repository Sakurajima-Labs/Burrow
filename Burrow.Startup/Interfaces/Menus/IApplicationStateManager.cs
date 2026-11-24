using Burrow.Startup.Models;

namespace Burrow.Startup.Interfaces.Menus;

public interface IApplicationStateManager
{
    SsmConnectionConfiguration? GetPendingEditConfiguration();
    void SetPendingEditConfiguration(SsmConnectionConfiguration configuration);
    string? GetSelectedAwsProfileName();
    void SetSelectedAwsProfileName(string profileName);

    public void ClearPendingEditConfiguration();
    void ClearSelectedAwsProfileName();
}