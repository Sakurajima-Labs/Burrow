using System.Collections.ObjectModel;
using System.Diagnostics;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App; // Application, IApplication, MessageBox
using Terminal.Gui.Configuration; // ConfigurationManager
using Terminal.Gui.Input; // Key, Command
using Terminal.Gui.ViewBase; // View, Pos, Dim
using Terminal.Gui.Views; // Runnable, Label, Button, MenuBar, StatusBar, Shortcut

namespace Burrow.Startup;

internal static class Program
{
    public static IServiceProvider Services { get; private set; } = null;

    public static async Task Main(string[] args)
    {
        // TODO Update to more modern implementation from default
        ConfigurationManager.Enable(ConfigLocations.All);

        var configManager = new SsmConnectionConfigurationManager();

        try
        {
            await configManager.LoadConfigurationAsync();
        }
        catch (Exception ex)
        {
            // TODO
            throw new NotImplementedException();
        }

        using var app = Application.Create();
        app.Init();

        var services = new ServiceCollection();
        services.AddSingleton(configManager);
        Startup.ConfigureServices(services, app, configManager);

        using var serviceProvider = services.BuildServiceProvider();
        var mainWindow = serviceProvider.GetRequiredService<MainWindow>();

        app.Run(mainWindow);
        // Instance lifecycle — NOT static Init/Run/Shutdown: Create() -> Run<T>() -> Dispose().
        // Application
        //     .Create()
        //     .Run(mainWindow);
        // // .Dispose();
    }
}

// `Runnable` is a full-screen, borderless root (use `Window` if you want a bordered box).
// A typical app puts a MenuBar at the top, a StatusBar at the bottom, and content between.
//
// `public` so the optional test project can construct it (scaffold it with `--WithTests`).
// Terminal.Gui views can be built and exercised headlessly — no terminal needed for logic tests.
public sealed class MainWindow : Runnable
{
    private readonly ApplicationStateManager _stateManager;
    private readonly View _contentContainer;
    private readonly IViewFactory _viewFactory;
    private readonly IMenuHandler _menuHandler;
    private readonly IMenuService _menuService;
    private readonly IApplication _app;

    public MainWindow(
        ApplicationStateManager stateManager,
        IMenuHandler menuHandler,
        IMenuService menuService,
        IViewFactory viewFactory,
        IDialogService dialogService,
        IApplication app)
    {
        _stateManager = stateManager;
        _menuService = menuService;
        _menuHandler = menuHandler;
        _viewFactory = viewFactory;
        
        _app = app;

        Title = "Burrow 🦫";
        
        dialogService.SetRootView(this);
        _stateManager.StateChanged += () => _app.Invoke(RefreshMenu);

        // --- Menu bar -------------------------------------------------------
        // Menus is a collection of MenuBarItem; each holds MenuItems with an Action.
        MenuBar menu = new()
        {
            Menus =
            [
                new MenuBarItem("_File", [new MenuItem("_Quit", "", () => App?.RequestStop())]),
                new MenuBarItem("_Help", [new MenuItem("_About", "", _menuHandler.ShowAbout)]),
                new MenuBarItem("_OpenConfigFile", [new MenuItem("_Open Config File", "", _menuHandler.OpenConfigFileLocation)])
            ]
        };

        // --- Status bar (key hints) ----------------------------------------
        StatusBar status = new();
        status.Add(new Shortcut(Key.F1, "About", _menuHandler.ShowAbout));
        status.Add(new Shortcut(Key.F3, "Quit", () => App?.RequestStop()));
        status.Add(new Shortcut(Key.F4, "Open Config File", _menuHandler.OpenConfigFileLocation));
        
        // status.Add(new Shortcut(Application.GetDefaultKey(Command.Quit), "Quit", () => App?.RequestStop()));

        // --- Content (laid out between the menu and status bars) -----------
        // Layout is DECLARATIVE — Pos/Dim, never hardcoded coordinates.
        _contentContainer = new View()
        {
            X = 0,
            Y = Pos.Bottom(menu),
            Width = Dim.Fill(),
            Height = Dim.Fill(status),
            CanFocus = true
        };

        Add(_contentContainer, menu, status);

        // --- Global Esc Key Handler (Pop Navigation Stack) -----------------
        KeyDown += (sender, e) =>
        {
            // Handle cancellation of actions via global CancellationToken
            if (_menuHandler.TryCancelActiveOperation())
            {
                e.Handled = true;
                return;
            }
            
            if (e.KeyCode == Key.Esc)
            {
                // Return back one layer of menu if possible
                if (_stateManager.GoBack())
                {
                    RefreshMenu();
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
}
