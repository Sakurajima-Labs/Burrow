using Terminal.Gui.Views;

namespace Burrow.Startup.Interfaces.Helpers;

public interface IMenuBarHelper
{
    MenuBarItem[] BuildMenuBar();
    StatusBar BuildStatusBar();
}