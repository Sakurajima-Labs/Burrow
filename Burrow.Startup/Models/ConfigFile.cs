using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Burrow.Startup.Models;

public class ConfigFile
{
    public bool AutoReconnect { get; set; } = true;
    public List<SsmConnectionConfiguration> SsmConnectionConfigurations { get; set; } = new List<SsmConnectionConfiguration>();
}

public class SsmConnectionConfiguration()
{
    [Required(ErrorMessage = "Connection Name is required.")]
    [Description("Connection Name")]
    public string Name
    {
        get => field;
        set => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    [Description("Bastion Instance ID")]
    public string BastianInstanceId
    {
        get => field;
        set => field = value?.Trim() ?? string.Empty;
    } = string.Empty;
    
    [Description("Asg Tags KV")]
    public Dictionary<string, string> AsgTags { get; set; } = new();

    [Required(ErrorMessage = "Database URL is required.")]
    [Description("Database URL")]
    public string DatabaseUrl
    {
        get => field;
        set => field = value?.Trim() ?? string.Empty;
    } = string.Empty;
    
    [Required(ErrorMessage = "Database Remote Port is required.")]
    [Description("Database Remote Port")]
    public int DatabaseRemotePort { get; set; }
    
    [Required(ErrorMessage = "Database Local Port is required.")]
    [Description("Database Local Port")]
    public int DatabaseLocalPort { get; set; }

    [Required(ErrorMessage = "AWS Region is required.")]
    [Description("AWS Region")]
    public string Region
    {
        get => field;
        set => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    public bool UseAsgTagsForPairing { get; set; } = false;
}