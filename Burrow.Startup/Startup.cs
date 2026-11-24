using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Burrow.Startup.Services;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App;

namespace Burrow.Startup;

public static class Startup
{
    public static void ConfigureServices(IServiceCollection services, IApplication app, SsmConnectionConfigurationManager configManager)
    {
        services.AddSingleton(app); // Register Terminal.Gui's IApplication
        services.AddSingleton(configManager);
        services.AddSingleton(new ApplicationStateManager(MainMenuOptions.OpenSsmTunnels, configManager));
        services.AddSingleton<IMenuHandler, MenuHandler>();
        services.AddSingleton<IViewFactory, ViewFactory>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IAwsService, AwsService>();
        services.AddSingleton<IMenuService, MenuService>();
        services.AddTransient<MainWindow>();
    }
}
