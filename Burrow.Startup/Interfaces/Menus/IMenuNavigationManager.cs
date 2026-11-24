namespace Burrow.Startup.Interfaces.Menus;

public interface IMenuNavigationManager
{
    event Action? NavigationChanged;
    Enum CurrentMenuState { get; }
    bool CanGoBack { get; }
    
    void Push<TMenu>(TMenu newMenu) where TMenu : struct, Enum;
    void NavigateTo<TMenu>(TMenu newMenu) where TMenu : struct, Enum;
    void ResetToRoot();
    bool Pop();
}