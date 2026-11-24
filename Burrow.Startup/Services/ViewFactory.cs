using System.Collections.ObjectModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Burrow.Startup.Services;

public class ViewFactory : IViewFactory
{
    private readonly IMenuNavigationManager _navigationManager;
    private readonly IMenuHandler _menuHandler;
    private readonly IMenuService _menuService;
    private readonly IAwsService _awsService;
    private readonly ISsmConnectionConfigurationManager _configManager;
    private readonly IApplicationStateManager _editContext;
    
    public ViewFactory(
        IMenuNavigationManager navigationManager,
        IMenuHandler menuHandler,
        IMenuService menuService,
        IAwsService awsService,
        ISsmConnectionConfigurationManager configManager,
        IApplicationStateManager editContext)
    {
        _navigationManager = navigationManager;
        _menuHandler = menuHandler;
        _menuService = menuService;
        _awsService = awsService;
        _configManager = configManager;
        _editContext = editContext;
    }

    public View CreateCurrentMenuView()
    {
        return _navigationManager.CurrentMenuState switch
        {
            MainMenu.MainMenu => 
                CreateEnumMenuViewReturnAction<MainMenuOptions>(_menuHandler.HandleMainMenuSelection),
            
            MainMenuOptions _ =>
                CreateEnumMenuViewReturnAction<MainMenuOptions>(_menuHandler.HandleMainMenuSelection),
            
            OpenSsmTunnelsSubMenu.SelectTunnelsToOpen => 
                CreateMultiSelectMenuViewReturnFuncAction(_configManager.GetTunnelConfigNames().ConvertToObservableCollection(), _awsService.HandleOpenSsmTunnels),
            
            OpenSsmTunnelsSubMenu _ => 
                CreateStringMenuViewReturnAction(_awsService.GetAwsProfileNames().ConvertToObservableCollection(), _menuService.HandleAwsProfileSelection),
            
            ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration => 
                CreateTunnelConfigFormViewReturnFuncAction(_menuService.OnAddNewConfigurationSubmitted),
            
            ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration => 
                CreateStringMenuViewReturnFuncAction(_configManager.GetTunnelConfigNames().ConvertToObservableCollection(), _menuHandler.HandleNavigateToEditConfiguration),
            
            ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration =>
                CreateStringMenuViewReturnFuncAction(_configManager.GetTunnelConfigNames().ConvertToObservableCollection(), _menuService.OnDeleteConfigurationSubmitted),
            
            SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu  =>
                CreateEnumMenuViewReturnAction<ModifySsmTunnelConfigurationsSubMenu>(_menuHandler.HandleModifySubMenuSelection),
            
            SsmConfigurationScreenOptions.EditSsmConfiguration => 
                CreateTunnelConfigFormViewReturnFuncAction(_menuService.OnEditConfigurationSubmitted),
            
            ProgramOptionsSubMenu _ =>
                CreateEnumMenuViewReturnAction<ProgramOptionsSubMenu>(_menuHandler.HandleProgramSubMenuSelection),
            
            _ => new View()
        };
    }

    private View CreateTunnelConfigFormViewReturnFuncAction(Func<SsmConnectionConfiguration, Task> onSubmitAsync)
    {
        var container = new View
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true
        };

        var txtNamePlaceholder = "uat";
        var txtBastionPlaceholder = "i-";
        var txtDbUrlPlaceholder = "uat..cluster..ap-southeast-2.rds.amazonaws.com";
        var txtRemotePortPlaceholder = "5432";
        var txtLocalPortPlaceholder = "5432";
        var txtRegionPlaceholder = "ap-southeast-2";
        if (_editContext.GetPendingEditConfiguration() is SsmConnectionConfiguration ssmConfig)
        {
            txtNamePlaceholder = ssmConfig.Name;
            txtBastionPlaceholder = ssmConfig.BastianInstanceId;
            txtDbUrlPlaceholder = ssmConfig.DatabaseUrl;
            txtRemotePortPlaceholder = ssmConfig.DatabaseRemotePort.ToString();
            txtLocalPortPlaceholder = ssmConfig.DatabaseLocalPort.ToString();
            txtRegionPlaceholder = ssmConfig.Region;
        }

        var lblName = new Label { Text = "Connection Name:", X = 0, Y = 0 };
        var txtName = new TextField { Text = $"{txtNamePlaceholder}", X = 0, Y = Pos.Bottom(lblName), Width = Dim.Percent(60)};

        var lblBastion = new Label { Text = "Bastion Instance ID:", X = 0, Y = Pos.Bottom(txtName) + 1 };
        var txtBastion = new TextField { Text = $"{txtBastionPlaceholder}", X = 0, Y = Pos.Bottom(lblBastion), Width = Dim.Percent(60) };

        var lblDbUrl = new Label { Text = "Database URL:", X = 0, Y = Pos.Bottom(txtBastion) + 1 };
        var txtDbUrl = new TextField { Text = $"{txtDbUrlPlaceholder}", X = 0, Y = Pos.Bottom(lblDbUrl), Width = Dim.Percent(60) };

