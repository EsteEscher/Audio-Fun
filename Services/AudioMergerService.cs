using NAudio.MediaFoundation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace FishAudioStudio.Services;

/// <summary>
/// Représente un segment audio généré et la pause qui le suit.
/// </summary>
public sealed record AudioSegment(byte[] AudioBytes, string Format, int SilenceAfterMs);

/// <summary>
/// Service de fusion audio basé sur NAudio permettant de concaténer plusieurs segments
/// et des silences calibrés en un fichier WAV ou MP3 unique.
/// </summary>
public sealed class AudioMergerService
{
    private const int TargetSampleRate = 44100;
    private const int TargetChannels = 1;

    private static readonly WaveFormat TargetFloatFormat =
        WaveFormat.CreateIeeeFloatWaveFormat(TargetSampleRate, TargetChannels);

    /// <summary>
    /// Fusionne séquentiellement les segments audio et leurs silences en un flux WAV ou MP3.
    /// </summary>
    public async Task<byte[]> MergeSegmentsAsync(
        IReadOnlyList<AudioSegment> segments,
        string outputFormat = "wav",
        CancellationToken cancellationToken = default)
    {
        if (segments is null || segments.Count == 0)
        {
            throw new ArgumentException("Aucun segment audio à fusionner.", nameof(segments));
        }

        return await Task.Run(() => MergeInternal(segments, outputFormat, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    private static byte[] MergeInternal(
        IReadOnlyList<AudioSegment> segments,
        string outputFormat,
        CancellationToken cancellationToken)
    {
        var disposables = new List<IDisposable>();

        try
        {
            var providers = new List<ISampleProvider>();

            foreach (var segment in segments)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (segment.AudioBytes.Length > 0)
                {
                    var sanitized = WavHeaderSanitizer.SanitizeIfNeeded(segment.AudioBytes);
                    var memoryStream = new MemoryStream(sanitized, writable: false);
                    disposables.Add(memoryStream);

                    bool isWav = WavHeaderSanitizer.IsWav(sanitized) ||
                                 !string.Equals(segment.Format, "mp3", StringComparison.OrdinalIgnoreCase);
                    WaveStream reader = isWav
                        ? new WaveFileReader(memoryStream)
                        : new Mp3FileReader(memoryStream);

                    disposables.Add(reader);
                    providers.Add(NormalizeProvider(reader.ToSampleProvider()));
                }

                if (segment.SilenceAfterMs > 0)
                {
                    providers.Add(new SilenceSampleProvider(TargetFloatFormat, segment.SilenceAfterMs));
                }
            }

            if (providers.Count == 0)
            {
                throw new InvalidOperationException("Les segments fournis ne contiennent aucune donnée audio.");
            }

            var concatenated = new ConcatenatingSampleProvider(providers);
            var wave16 = new SampleToWaveProvider16(concatenated);

            using var wavStream = new MemoryStream();
            WaveFileWriter.WriteWavFileToStream(wavStream, wave16);

            if (!string.Equals(outputFormat, "mp3", StringComparison.OrdinalIgnoreCase))
            {
                return wavStream.ToArray();
            }

            wavStream.Position = 0;
            return EncodeWavStreamToMp3(wavStream);
        }
        finally
        {
            foreach (var item in disposables)
            {
                item.Dispose();
            }
        }
    }

    private static ISampleProvider NormalizeProvider(ISampleProvider source)
    {
        ISampleProvider current = source;

        if (current.WaveFormat.Channels == 2 && TargetChannels == 1)
        {
            current = new StereoToMonoSampleProvider(current);
        }
        else if (current.WaveFormat.Channels == 1 && TargetChannels == 2)
        {
            current = new MonoToStereoSampleProvider(current);
        }

        if (current.WaveFormat.SampleRate != TargetSampleRate)
        {
            current = new WdlResamplingSampleProvider(current, TargetSampleRate);
        }

        return current;
    }

    private static byte[] EncodeWavStreamToMp3(Stream wavStream)
    {
        MediaFoundationApi.Startup();
        var tempMp3Path = Path.Combine(Path.GetTempPath(), $"fish_merge_{Guid.NewGuid():N}.mp3");

        try
        {
            using (var reader = new WaveFileReader(wavStream))
            {
                MediaFoundationEncoder.EncodeToMp3(reader, tempMp3Path, 192000);
            }

            return File.ReadAllBytes(tempMp3Path);
        }
        finally
        {
            if (File.Exists(tempMp3Path))
            {
                File.Delete(tempMp3Path);
            }
        }
    }

    /// <summary>
    /// Fournisseur d'échantillons silencieux de durée exacte en millisecondes.
    /// </summary>
    private sealed class SilenceSampleProvider : ISampleProvider
    {
        private long _remainingSamples;

        public SilenceSampleProvider(WaveFormat waveFormat, int durationMs)
        {
            WaveFormat = waveFormat;
            _remainingSamples = (long)((waveFormat.SampleRate * (double)durationMs / 1000.0) * waveFormat.Channels);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            if (_remainingSamples <= 0)
            {
                return 0;
            }

            var samplesToWrite = (int)Math.Min(count, _remainingSamples);
            Array.Clear(buffer, offset, samplesToWrite);
            _remainingSamples -= samplesToWrite;
            return samplesToWrite;
        }
    }
}
