using System.Collections.ObjectModel;
using Burrow.Startup.Helpers;
using Burrow.Startup.Interfaces;
using Burrow.Startup.Interfaces.Menus;
using Burrow.Startup.Models;
using Burrow.Startup.Models.Menus;
using Burrow.Startup.Views;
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
            
            AddNewSsmConfigurationOptionSubOptionsMenu.LinkByInstanceId =>
                CreateInstanceIdConfigForm(_menuService.OnAddNewConfigurationSubmitted),
            
            AddNewSsmConfigurationOptionSubOptionsMenu.LinkByAsgTags  =>
                CreateAsgTagConfigForm(_menuService.OnAddNewConfigurationSubmitted),
            
            ModifySsmTunnelConfigurationsSubMenu.AddNewSsmConfiguration => 
                CreateEnumMenuViewReturnAction<AddNewSsmConfigurationOptionSubOptionsMenu>(_menuHandler.HandleAddSsmConfigurationOptionSubOptions),
            
            ModifySsmTunnelConfigurationsSubMenu.ModifySsmTunnelConfiguration => 
                CreateStringMenuViewReturnFuncAction(_configManager.GetTunnelConfigNames().ConvertToObservableCollection(), _menuHandler.HandleNavigateToEditConfiguration),
            
            ModifySsmTunnelConfigurationsSubMenu.DeleteSsmTunnelConfiguration =>
                CreateStringMenuViewReturnFuncAction(_configManager.GetTunnelConfigNames().ConvertToObservableCollection(), _menuService.OnDeleteConfigurationSubmitted),
            
            SsmConfigurationScreenOptions.RenderSsmConfigurationScreenMenu  =>
                CreateEnumMenuViewReturnAction<ModifySsmTunnelConfigurationsSubMenu>(_menuHandler.HandleModifySubMenuSelection),
            
            SsmConfigurationScreenOptions.EditSsmConfiguration => 
                CreateEditConfigForm(_menuService.OnEditConfigurationSubmitted),
            
            ProgramOptionsSubMenu _ =>
                CreateEnumMenuViewReturnAction<ProgramOptionsSubMenu>(_menuHandler.HandleProgramSubMenuSelection),
            
            _ => new View()
        };
    }

    public View CreateEditConfigForm(Func<SsmConnectionConfiguration, Task> onSubmitAsync)
    {

        var existing = _editContext.GetPendingEditConfiguration();
        
        // Link by Instance Id
        if (!string.IsNullOrEmpty(existing.BastianInstanceId))
        {
            return CreateEditInstanceIdConfigForm(existing, onSubmitAsync);
        }
        else
        {
            // Link by Asg Tag
            return CreateEditAsgTagConfigForm(existing, onSubmitAsync);
        }

    }



    public View CreateEditInstanceIdConfigForm(SsmConnectionConfiguration existing, Func<SsmConnectionConfiguration, Task> onSubmitAsync)
        {
            var container = CreateFormContainer();
            var lblName = new Label { Text = "Connection Name:", X = 0, Y = 0 };
            var txtName = CreateTrimmedTextField(existing.Name, 0, Pos.Bottom(lblName), Dim.Percent(60));
            var lblBastion = new Label { Text = "Bastion Instance ID:", X = 0, Y = Pos.Bottom(txtName) + 1 };
            var txtBastion = CreateTrimmedTextField(existing.BastianInstanceId, 0, Pos.Bottom(lblBastion), Dim.Percent(60));
            container.Add(lblName, txtName, lblBastion, txtBastion);
            var db = AddDatabaseFields(
                container,
                anchor: txtBastion,
                dbUrl: existing.DatabaseUrl,
                remotePort: existing.DatabaseRemotePort.ToString(),
                localPort: existing.DatabaseLocalPort.ToString(),
                region: existing.Region);
            
            AddFormButtons(container, anchor: db.Region, submitText: "_Update", onSubmit: () =>
            {
                var config = BuildConfig(txtName.Text, db);
                config.UseAsgTagsForPairing = false;
                config.BastianInstanceId = txtBastion.Text;
                _ = onSubmitAsync(config);
            });
            txtName.SetFocus();
            return container;
        }
        public View CreateEditAsgTagConfigForm(SsmConnectionConfiguration existing, Func<SsmConnectionConfiguration, Task> onSubmitAsync)
        {
            var container = CreateFormContainer();
            var lblName = new Label { Text = "Connection Name:", X = 0, Y = 0 };
            var txtName = CreateTrimmedTextField(existing.Name, 0, Pos.Bottom(lblName), Dim.Percent(60));
            var asgTags = new AsgTagListView(existing.AsgTags)
            {
                X = 0,
                Y = Pos.Bottom(txtName) + 1
            };
            container.Add(lblName, txtName, asgTags);
            var db = AddDatabaseFields(
                container,
                anchor: asgTags,
                dbUrl: existing.DatabaseUrl,
                remotePort: existing.DatabaseRemotePort.ToString(),
                localPort: existing.DatabaseLocalPort.ToString(),
                region: existing.Region);
        
            AddFormButtons(container, anchor: db.Region, submitText: "_Update", onSubmit: () =>
            {
                var config = BuildConfig(txtName.Text, db);
                config.UseAsgTagsForPairing = true;
                config.AsgTags = asgTags.GetTags();
                _ = onSubmitAsync(config);
            });
            txtName.SetFocus();
            return container;
        }

        public View CreateAsgTagConfigForm(Func<SsmConnectionConfiguration, Task> onSubmitAsync)
        {
            var container = CreateFormContainer();
            var lblName = new Label { Text = "Connection Name:", X = 0, Y = 0 };
            var txtName = CreateTrimmedTextField("uat", 0, Pos.Bottom(lblName), Dim.Percent(60));

            var asgTags = new AsgTagListView
            {
                X = 0,
                Y = Pos.Bottom(txtName) + 1
            };

            container.Add(lblName, txtName, asgTags);

            var db = AddDatabaseFields(
                container,
                anchor: asgTags,
                dbUrl: "uat..cluster..ap-southeast-2.rds.amazonaws.com",
                remotePort: "5432",
                localPort: "5432",
                region: "ap-southeast-2");

            AddFormButtons(container, anchor: db.Region, submitText: "_Save", onSubmit: () =>
            {
                var config = BuildConfig(txtName.Text, db);
                config.UseAsgTagsForPairing = true;
                config.AsgTags = asgTags.GetTags();
                _ = onSubmitAsync(config);
            });
            txtName.SetFocus();
            return container;
        }
    
        public View CreateInstanceIdConfigForm(Func<SsmConnectionConfiguration, Task> onSubmitAsync)
        {
            var container = CreateFormContainer();
            var lblName = new Label { Text = "Connection Name:", X = 0, Y = 0 };
            var txtName = CreateTrimmedTextField("uat", 0, Pos.Bottom(lblName), Dim.Percent(60));
            var lblBastion = new Label { Text = "Bastion Instance ID:", X = 0, Y = Pos.Bottom(txtName) + 1 };
            var txtBastion = CreateTrimmedTextField("i-", 0, Pos.Bottom(lblBastion), Dim.Percent(60));
            container.Add(lblName, txtName, lblBastion, txtBastion);
            var db = AddDatabaseFields(
                container,
                anchor: txtBastion,
                dbUrl: "uat..cluster..ap-southeast-2.rds.amazonaws.com",
                remotePort: "5432",
                localPort: "5432",
                region: "ap-southeast-2");
            AddFormButtons(container, anchor: db.Region, submitText: "_Save", onSubmit: () =>
            {
                var config = BuildConfig(txtName.Text, db);
                config.UseAsgTagsForPairing = false;
                config.BastianInstanceId = txtBastion.Text;
                _ = onSubmitAsync(config);
            });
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
    
    // --- PRIVATE HELPERS ----------------------------------------------------
    
    private sealed record DatabaseFieldGroup(
        TextField DbUrl,
        TextField RemotePort,
        TextField LocalPort,
        TextField Region);
    private static View CreateFormContainer() => new()
    {
        X = 1,
        Y = 1,
        Width = Dim.Fill(1),
        Height = Dim.Fill(1),
        CanFocus = true
    };
    private static DatabaseFieldGroup AddDatabaseFields(View container, View anchor,
        string dbUrl,
        string remotePort,
        string localPort,
        string region)
    {
        var lblDbUrl = new Label { Text = "Database URL:", X = 0, Y = Pos.Bottom(anchor) + 1 };
        var txtDbUrl = CreateTrimmedTextField(dbUrl, 0, Pos.Bottom(lblDbUrl), Dim.Percent(60));
        var lblRemotePort = new Label { Text = "Database Remote Port:", X = 0, Y = Pos.Bottom(txtDbUrl) + 1 };
        var txtRemotePort = CreateTrimmedTextField(remotePort, 0, Pos.Bottom(lblRemotePort), Dim.Percent(60));
        var lblLocalPort = new Label { Text = "Database Local Port:", X = 0, Y = Pos.Bottom(txtRemotePort) + 1 };
        var txtLocalPort = CreateTrimmedTextField(localPort, 0, Pos.Bottom(lblLocalPort), Dim.Percent(60));
        var lblRegion = new Label { Text = "AWS Region:", X = 0, Y = Pos.Bottom(txtLocalPort) + 1 };
        var txtRegion = CreateTrimmedTextField(region, 0, Pos.Bottom(lblRegion), Dim.Percent(60));
        container.Add(
            lblDbUrl, txtDbUrl,
            lblRemotePort, txtRemotePort,
            lblLocalPort, txtLocalPort,
            lblRegion, txtRegion);
        return new DatabaseFieldGroup(txtDbUrl, txtRemotePort, txtLocalPort, txtRegion);
    }
    private void AddFormButtons(View container, View anchor, string submitText, Action onSubmit)
    {
        var btnSubmit = new Button { Text = submitText, X = 0, Y = Pos.Bottom(anchor) + 2 };
        var btnCancel = new Button { Text = "_Cancel", X = Pos.Right(btnSubmit) + 2, Y = Pos.Top(btnSubmit) };
        btnSubmit.Accepted += (_, _) => onSubmit();
        btnCancel.Accepted += (_, _) => _navigationManager.Pop();
        container.Add(btnSubmit, btnCancel);
    }
    private static SsmConnectionConfiguration BuildConfig(string name, DatabaseFieldGroup db) => new()
    {
        Name = name,
        DatabaseUrl = db.DbUrl.Text,
        Region = db.Region.Text,
        DatabaseRemotePort = int.TryParse(db.RemotePort.Text, out var remotePort) ? remotePort : 0,
        DatabaseLocalPort = int.TryParse(db.LocalPort.Text, out var localPort) ? localPort : 0
    };
    private static TextField CreateTrimmedTextField(string text, Pos x, Pos y, Dim width)
    {
        var tf = new TextField { Text = text, X = x, Y = y, Width = width };
        tf.HasFocusChanged += (_, e) =>
        {
            if (!e.NewValue)
            {
                var trimmed = tf.Text.Trim();
                if (trimmed != tf.Text)
                {
                    tf.Text = trimmed;
                }
            }
        };
        return tf;
    }
}
