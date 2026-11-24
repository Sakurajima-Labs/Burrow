namespace Burrow.Startup.Interfaces;

public interface IDialogService
{
    void ShowAboutInfo();
    void ShowMessageDebug(string title, string message);
}
