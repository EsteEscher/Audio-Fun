namespace FishAudioStudio.Models;

/// <summary>
/// Représente une réplique horodatée pour le doublage vidéo.
/// </summary>
public class DubbingCue
{
    public double StartSeconds { get; set; }
    public string VoiceId { get; set; } = string.Empty;
    public string SpeakerName { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
