using System.Collections.ObjectModel;
using System.Diagnostics;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Views;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App; // Application, IApplication, MessageBox
using Terminal.Gui.Configuration; // ConfigurationManager
using Terminal.Gui.Input; // Key, Command
using Terminal.Gui.ViewBase; // View, Pos, Dim
using Terminal.Gui.Views; // Runnable, Label, Button, MenuBar, StatusBar, Shortcut

namespace Burrow.Startup;

internal static class Program
{
    public static IServiceProvider Services { get; private set; } = null!;

    public static async Task Main(string[] args)
    {
        ConfigurationManager.Enable(ConfigLocations.All);

        var configManager = new SsmConnectionConfigurationManager();

        try
        {
            await configManager.LoadConfigurationAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading configuration: {ex.Message}");
        }

        using var app = Application.Create();
        app.Init();

        var services = new ServiceCollection();
        Startup.ConfigureServices(services, app, configManager);

        using var serviceProvider = services.BuildServiceProvider();
        Services = serviceProvider;
        var mainWindow = serviceProvider.GetRequiredService<MainWindow>();

        app.Run(mainWindow);
    }
}

public sealed class MainWindow : Runnable
{
    private readonly IMenuNavigationManager _navigationManager;
    private readonly View _contentContainer;
    private readonly View _statusContainer;
    private readonly IViewFactory _viewFactory;
    private readonly IMenuHandler _menuHandler;
    private readonly IMenuService _menuService;
    private readonly IApplication _app;
    private readonly IMenuBarHelper _menuBarHelper;
    private readonly MenuBar _menuBar;

    public MainWindow(
        IMenuNavigationManager navigationManager,
        IMenuHandler menuHandler,
        IMenuService menuService,
        IViewFactory viewFactory,
        IDialogService dialogService,
        IApplicationStateManager applicationStateManager,
        IApplication app,
        IMenuBarHelper menuBarHelper)
    {
        _navigationManager = navigationManager;
        _menuService = menuService;
        _menuHandler = menuHandler;
        _viewFactory = viewFactory;
        
        _app = app;
        _menuBarHelper = menuBarHelper;

        Title = "Burrow 🦫";
        
        dialogService.SetRootView(this);
        _navigationManager.NavigationChanged += () => _app.Invoke(RefreshMenu);

        // --- Menu bar -------------------------------------------------------
        MenuBar menu = new MenuBar
        {
             Menus = _menuBarHelper.BuildMenuBar()
        };
        _menuBar = menu;
        
        applicationStateManager.TunnelStatesChanged += () => _app.Invoke(RefreshTunnelMenu);

        // --- Status bar (key hints) ----------------------------------------
        StatusBar status = new();
        status.Add(new Shortcut(Key.F1, "About", _menuHandler.ShowAbout));
        status.Add(new Shortcut(Key.F3, "Quit", () => App?.RequestStop()));
        status.Add(new Shortcut(Key.F4, "Open Config File", _menuHandler.OpenConfigFileLocation));

        // --- Content: 70% menu (left) | 30% tunnel status (right) ----------
        _contentContainer = new View()
        {
            X = 0,
            Y = Pos.Bottom(menu),
            Width = Dim.Percent(70),
            Height = Dim.Fill(status),
            CanFocus = true
        };

        _statusContainer = new View()
        {
            X = Pos.Right(_contentContainer),
            Y = Pos.Bottom(menu),
            Width = Dim.Fill(),
            Height = Dim.Fill(status),
            CanFocus = false
        };

        _statusContainer.Add(new TunnelStatusView(applicationStateManager)
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        });

        Add(_contentContainer, menu, _statusContainer, status);

        // --- Global Esc Key Handler (Pop Navigation Stack) -----------------
        KeyDown += (sender, e) =>
        {
            if (_menuHandler.TryCancelActiveOperation())
            {
                e.Handled = true;
                return;
            }
            
            if (e.KeyCode == Key.Esc)
            {
                if (_navigationManager.Pop())
                {
                    e.Handled = true;
                }
            }
        };

        // Render initial view on boot
        Initialized += (sender, e) => RefreshMenu();
    }

    // --- Dynamic Render Loop ------------------------------------------------
    private void RefreshMenu()
    {
        _contentContainer.RemoveAll();
        View currentView = _viewFactory.CreateCurrentMenuView();
        _contentContainer.Add(currentView);
        _contentContainer.SetNeedsLayout();
        _contentContainer.SetNeedsDraw();
        currentView.SetFocus();
    }

    private void RefreshTunnelMenu()
    {
        _menuBar.Menus = _menuBarHelper.BuildMenuBar();
        _menuBar.SetNeedsLayout();
        _menuBar.SetNeedsDraw();
    }
}
