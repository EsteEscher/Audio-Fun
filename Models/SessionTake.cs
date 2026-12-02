namespace FishAudioStudio.Models;

/// <summary>
/// Représente une prise audio générée durant la session en cours.
/// </summary>
public sealed class SessionTake
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public string Label { get; init; } = string.Empty;
    public string Format { get; init; } = "wav";
    public byte[] AudioBytes { get; init; } = Array.Empty<byte>();

    public override string ToString() =>
        $"[{CreatedAt:HH:mm:ss}] {Label} ({Format.ToUpperInvariant()}, {AudioBytes.Length / 1024.0:F1} Ko)";
}
