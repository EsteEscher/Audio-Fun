using FishAudioStudio.Models;
using NAudio.MediaFoundation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace FishAudioStudio.Services;

/// <summary>
/// Services complets de traitement audio DSP (découpe longs textes, trim silence, vitesse, EQ 3 bandes,
/// compresseur broadcast, réverbération room, mixage BGM, normalisation) via NAudio.
/// </summary>
public sealed class AudioEffectsService
{
    public const int DefaultSampleRate = 44100;
    private const int TargetChannels = 1;

    /// <summary>
    /// Découpe un texte long en segments respectant la limite maximale par appel TTS sans couper les phrases.
    /// </summary>
    public static List<string> SplitLongText(string text, int maxChunkLength = 400)
    {
        var clean = text.Trim();
        if (clean.Length <= maxChunkLength)
        {
            return new List<string> { clean };
        }

        var sentences = System.Text.RegularExpressions.Regex
            .Split(clean, @"(?<=[.!?\n])\s+")
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        var chunks = new List<string>();
        var current = string.Empty;

        foreach (var sentence in sentences)
        {
            var candidate = string.IsNullOrEmpty(current) ? sentence : $"{current} {sentence}";
            if (candidate.Length <= maxChunkLength)
            {
                current = candidate;
                continue;
            }

            if (!string.IsNullOrEmpty(current))
            {
                chunks.Add(current);
                current = string.Empty;
            }

            if (sentence.Length <= maxChunkLength)
            {
                current = sentence;
                continue;
            }

            foreach (var word in sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var wordCandidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
                if (wordCandidate.Length <= maxChunkLength)
                {
                    current = wordCandidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current))
                    {
                        chunks.Add(current);
                    }
                    current = word;
                }
            }
        }

        if (!string.IsNullOrEmpty(current))
        {
            chunks.Add(current);
        }

        return chunks.Count > 0 ? chunks : new List<string> { clean };
    }

    /// <summary>
    /// Normalise les crêtes d'un flux audio WAV/MP3 à -1 dB (0.891) et/ou le mixe avec une musique de fond.
    /// </summary>
    public Task<byte[]> ProcessAudioAsync(
        byte[] voiceBytes,
        string voiceFormat,
        bool normalize,
        string? bgmFilePath = null,
        float bgmVolume = 0.18f,
        string outputFormat = "wav",
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var voiceSamples = DecodeToMonoFloatSamples(voiceBytes, voiceFormat, out var sampleRate);
            if (normalize)
            {
                NormalizeInPlace(voiceSamples, 0.891f);
            }

            if (!string.IsNullOrWhiteSpace(bgmFilePath) && File.Exists(bgmFilePath) && bgmVolume > 0.001f)
            {
                MixBackgroundMusicInPlace(voiceSamples, sampleRate, bgmFilePath, bgmVolume);
            }

            return EncodeMonoFloatSamples(voiceSamples, sampleRate, outputFormat);
        }, cancellationToken);
    }

    /// <summary>
    /// Applique la chaîne complète de mastering DSP du Laboratoire Audio.
    /// </summary>
    public Task<(byte[] OutputBytes, float[] ProcessedSamples)> ApplyMasteringAsync(
        float[] sourceSamples,
        int sampleRate,
        DspSettings settings,
        string outputFormat = "wav",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceSamples);
        ArgumentNullException.ThrowIfNull(settings);

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var working = (float[])sourceSamples.Clone();

            if (settings.TrimSilence)
            {
                working = TrimSilence(working, sampleRate, 0.01f);
            }

            if (Math.Abs(settings.Speed - 1.0f) > 0.01f)
            {
                working = ResampleSpeed(working, Math.Clamp(settings.Speed, 0.5f, 2.0f));
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (Math.Abs(settings.BassDb) > 0.1f || Math.Abs(settings.MidDb) > 0.1f || Math.Abs(settings.TrebleDb) > 0.1f)
            {
                Apply3BandEqInPlace(working, sampleRate, settings.BassDb, settings.MidDb, settings.TrebleDb);
            }

            if (settings.UseCompressor)
            {
                ApplyCompressorInPlace(working, sampleRate);
            }

            if (settings.ReverbMix > 0.005f)
            {
                working = ApplySchroederReverb(working, sampleRate, Math.Clamp(settings.ReverbMix, 0f, 0.65f));
            }

            if (!string.IsNullOrWhiteSpace(settings.BgmFilePath) && File.Exists(settings.BgmFilePath) && settings.BgmVolume > 0.001f)
            {
                MixBackgroundMusicInPlace(working, sampleRate, settings.BgmFilePath, settings.BgmVolume);
            }

            if (settings.Normalize)
            {
                NormalizeInPlace(working, 0.891f);
            }
            else
            {
                for (int i = 0; i < working.Length; i++)
                {
                    working[i] = Math.Clamp(working[i], -0.99f, 0.99f);
                }
            }

            var bytes = EncodeMonoFloatSamples(working, sampleRate, outputFormat);
            return (bytes, working);
        }, cancellationToken);
    }

    public static float[] DecodeToMonoFloatSamples(byte[] bytes, string format, out int sampleRate)
    {
        var sanitized = WavHeaderSanitizer.SanitizeIfNeeded(bytes);
        using var ms = new MemoryStream(sanitized, writable: false);
        bool isWav = WavHeaderSanitizer.IsWav(sanitized) ||
                     !string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase);
        using WaveStream reader = isWav
            ? new WaveFileReader(ms)
            : new Mp3FileReader(ms);

        return ReadAllMonoSamples(reader.ToSampleProvider(), out sampleRate);
    }

    public static float[] DecodeFileToMonoFloatSamples(string filePath, int targetRate = DefaultSampleRate)
    {
        MediaFoundationApi.Startup();
        using var reader = new MediaFoundationReader(filePath);
        ISampleProvider provider = reader.ToSampleProvider();
        if (provider.WaveFormat.Channels == 2)
        {
            provider = new StereoToMonoSampleProvider(provider);
        }
        if (provider.WaveFormat.SampleRate != targetRate)
        {
            provider = new WdlResamplingSampleProvider(provider, targetRate);
        }
        return ReadAllMonoSamples(provider, out _);
    }

    internal static byte[] EncodeMonoFloatSamples(float[] samples, int sampleRate, string outputFormat)
    {
        var provider = new FloatArraySampleProvider(samples, WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, TargetChannels));
        var wave16 = new SampleToWaveProvider16(provider);

        using var wavStream = new MemoryStream();
        WaveFileWriter.WriteWavFileToStream(wavStream, wave16);

        if (!string.Equals(outputFormat, "mp3", StringComparison.OrdinalIgnoreCase))
        {
            return wavStream.ToArray();
        }

        MediaFoundationApi.Startup();
        var tempMp3 = Path.Combine(Path.GetTempPath(), $"fish_fx_{Guid.NewGuid():N}.mp3");
        try
        {
            wavStream.Position = 0;
            using (var reader = new WaveFileReader(wavStream))
            {
                MediaFoundationEncoder.EncodeToMp3(reader, tempMp3, 192000);
            }
            return File.ReadAllBytes(tempMp3);
        }
        finally
        {
            if (File.Exists(tempMp3))
            {
                File.Delete(tempMp3);
            }
        }
    }

    internal static void NormalizeInPlace(float[] samples, float targetPeak = 0.891f)
    {
        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            var abs = Math.Abs(samples[i]);
            if (abs > peak) peak = abs;
        }

        if (peak > 0.0001f)
        {
            var gain = targetPeak / peak;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = Math.Clamp(samples[i] * gain, -1f, 1f);
            }
        }
    }

    private static void MixBackgroundMusicInPlace(float[] voiceSamples, int sampleRate, string bgmFilePath, float bgmVolume)
    {
        var bgmSamples = DecodeFileToMonoFloatSamples(bgmFilePath, sampleRate);
        if (bgmSamples.Length == 0) return;

        var fadeSamples = Math.Min(voiceSamples.Length / 4, sampleRate);
        for (int i = 0; i < voiceSamples.Length; i++)
        {
            var bgmSample = bgmSamples[i % bgmSamples.Length] * bgmVolume;
            if (fadeSamples > 0)
            {
                if (i < fadeSamples)
                {
                    bgmSample *= i / (float)fadeSamples;
                }
                else if (i > voiceSamples.Length - fadeSamples)
                {
                    bgmSample *= (voiceSamples.Length - i) / (float)fadeSamples;
                }
            }

            voiceSamples[i] = Math.Clamp(voiceSamples[i] + bgmSample, -0.99f, 0.99f);
        }
    }

    private static float[] TrimSilence(float[] samples, int sampleRate, float threshold)
    {
        if (samples.Length == 0) return samples;

        int start = 0;
        int end = samples.Length - 1;
        while (start < end && Math.Abs(samples[start]) < threshold) start++;
        while (end > start && Math.Abs(samples[end]) < threshold) end--;

        var pad = (int)(sampleRate * 0.04);
        start = Math.Max(0, start - pad);
        end = Math.Min(samples.Length - 1, end + pad);

        var len = Math.Max(1, end - start + 1);
        var trimmed = new float[len];
        Array.Copy(samples, start, trimmed, 0, len);
        return trimmed;
    }

    private static float[] ResampleSpeed(float[] samples, float speed)
    {
        if (samples.Length < 2) return samples;
        var outLen = Math.Max(1, (int)Math.Floor(samples.Length / speed));
        var output = new float[outLen];
        for (int i = 0; i < outLen; i++)
        {
            double srcPos = i * speed;
            int idx = (int)srcPos;
            double frac = srcPos - idx;
            float s0 = samples[Math.Min(idx, samples.Length - 1)];
            float s1 = samples[Math.Min(idx + 1, samples.Length - 1)];
            output[i] = (float)(s0 + (s1 - s0) * frac);
        }
        return output;
    }

    private static void Apply3BandEqInPlace(float[] samples, int sampleRate, float bassDb, float midDb, float trebleDb)
    {
        if (Math.Abs(bassDb) > 0.1f)
        {
            var bass = BiquadFilter.LowShelf(sampleRate, 120.0, 0.707, bassDb);
            bass.ProcessInPlace(samples);
        }
        if (Math.Abs(midDb) > 0.1f)
        {
            var mid = BiquadFilter.PeakingEq(sampleRate, 1200.0, 1.0, midDb);
            mid.ProcessInPlace(samples);
        }
        if (Math.Abs(trebleDb) > 0.1f)
        {
            var treble = BiquadFilter.HighShelf(sampleRate, 6000.0, 0.707, trebleDb);
            treble.ProcessInPlace(samples);
        }
    }

    private static void ApplyCompressorInPlace(float[] samples, int sampleRate)
    {
        const float thresholdLinear = 0.12589f; // -18 dB
        const float ratio = 4.0f;
        float attackCoeff = MathF.Exp(-1f / (0.005f * sampleRate));
        float releaseCoeff = MathF.Exp(-1f / (0.15f * sampleRate));

        float env = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float abs = Math.Abs(samples[i]);
            env = abs > env
                ? attackCoeff * env + (1f - attackCoeff) * abs
                : releaseCoeff * env + (1f - releaseCoeff) * abs;

            if (env > thresholdLinear)
            {
                float overDb = 20f * MathF.Log10(env / thresholdLinear);
                float compressedDb = overDb / ratio;
                float gain = MathF.Pow(10f, (compressedDb - overDb) / 20f);
                samples[i] *= gain;
            }
        }
    }

    private static float[] ApplySchroederReverb(float[] input, int sampleRate, float wetMix)
    {
        int tailSamples = (int)(sampleRate * 0.55);
        var padded = new float[input.Length + tailSamples];
        Array.Copy(input, padded, input.Length);

        float scale = sampleRate / 44100f;
        int[] combDelays = { (int)(1557 * scale), (int)(1617 * scale), (int)(1491 * scale), (int)(1422 * scale) };
        float[] combGains = { 0.805f, 0.827f, 0.783f, 0.764f };

        var wet = new float[padded.Length];
        for (int c = 0; c < combDelays.Length; c++)
        {
            var buf = new float[Math.Max(1, combDelays[c])];
            int pos = 0;
            float g = combGains[c];
            for (int i = 0; i < padded.Length; i++)
            {
                float delayed = buf[pos];
                buf[pos] = padded[i] + delayed * g;
                wet[i] += delayed * 0.25f;
                pos = (pos + 1) % buf.Length;
            }
        }

        // Deux filtres all-pass en série
        int[] allpassDelays = { (int)(225 * scale), (int)(556 * scale) };
        foreach (var delay in allpassDelays)
        {
            var buf = new float[Math.Max(1, delay)];
            int pos = 0;
            const float g = 0.5f;
            for (int i = 0; i < wet.Length; i++)
            {
                float delayed = buf[pos];
                float x = wet[i];
                float y = -g * x + delayed;
                buf[pos] = x + delayed * g;
                wet[i] = y;
                pos = (pos + 1) % buf.Length;
            }
        }

        float dryMix = 1f - wetMix * 0.45f;
        var output = new float[padded.Length];
        for (int i = 0; i < padded.Length; i++)
        {
            output[i] = Math.Clamp(padded[i] * dryMix + wet[i] * wetMix, -0.99f, 0.99f);
        }
        return output;
    }

    private static float[] ReadAllMonoSamples(ISampleProvider provider, out int sampleRate)
    {
        ISampleProvider current = provider;
        if (current.WaveFormat.Channels == 2)
        {
            current = new StereoToMonoSampleProvider(current);
        }
        if (current.WaveFormat.SampleRate != DefaultSampleRate)
        {
            current = new WdlResamplingSampleProvider(current, DefaultSampleRate);
        }

        sampleRate = current.WaveFormat.SampleRate;
        var list = new List<float>(sampleRate * 4);
        var buffer = new float[sampleRate];
        int read;
        while ((read = current.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                list.Add(buffer[i]);
            }
        }
        return list.ToArray();
    }

    private sealed class FloatArraySampleProvider : ISampleProvider
    {
        private readonly float[] _samples;
        private int _position;

        public FloatArraySampleProvider(float[] samples, WaveFormat waveFormat)
        {
            _samples = samples;
            WaveFormat = waveFormat;
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            var remaining = _samples.Length - _position;
            if (remaining <= 0) return 0;

            var toCopy = Math.Min(count, remaining);
            Array.Copy(_samples, _position, buffer, offset, toCopy);
            _position += toCopy;
            return toCopy;
        }
    }

    /// <summary>
    /// Filtre Biquad (Audio EQ Cookbook) pour égaliseur 3 bandes.
    /// </summary>
    private sealed class BiquadFilter
    {
        private readonly double _b0, _b1, _b2, _a1, _a2;
        private double _z1, _z2;

        private BiquadFilter(double b0, double b1, double b2, double a0, double a1, double a2)
        {
            _b0 = b0 / a0;
            _b1 = b1 / a0;
            _b2 = b2 / a0;
            _a1 = a1 / a0;
            _a2 = a2 / a0;
        }

        public static BiquadFilter LowShelf(double sampleRate, double freq, double q, double gainDb)
        {
            double a = Math.Pow(10, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / sampleRate;
            double cosW0 = Math.Cos(w0);
            double alpha = Math.Sin(w0) / (2.0 * q);
            double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;

            return new BiquadFilter(
                b0: a * ((a + 1) - (a - 1) * cosW0 + twoSqrtAAlpha),
                b1: 2 * a * ((a - 1) - (a + 1) * cosW0),
                b2: a * ((a + 1) - (a - 1) * cosW0 - twoSqrtAAlpha),
                a0: (a + 1) + (a - 1) * cosW0 + twoSqrtAAlpha,
                a1: -2 * ((a - 1) + (a + 1) * cosW0),
                a2: (a + 1) + (a - 1) * cosW0 - twoSqrtAAlpha);
        }

        public static BiquadFilter HighShelf(double sampleRate, double freq, double q, double gainDb)
        {
            double a = Math.Pow(10, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / sampleRate;
            double cosW0 = Math.Cos(w0);
            double alpha = Math.Sin(w0) / (2.0 * q);
            double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;

            return new BiquadFilter(
                b0: a * ((a + 1) + (a - 1) * cosW0 + twoSqrtAAlpha),
                b1: -2 * a * ((a - 1) + (a + 1) * cosW0),
                b2: a * ((a + 1) + (a - 1) * cosW0 - twoSqrtAAlpha),
                a0: (a + 1) - (a - 1) * cosW0 + twoSqrtAAlpha,
                a1: 2 * ((a - 1) - (a + 1) * cosW0),
                a2: (a + 1) - (a - 1) * cosW0 - twoSqrtAAlpha);
        }

        public static BiquadFilter PeakingEq(double sampleRate, double freq, double q, double gainDb)
        {
            double a = Math.Pow(10, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * freq / sampleRate;
            double cosW0 = Math.Cos(w0);
            double alpha = Math.Sin(w0) / (2.0 * q);

            return new BiquadFilter(
                b0: 1 + alpha * a,
                b1: -2 * cosW0,
                b2: 1 - alpha * a,
                a0: 1 + alpha / a,
                a1: -2 * cosW0,
                a2: 1 - alpha / a);
        }

        public void ProcessInPlace(float[] samples)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                double x = samples[i];
                double y = _b0 * x + _z1;
                _z1 = _b1 * x - _a1 * y + _z2;
                _z2 = _b2 * x - _a2 * y;
                samples[i] = (float)y;
            }
        }
    }
}
