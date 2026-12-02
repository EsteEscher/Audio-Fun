namespace FishAudioStudio.Models;

/// <summary>
/// Paramètres de mastering du Laboratoire Audio DSP.
/// </summary>
public sealed class DspSettings
{
    public float Speed { get; set; } = 1.0f;
    public float BassDb { get; set; }
    public float MidDb { get; set; }
    public float TrebleDb { get; set; }
    public float ReverbMix { get; set; } // 0.0 à 0.6
    public bool UseCompressor { get; set; } = true;
    public bool Normalize { get; set; } = true;
    public bool TrimSilence { get; set; }
    public string? BgmFilePath { get; set; }
    public float BgmVolume { get; set; } = 0.18f;

    public static DspSettings FromPreset(string presetName) => presetName switch
    {
        "podcast" => new DspSettings { Speed = 1.0f, BassDb = 3f, MidDb = 2f, TrebleDb = 4f, ReverbMix = 0f, UseCompressor = true, Normalize = true },
        "warm" => new DspSettings { Speed = 0.95f, BassDb = 6f, MidDb = -1f, TrebleDb = -2f, ReverbMix = 0.10f, UseCompressor = true, Normalize = true },
        "radio" => new DspSettings { Speed = 1.05f, BassDb = -10f, MidDb = 8f, TrebleDb = -8f, ReverbMix = 0.04f, UseCompressor = true, Normalize = true },
        "cinema" => new DspSettings { Speed = 0.95f, BassDb = 5f, MidDb = 0f, TrebleDb = 2f, ReverbMix = 0.28f, UseCompressor = true, Normalize = true },
        _ => new DspSettings { Speed = 1.0f, BassDb = 0f, MidDb = 0f, TrebleDb = 0f, ReverbMix = 0f, UseCompressor = false, Normalize = true }
    };
}