        var lblRemotePort = new Label { Text = "Database Remote Port:", X = 0, Y = Pos.Bottom(txtDbUrl) + 1 };
        var txtRemotePort = new TextField { Text = $"{txtRemotePortPlaceholder}", X = 0, Y = Pos.Bottom(lblRemotePort), Width = Dim.Percent(60) };

        var lblLocalPort = new Label { Text = "Database Local Port:", X = 0, Y = Pos.Bottom(txtRemotePort) + 1 };
        var txtLocalPort = new TextField { Text = $"{txtLocalPortPlaceholder}", X = 0, Y = Pos.Bottom(lblLocalPort), Width = Dim.Percent(60) };

        var lblRegion = new Label { Text = "AWS Region:", X = 0, Y = Pos.Bottom(txtLocalPort) + 1 };
        var txtRegion = new TextField { Text = $"{txtRegionPlaceholder}", X = 0, Y = Pos.Bottom(lblRegion), Width = Dim.Percent(60) };
        
        var btnSave = new Button { Text = "_Save", X = 0, Y = Pos.Bottom(txtRegion) + 2 };
        var btnCancel = new Button { Text = "_Cancel", X = Pos.Right(btnSave) + 2, Y = Pos.Top(btnSave) };

        // Save handler
        btnSave.Accepting += (sender, e) =>
        {
            var formData = new SsmConnectionConfiguration
            {
                Name = txtName.Text.ToString() ?? "",
                BastianInstanceId = txtBastion.Text.ToString() ?? "",
                DatabaseUrl = txtDbUrl.Text.ToString() ?? "",
                Region = txtRegion.Text.ToString() ?? "",
                DatabaseRemotePort = int.TryParse(txtRemotePort.Text.ToString(), out var remotePort) ? remotePort : 0,
                DatabaseLocalPort = int.TryParse(txtLocalPort.Text.ToString(), out var localPort) ? localPort : 0
            };

            _ = onSubmitAsync(formData);
            e.Handled = true;
        };

        // Cancel handler
        btnCancel.Accepting += (sender, e) =>
        {
            _navigationManager.Pop();
            e.Handled = true;
        };

        // Add controls to container
        container.Add(lblName);
        container.Add(txtName);
        container.Add(lblBastion);
        container.Add(txtBastion);
        container.Add(lblDbUrl);
        container.Add(txtDbUrl);
        container.Add(lblRemotePort);
        container.Add(txtRemotePort);
        container.Add(lblLocalPort);
        container.Add(txtLocalPort);
        container.Add(lblRegion);
        container.Add(txtRegion);
        container.Add(btnSave);
        container.Add(btnCancel);

        txtName.SetFocus();

        return container;
    }

    private View CreateStringMenuViewReturnFuncAction(ObservableCollection<string> observableItems, Func<string, Task> onSubmit)
    {
        if (observableItems.Count == 0)
        {
            return CreateEmptyContainer("(No options found.)");
        }

        ListView listView = new()
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true
        };

        listView.SetSource(observableItems);
        listView.SelectedItem = 0;

        listView.Accepting += (sender, e) =>
        {
            if (listView.SelectedItem is int index && index >= 0 && index < observableItems.Count)
            {
                e.Handled = true;
                string selectedItem = observableItems[index];
                
                _ = onSubmit(selectedItem);
            }
        };

        return listView;
    }

    private View CreateMultiSelectMenuViewReturnFuncAction(ObservableCollection<string> observableItems,
        Func<List<string>, Task> onSubmitAsync)
    {
        if (observableItems.Count == 0)
        {
            return CreateEmptyContainer("(No options found.)");
        }
        
        var container = new View
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true
        };
        
        var listView = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(1),
            Height = Dim.Fill(1),
            CanFocus = true,
            MarkMultiple = true,
            ShowMarks = true
        };
        
        listView.SetSource(observableItems);
        
        var btnSave = new Button { Text = "_Confirm", X = 0, Y = Pos.AnchorEnd(1)};
        var btnCancel = new Button { Text = "_Cancel", X = Pos.Right(btnSave) + 2, Y = Pos.Top(btnSave)};

        btnSave.Accepting += (sender, e) =>
        {
            var selectedItems = new List<string>();
            for (int i = 0; i < observableItems.Count; i++)
            {
                if (listView.Source?.IsMarked(i) == true)
                {
                    selectedItems.Add(observableItems[i]);
                }
            }

            _ = onSubmitAsync(selectedItems);
            e.Handled = true;
        };
        
        btnCancel.Accepting += (sender, e) =>
        {
            _navigationManager.Pop();
            e.Handled = true;
        };
    
        container.Add(listView);
        container.Add(btnSave);
        container.Add(btnCancel);
    
        return container;
    }

    private ListView CreateStringMenuViewReturnAction(ObservableCollection<string> observableItems, Action<string> onAccept)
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

    private ListView CreateEnumMenuViewReturnAction<T>(Action<T> onAccept) where T : struct, Enum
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

    private View CreateEmptyContainer(string? placeholderText)
    {
        View emptyContainer = new()
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        
        Label placeholderLabel = new()
        {
            Text = placeholderText ?? "(No options found.)",
            X = Pos.Center(),
            Y = Pos.Center(),
            Enabled = false
        };

        emptyContainer.Add(placeholderLabel);
        return emptyContainer;
    }
}