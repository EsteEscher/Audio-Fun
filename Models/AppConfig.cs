namespace FishAudioStudio.Models;

/// <summary>
/// Configuration applicative persistée dans config.json.
/// </summary>
public class AppConfig
{
    public const string DefaultFreeModel = "s2.1-pro-free";

    /// <summary>
    /// Clé API Fish Audio (Bearer Token).
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Modèle Fish Audio utilisé pour la synthèse (par défaut le modèle gratuit s2.1-pro-free).
    /// </summary>
    public string Model { get; set; } = DefaultFreeModel;
}
