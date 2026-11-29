using System.Text.Json;
using Burrow.Startup.Interfaces.Menus;

namespace Burrow.Startup.Models.Menus;

public class SsmConnectionConfigurationManager : ISsmConnectionConfigurationManager
{
    private readonly string _configDirectory;
    private readonly string _configFilePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public ConfigFile Config { get; private set; } = new();

    public SsmConnectionConfigurationManager()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Burrow"))
    {
    }

    public SsmConnectionConfigurationManager(string configDirectory)
    {
        _configDirectory = configDirectory;
        _configFilePath = Path.Combine(_configDirectory, "config.json");
    }

    public string GetConfigFileLocation() => _configFilePath;
    
    public IList<string> GetTunnelConfigNames() => Config.SsmConnectionConfigurations.Select(x => x.Name).ToList();

    public List<SsmConnectionConfiguration> GetTunnelConfigurationsById(List<string> names)
    {
        return Config.SsmConnectionConfigurations.Where(x => names.Contains(x.Name)).ToList();
    }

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
            System.Diagnostics.Debug.WriteLine($"Failed to load config file: {ex.Message}");
            Config = new ConfigFile();
            return Config;
        }
        finally
        {
            _fileLock.Release();
        }
    }
    
    public async Task AddOrUpdateTunnelConfigurationAsync(SsmConnectionConfiguration item, string? originalName, CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            Config.SsmConnectionConfigurations.RemoveAll(c => string.Equals(c.Name, item.Name, StringComparison.OrdinalIgnoreCase) 
                                                              || (!string.IsNullOrEmpty(originalName) && string.Equals(c.Name, originalName, StringComparison.OrdinalIgnoreCase)));
            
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