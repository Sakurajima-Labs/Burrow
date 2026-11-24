namespace Burrow.Startup.Models;

public class ApplicationLifecycleManager
{
    // Facade
    private readonly MenuNavigationManager _menuNavigationManager;

    public event Action? StateChanged;

    public Enum CurrentMenuState => _menuNavigationManager.CurrentMenuState;

    public ApplicationLifecycleManager(Enum initialMenu)
    {
        _menuNavigationManager = new MenuNavigationManager(initialMenu);
    }

    public void NavigateTo(Enum newMenu)
    {
        _menuNavigationManager.Push(newMenu);
        StateChanged?.Invoke();
    }

    public bool GoBack()
    {
        bool popped = _menuNavigationManager.Pop();
        if (popped)
        {
            StateChanged?.Invoke();
        }
        return popped;
    }
}

public class MenuNavigationManager
{
    private readonly Stack<Enum> _history = new();
    public Enum CurrentMenuState => _history.Peek();
    private bool CanGoBack => _history.Count > 1;

    public MenuNavigationManager(Enum initialMenu)
    {
        _history.Push(initialMenu);
    }

    public void Push(Enum newMenu)
    {
        _history.Push(newMenu);
    }

    public bool Pop()
    {
        if (CanGoBack)
        {
            _history.Pop();
            return true;
        }
        return false; // Already at root menu
    }
}

public class SSmConnectionConfigurationManager
{
    
}