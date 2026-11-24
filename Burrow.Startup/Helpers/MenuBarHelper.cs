using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Helpers;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Terminal.Gui.App;
using Terminal.Gui.Views;

namespace Burrow.Startup.Helpers;

public class MenuBarHelper : IMenuBarHelper
{
    private readonly IApplication _app;
    private readonly IMenuHandler _menuHandler;
    private readonly IApplicationStateManager _applicationStateManager;
    private readonly IMenuService _menuService;
    
    
    public MenuBarHelper(IApplication app, IMenuHandler menuHandler, IApplicationStateManager applicationStateManager,
        IMenuService menuService)
    {
        _app = app;
        _menuHandler = menuHandler;
        _applicationStateManager = applicationStateManager;
        _menuService = menuService;
    }
    
    public MenuBarItem[] BuildMenuBar()
    {
        return                                                                                                                                                                                                                                                                                
        [                                                                                                                                                                                                                                                                                     
            new MenuBarItem("_File", [new MenuItem("_Quit", "", () => _app.RequestStop())]),                                                                                                                                                                                                  
            new MenuBarItem("_Help", [new MenuItem("_About", "", _menuHandler.ShowAbout)]),                                                                                                                                                                                                   
            new MenuBarItem("_Close Tunnels", BuildTunnelMenuItems())                                                                                                                                                                                                                         
        ]; 
    }
    
    private MenuItem[] BuildTunnelMenuItems()
    {
        var open = _applicationStateManager.TunnelStates.Values
            .Where(x => x.Status is TunnelStateStatus.Connected or TunnelStateStatus.Connecting
                or TunnelStateStatus.Reconnecting);
        
        if (!open.Any())
        {
            return [new MenuItem {Title = "(No tunnels open)", Enabled = false}];
        }

        return open.Select(x =>
            new MenuItem(x.Name, $"{x.LocalPort}", () => _ = _menuService.HandleKillTunnel(x.Name))).ToArray();
        
    }
}