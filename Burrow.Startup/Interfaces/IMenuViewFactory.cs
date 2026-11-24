using Terminal.Gui.ViewBase;

namespace Burrow.Startup.Interfaces;

public interface IMenuViewFactory
{
    View CreateCurrentMenuView();
}
