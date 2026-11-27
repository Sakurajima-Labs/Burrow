using System.ComponentModel;

namespace Burrow.Startup.Models;

public class MenuOptions
{

}

public enum MainMenu
{
    [Description("Main Menu")]
    MainMenu = 0
}

public enum MainMenuOptions
{
    [Description("Open SSM Tunnel")]
    OpenSsmTunnels = 0,
    [Description("Modify SSM Configurations")]
    ModifySsmTunnelConfigurations = 1,
    [Description("Close All Tunnels")]
    CloseAllTunnels = 2,
    [Description("Program Options")]
    ProgramOptions = 3,
    [Description("Exit Program")]
    Exit = 4,
}

public enum OpenSsmTunnelsSubMenu
{
    [Description("Select AWS Profile")]
    SelectAwsProfile = 0,
    [Description("Select Tunnels to Open")]
    SelectTunnelsToOpen = 1
}


public enum ModifySsmTunnelConfigurationsSubMenu
{
    [Description("Add new SSM Configuration")]
    AddNewSsmConfiguration = 0,
    [Description("Modify SSM Configuration")]
    ModifySsmTunnelConfiguration = 1,
    [Description("Delete SSM Configuration")]
    DeleteSsmTunnelConfiguration = 2,
}

public enum AddNewSsmConfigurationOptionSubOptionsMenu
{
    [Description("Match EC2 by Instance Id")]
    LinkByInstanceId = 0,
    [Description("Match EC2 by Asg Tags")]
    LinkByAsgTags = 1,
}

public enum SsmConfigurationScreenOptions
{
    [Description("Render SSM Configuration Screen")]
    RenderSsmConfigurationScreenMenu = 0,
    [Description("Edit SSM Configuration")]
    EditSsmConfiguration = 1
}

public enum ProgramOptionsSubMenu
{
    [Description("Toggle Auto Reconnect")]
    ToggleAutoReconnect = 0,
}

