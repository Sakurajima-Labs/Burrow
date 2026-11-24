using Burrow.Startup.Interfaces.Menus;

namespace Burrow.Startup.Models.Menus;

public class MenuNavigationManager : IMenuNavigationManager
{
    private readonly Stack<Enum> _history = new();
    public event Action? NavigationChanged;

    public Enum CurrentMenuState => _history.Peek();
    public bool CanGoBack => _history.Count > 1;

    public MenuNavigationManager(Enum initialMenu)
    {
        _history.Push(initialMenu);
    }

    public void Push<TMenu>(TMenu newMenu) where TMenu : struct, Enum
    {
        _history.Push(newMenu);
        NavigationChanged?.Invoke();
    }

    public void NavigateTo<TMenu>(TMenu newMenu) where TMenu : struct, Enum
    {
        _history.Push(newMenu);
        NavigationChanged?.Invoke();
    }

    public void ResetToRoot()
    {
        if (_history.Count <= 1)
        {
            return;
        }

        while (_history.Count > 1)
        {
            _history.Pop();
        }
        NavigationChanged?.Invoke();
    }

    public bool Pop()
    {
        if (CanGoBack)
        {
            _history.Pop();
            NavigationChanged?.Invoke();
            return true;
        }
        return false; // Already at root menu
    }
}