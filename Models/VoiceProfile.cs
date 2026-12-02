namespace FishAudioStudio.Models;

/// <summary>
/// Représente un profil de voix enregistré dans la bibliothèque locale (voices.json).
/// </summary>
public class VoiceProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Nom convivial de la voix (ex: "Alice", "Narrateur FR").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Langue ou style vocal (ex: "FR - Naturel", "EN - Dynamique").
    /// </summary>
    public string LanguageStyle { get; set; } = string.Empty;

    /// <summary>
    /// Identifiant de référence Fish Audio (reference_id).
    /// </summary>
    public string ReferenceId { get; set; } = string.Empty;

    public override string ToString() =>
        string.IsNullOrWhiteSpace(LanguageStyle) ? Name : $"{Name} ({LanguageStyle})";
}
