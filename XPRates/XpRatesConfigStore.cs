using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Utils;

namespace XPRates;

/// <summary>
///     Owns the one config instance shared by the mod and the SIC config editor.
///     Has no database dependencies so SIC can build it at any point during startup.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class XpRatesConfigStore
{
    private readonly ISptLogger<XpRatesConfigStore> _logger;
    private readonly JsonUtil _jsonUtil;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public XpRatesConfigStore(ISptLogger<XpRatesConfigStore> logger, JsonUtil jsonUtil)
    {
        _logger = logger;
        _jsonUtil = jsonUtil;

        ModFolder = Path.GetDirectoryName(typeof(XpRatesConfigStore).Assembly.Location)!;
        ConfigPath = Path.Combine(ModFolder, "config.json");
        Config = Load();
    }

    public string ModFolder { get; }
    public string ConfigPath { get; }

    /// <summary>Never replaced, only changed in place: SIC keeps a reference to it</summary>
    public XpRatesConfig Config { get; }

    /// <summary>Raised when the config changed at runtime and the multipliers should be applied again</summary>
    public event Action<string>? ConfigChanged;

    public void NotifyChanged(string reason)
    {
        ConfigChanged?.Invoke(reason);
    }

    /// <summary>Writes the given config to disk and makes it the live config</summary>
    public async Task SaveAndApplyAsync(XpRatesConfig edited, CancellationToken cancellationToken)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await File.WriteAllTextAsync(ConfigPath, _jsonUtil.Serialize(edited, true), cancellationToken);
        }
        finally
        {
            _fileLock.Release();
        }

        if (!ReferenceEquals(edited, Config))
        {
            Config.CopyFrom(edited);
        }

        NotifyChanged("saved in SIC");
    }

    private XpRatesConfig Load()
    {
        if (!File.Exists(ConfigPath))
        {
            var defaults = new XpRatesConfig();
            try
            {
                File.WriteAllText(ConfigPath, _jsonUtil.Serialize(defaults, true));
                _logger.Info($"[XP Rates] Created default config at {ConfigPath}");
            }
            catch (Exception ex)
            {
                _logger.Warning($"[XP Rates] Could not write default config: {ex.Message}");
            }

            return defaults;
        }

        try
        {
            var loaded = _jsonUtil.DeserializeFromFile<XpRatesConfig>(ConfigPath);
            if (loaded is not null)
            {
                // Sections missing from an older or hand edited file fall back to defaults
                var config = new XpRatesConfig();
                config.CopyFrom(loaded);
                return config;
            }

            _logger.Error("[XP Rates] config.json was empty, using defaults (file left untouched)");
        }
        catch (Exception ex)
        {
            _logger.Error($"[XP Rates] config.json could not be read, using defaults (file left untouched): {ex.Message}");
        }

        return new XpRatesConfig();
    }
}
