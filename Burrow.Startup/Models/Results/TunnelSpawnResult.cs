namespace Burrow.Startup.Models.Results;

public class TunnelSpawnResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    
    public TunnelSpawnResult(bool isSuccess, string? errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static TunnelSpawnResult AsSuccess()
    {
        return new TunnelSpawnResult(true, null);
    }
    
    public static TunnelSpawnResult AsFailure(string errorMessage)
    {
        return new TunnelSpawnResult(false, errorMessage);
    }
}