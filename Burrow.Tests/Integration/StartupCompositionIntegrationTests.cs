using Burrow.Startup;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App;

namespace Burrow.Tests.Integration;

[TestFixture]
public class StartupCompositionIntegrationTests
{
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Burrow_DiTests_{Guid.NewGuid():N}");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public void ConfigureServices_ResolvesFullServiceGraphAndMainWindowWithExpectedLifetimes()
    {
        var app = Substitute.For<IApplication>();
        var configManager = new SsmConnectionConfigurationManager(_tempDir);

        var services = new ServiceCollection();
        Startup.Startup.ConfigureServices(services, app, configManager);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.That(provider.GetRequiredService<IApplication>(), Is.SameAs(app));
        Assert.That(provider.GetRequiredService<ISsmConnectionConfigurationManager>(), Is.SameAs(configManager));
        Assert.That(provider.GetRequiredService<IProcessRunner>(), Is.Not.Null);
        AssertSingleton<IMenuHandler>(provider);
        AssertSingleton<IViewFactory>(provider);
        AssertSingleton<IDialogService>(provider);
        AssertSingleton<IAwsService>(provider);
        AssertSingleton<IMenuService>(provider);
        AssertSingleton<IApplicationStateManager>(provider);
        AssertSingleton<IMenuBarHelper>(provider);
        AssertSingleton<ITunnelManagerService>(provider);

        var nav = provider.GetRequiredService<IMenuNavigationManager>();
        Assert.That(nav.CurrentMenuState, Is.EqualTo(MainMenuOptions.OpenSsmTunnels));
        Assert.That(nav.CanGoBack, Is.False);

        using var firstWindow = provider.GetRequiredService<MainWindow>();
        using var secondWindow = provider.GetRequiredService<MainWindow>();
        Assert.That(firstWindow, Is.Not.SameAs(secondWindow));
    }

    private static void AssertSingleton<T>(IServiceProvider provider) where T : notnull
    {
        var first = provider.GetRequiredService<T>();
        var second = provider.GetRequiredService<T>();
        Assert.That(first, Is.SameAs(second));
    }
}
