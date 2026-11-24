using Burrow.Startup.Models;

namespace Burrow.Startup.Interfaces;

public interface IMenuService
{
    void HandleAwsProfileSelection(string profileName);
    string GetConfigFileLocation();
     Task OnAddNewConfigurationSubmitted(SsmConnectionConfiguration config);
     Task OnDeleteConfigurationSubmitted(string configTunnelName);
     Task OnConfirmSsmConfigurationChanges(SsmConnectionConfiguration config);
     Task OnEditConfigurationSubmitted(SsmConnectionConfiguration config);
     Task HandleKillAllTunnels();
     Task HandleKillTunnel(string tunnelName);
     Task CheckDependencyInstallation();
     bool TryCancelActiveOperation();
     Task HandleToggleAutoReconnect();
}