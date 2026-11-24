using System.Text.Json;

namespace Burrow.Startup.Models;


// TODO code smell. Violates SRP
// Move all these child Managers out of ApplicationStateManager into their own independent service
public class ApplicationStateManager
{
    // Facade
    private readonly MenuNavigationManager _menuNavigationManager;

    private readonly SsmConnectionConfigurationManager _ssmConnectionConfigurationManager;

    public event Action? StateChanged;

    public Enum CurrentMenuState => _menuNavigationManager.CurrentMenuState;

    public ConfigFile ConfigFile => _ssmConnectionConfigurationManager.Config;

    public ApplicationStateManager(Enum initialMenu, SsmConnectionConfigurationManager ssmConnectionConfigurationManager)
    {
        _menuNavigationManager = new MenuNavigationManager(initialMenu);
        _ssmConnectionConfigurationManager = ssmConnectionConfigurationManager;
    }

    public void NavigateTo<TMenu>(TMenu newMenu) where TMenu : struct, Enum
    {
        _menuNavigationManager.Push(newMenu);
        StateChanged?.Invoke();
    }

    public bool GoBack()
    {
        bool popped = _menuNavigationManager.Pop();
        if (popped)
        {
            StateChanged?.Invoke();
        }
        return popped;
    }
    
    public async Task LoadConfigFileAsync()
    {
        await _ssmConnectionConfigurationManager.LoadConfigurationAsync();
    }
    
    public async Task AddOrUpdateTunnelConfigurationAsync(SsmConnectionConfiguration config)
    {
        await _ssmConnectionConfigurationManager.AddOrUpdateTunnelConfigurationAsync(config);
    }
    
    public async Task RemoveTunnelConfigurationAsync(string tunnelConfigName)
    {
        await _ssmConnectionConfigurationManager.RemoveTunnelConfigurationAsync(tunnelConfigName);
    }
    
    public string GetConfigFileLocation()
    {
        return _ssmConnectionConfigurationManager.GetConfigFileLocation();
    }

    public async Task SaveFullConfigAsync()
    {
        await _ssmConnectionConfigurationManager.SaveFullConfigAsync();
    }
    
    public IList<string> GetTunnelConfigNames()
    {
        return _ssmConnectionConfigurationManager.GetTunnelConfigNames();
    }
}

public class MenuNavigationManager
{
    private readonly Stack<Enum> _history = new();
    public Enum CurrentMenuState => _history.Peek();
    private bool CanGoBack => _history.Count > 1;

    public MenuNavigationManager(Enum initialMenu)
    {
        _history.Push(initialMenu);
    }

    public void Push<TMenu>(TMenu newMenu) where TMenu : struct, Enum
    {
        _history.Push(newMenu);
    }

    public bool Pop()
    {
        if (CanGoBack)
        {
            _history.Pop();
            return true;
        }
        return false; // Already at root menu
    }
}

public class SsmConnectionConfigurationManager
{
    private readonly string _configDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Burrow");
    private readonly string _configFilePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public ConfigFile Config { get; private set; } = new();

    public SsmConnectionConfigurationManager()
    {
        _configFilePath = Path.Combine(_configDirectory, "config.json");
    }

    public string GetConfigFileLocation() => _configFilePath;
    
    public IList<string> GetTunnelConfigNames() => Config.SsmConnectionConfigurations.Select(x => x.Name).ToList();


    public async Task<ConfigFile> LoadConfigurationAsync(CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_configFilePath))
            {
                Config = new ConfigFile();
                await SaveInternalAsync(Config, cancellationToken);
                return Config;
            }

            string json = await File.ReadAllTextAsync(_configFilePath, cancellationToken);
            Config = JsonSerializer.Deserialize<ConfigFile>(json, JsonOptions) ?? new ConfigFile();
            return Config;
        }
        catch (Exception ex)
        {
            // TODO Check this
            System.Diagnostics.Debug.WriteLine($"Failed to load config file: {ex.Message}");
            Config = new ConfigFile();
            return Config;
        }
        finally
        {
            _fileLock.Release();
        }
    }
    
    public async Task AddOrUpdateTunnelConfigurationAsync(SsmConnectionConfiguration item, CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            Config.SsmConnectionConfigurations.RemoveAll(c => 
                string.Equals(c.Name, item.Name, StringComparison.OrdinalIgnoreCase));
            
            Config.SsmConnectionConfigurations.Add(item);
            
            await SaveInternalAsync(Config, cancellationToken);
        }
        finally
        {
            _fileLock.Release();
        }
    }
    
    public async Task RemoveTunnelConfigurationAsync(string name, CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            int removed = Config.SsmConnectionConfigurations.RemoveAll(c => 
                string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

            if (removed > 0)
            {
                await SaveInternalAsync(Config, cancellationToken);
            }
        }
        finally
        {
            _fileLock.Release();
        }
    }
    
    public async Task SaveFullConfigAsync(CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await SaveInternalAsync(Config, cancellationToken);
        }
        finally
        {
            _fileLock.Release();
        }
    }
    
    private async Task SaveInternalAsync(ConfigFile config, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_configDirectory))
        {
            Directory.CreateDirectory(_configDirectory);
        }

        string tempPath = _configFilePath + ".tmp";
        string json = JsonSerializer.Serialize(config, JsonOptions);
        
        await File.WriteAllTextAsync(tempPath, json, cancellationToken);
        
        File.Move(tempPath, _configFilePath, overwrite: true);
    }
}