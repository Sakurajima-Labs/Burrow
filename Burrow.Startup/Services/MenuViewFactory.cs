using System.Collections.ObjectModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Models;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class MenuViewFactory : IMenuViewFactory
{
    private readonly ApplicationLifecycleManager _lifecycleManager;
    private readonly IMenuService _menuService;
    private readonly IAwsService _awsService;

    public MenuViewFactory(ApplicationLifecycleManager lifecycleManager, IMenuService menuService, IAwsService awsService)
    {
        _lifecycleManager = lifecycleManager;
        _menuService = menuService;
        _awsService = awsService;
    }

    public View CreateCurrentMenuView()
    {
        return _lifecycleManager.CurrentMenuState switch
        {
            MainMenuOptions _ =>
                CreateEnumMenuView<MainMenuOptions>(_menuService.HandleMainMenuSelection),

            OpenSsmTunnelsSubMenu _ => 
                CreateStringMenuView(_awsService.GetAwsProfileNames().ConvertToObservableCollection(), _menuService.HandleAwsProfileSelection),
            
            ModifySsmTunnelConfigurationsSubMenu _ =>
                CreateEnumMenuView<ModifySsmTunnelConfigurationsSubMenu>(_menuService.HandleModifySubMenuSelection),

            ProgramOptionsSubMenu _ =>
                CreateEnumMenuView<ProgramOptionsSubMenu>(_menuService.HandleProgramSubMenuSelection),

            _ => new View()
        };
    }
    
    private ListView CreateStringMenuView(ObservableCollection<string> observableItems, Action<string> onAccept)
    {

        ListView listView = new()
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true
        };

        listView.SetSource(observableItems);

        if (observableItems.Count > 0)
        {
            listView.SelectedItem = 0;
        }

        listView.Accepting += (sender, e) =>
        {
            if (listView.SelectedItem is int index && index >= 0 && index < observableItems.Count)
            {
                onAccept(observableItems[index]);
                e.Handled = true;
            }
        };

        return listView;
    }

    private ListView CreateEnumMenuView<T>(Action<T> onAccept) where T : struct, Enum
    {
        var options = Enum.GetValues<T>().ToList();
        var descriptions = options
            .Select(item => EnumExtensions.GetDescription(item))
            .ToList();

        var observableDescriptions = new ObservableCollection<string>(descriptions);

        ListView listView = new()
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true
        };

        listView.SetSource(observableDescriptions);

        if (observableDescriptions.Count > 0)
        {
            listView.SelectedItem = 0;
        }

        listView.Accepting += (sender, e) =>
        {
            if (listView.SelectedItem is int index && index >= 0 && index < options.Count)
            {
                onAccept(options[index]);
                e.Handled = true;
            }
        };

        return listView;
    }

}

