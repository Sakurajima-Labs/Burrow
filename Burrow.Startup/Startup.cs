using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Burrow.Startup.Services;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App;

namespace Burrow.Startup;

public static class Startup
{
    public static void ConfigureServices(IServiceCollection services, IApplication app)
    {
        services.AddSingleton(app); // Register Terminal.Gui's IApplication
        services.AddSingleton(new ApplicationLifecycleManager(MainMenuOptions.OpenSsmTunnels));
        services.AddSingleton<IMenuService, MenuService>();
        services.AddSingleton<IMenuViewFactory, MenuViewFactory>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IAwsService, AwsService>();
        services.AddTransient<MainWindow>();
    }
}
