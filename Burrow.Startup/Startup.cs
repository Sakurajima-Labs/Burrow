using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Services;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App;

namespace Burrow.Startup;

public static class Startup
{
    public static void ConfigureServices(IServiceCollection services, IApplication app, ISsmConnectionConfigurationManager configManager)
    {
        services.AddSingleton(app); // Register Terminal.Gui's IApplication
        services.AddSingleton<ISsmConnectionConfigurationManager>(configManager);
        services.AddSingleton<IMenuNavigationManager>(new MenuNavigationManager(MainMenuOptions.OpenSsmTunnels));


        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IMenuHandler, MenuHandler>();
        services.AddSingleton<IViewFactory, ViewFactory>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IAwsService, AwsService>();
        services.AddSingleton<IMenuService, MenuService>();
        services.AddSingleton<IApplicationStateManager, ApplicationStateManager>();
        services.AddSingleton<IMenuBarHelper, MenuBarHelper>();
        services.AddSingleton<ITunnelManagerService, TunnelManagerService>();
        services.AddTransient<MainWindow>();
    }
}
