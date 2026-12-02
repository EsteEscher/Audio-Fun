using System.IO;
using System.Text.Json;
using FishAudioStudio.Models;

namespace FishAudioStudio.Services;

/// <summary>
/// Gère la persistance locale de la configuration (config.json) et des voix (voices.json).
/// </summary>
public sealed class LocalStorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _configPath;
    private readonly string _voicesPath;

    public LocalStorageService(string? baseDirectory = null)
    {
        var root = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;

        _configPath = Path.Combine(root, "config.json");
        _voicesPath = Path.Combine(root, "voices.json");
    }

    public AppConfig LoadConfig()
    {
        if (!File.Exists(_configPath))
        {
            return new AppConfig();
        }

        try
        {
            var json = File.ReadAllText(_configPath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            if (string.IsNullOrWhiteSpace(config.Model))
            {
                config.Model = AppConfig.DefaultFreeModel;
            }
            return config;
        }
        catch
        {
            return new AppConfig();
        }
    }

    public void SaveConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(_configPath, json);
    }

    public List<VoiceProfile> LoadVoices()
    {
        if (!File.Exists(_voicesPath))
        {
            return new List<VoiceProfile>();
        }

        try
        {
            var json = File.ReadAllText(_voicesPath);
            return JsonSerializer.Deserialize<List<VoiceProfile>>(json, JsonOptions) ?? new List<VoiceProfile>();
        }
        catch
        {
            return new List<VoiceProfile>();
        }
    }

    public void SaveVoices(IEnumerable<VoiceProfile> voices)
    {
        ArgumentNullException.ThrowIfNull(voices);
        var json = JsonSerializer.Serialize(voices.ToList(), JsonOptions);
        File.WriteAllText(_voicesPath, json);
    }
}
