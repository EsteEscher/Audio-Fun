using System.Diagnostics;
using System.IO;

namespace FishAudioStudio.Services;

/// <summary>
/// Service de doublage vidéo : assemble les répliques TTS aux timecodes exacts,
/// mixe éventuellement l'audio original de la vidéo via MediaFoundation, et remuxe via FFmpeg si disponible.
/// </summary>
public sealed class VideoDubbingService
{
    private const int SampleRate = 44100;

    /// <summary>
    /// Génère la piste audio synchronisée du doublage vidéo.
    /// </summary>
    public Task<byte[]> RenderDubbedAudioAsync(
        string? videoPath,
        IReadOnlyList<(double StartSeconds, byte[] WavBytes)> cues,
        float originalAudioVolume,
        float dubVoiceVolume,
        string outputFormat = "wav",
        CancellationToken cancellationToken = default)
    {
        if (cues is null || cues.Count == 0)
        {
            throw new ArgumentException("Aucune réplique de doublage fournie.", nameof(cues));
        }

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var decodedCues = new List<(int StartSample, float[] Samples)>(cues.Count);
            int maxSamples = 0;

            foreach (var cue in cues)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var samples = AudioEffectsService.DecodeToMonoFloatSamples(cue.WavBytes, "wav", out _);
                var startSample = Math.Max(0, (int)Math.Round(cue.StartSeconds * SampleRate));
                decodedCues.Add((startSample, samples));
                maxSamples = Math.Max(maxSamples, startSample + samples.Length);
            }

            float[]? origSamples = null;
            if (!string.IsNullOrWhiteSpace(videoPath) && File.Exists(videoPath) && originalAudioVolume > 0.001f)
            {
                origSamples = AudioEffectsService.DecodeFileToMonoFloatSamples(videoPath!, SampleRate);
                maxSamples = Math.Max(maxSamples, origSamples.Length);
            }

            if (maxSamples <= 0)
            {
                maxSamples = SampleRate;
            }

            var mixed = new float[maxSamples];

            if (origSamples is not null)
            {
                var limit = Math.Min(maxSamples, origSamples.Length);
                for (int i = 0; i < limit; i++)
                {
                    mixed[i] += origSamples[i] * originalAudioVolume;
                }
            }

            foreach (var (startSample, samples) in decodedCues)
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    var idx = startSample + i;
                    if (idx < maxSamples)
                    {
                        mixed[idx] += samples[i] * dubVoiceVolume;
                    }
                }
            }

            for (int i = 0; i < mixed.Length; i++)
            {
                mixed[i] = Math.Clamp(mixed[i], -0.98f, 0.98f);
            }

            return AudioEffectsService.EncodeMonoFloatSamples(mixed, SampleRate, outputFormat);
        }, cancellationToken);
    }

    /// <summary>
    /// Recherche ffmpeg.exe sur le PATH système.
    /// </summary>
    public static string? FindFfmpegExecutable()
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>
    /// Remplace la piste audio d'une vidéo via FFmpeg sans ré-encoder le flux vidéo.
    /// </summary>
    public async Task MuxVideoWithAudioAsync(
        string ffmpegPath,
        string inputVideoPath,
        string dubbedAudioPath,
        string outputVideoPath,
        CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = $"-y -i \"{inputVideoPath}\" -i \"{dubbedAudioPath}\" -c:v copy -map 0:v:0 -map 1:a:0 -shortest \"{outputVideoPath}\"",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Impossible de démarrer ffmpeg.");

        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"FFmpeg a échoué (code {process.ExitCode}) : {stderr}");
        }
    }
}
