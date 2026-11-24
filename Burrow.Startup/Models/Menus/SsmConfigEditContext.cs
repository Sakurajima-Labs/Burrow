namespace Burrow.Startup.Models.Menus;

public class SsmConfigEditContext
{
    public SsmConnectionConfiguration? PendingEditConfiguration { get; set; }
    
    public void Clear() => PendingEditConfiguration = null;
}