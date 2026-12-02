namespace FishAudioStudio.Models;

/// <summary>
/// Représente une réplique individuelle dans le Studio Discussion.
/// </summary>
public class DialogueLine
{
    /// <summary>
    /// Identifiant du profil de voix sélectionné (VoiceProfile.Id) ou reference_id direct.
    /// </summary>
    public string VoiceId { get; set; } = string.Empty;

    /// <summary>
    /// Nom d'affichage de l'interlocuteur.
    /// </summary>
    public string SpeakerName { get; set; } = string.Empty;

    /// <summary>
    /// ReferenceId Fish Audio utilisé lors de la synthèse.
    /// </summary>
    public string ReferenceId { get; set; } = string.Empty;

    /// <summary>
    /// Texte de la réplique (pouvant contenir des balises d'émotion Fish Audio comme [excited], [chuckle]).
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Durée du silence à insérer après cette réplique (en millisecondes).
    /// </summary>
    public int SilenceAfterMs { get; set; } = 400;
}
