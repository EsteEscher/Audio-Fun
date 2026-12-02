using NAudio.MediaFoundation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace FishAudioStudio.Services;

/// <summary>
/// Services utilitaires de traitement audio (normalisation, découpe de longs textes, mixage BGM) via NAudio.
/// </summary>
public sealed class AudioEffectsService
{
    private const int TargetSampleRate = 44100;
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
                var bgmSamples = DecodeFileToMonoFloatSamples(bgmFilePath, sampleRate);
                if (bgmSamples.Length > 0)
                {
                    var fadeSamples = Math.Min(voiceSamples.Length / 4, sampleRate); // fade <= 1s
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

                        var mixed = voiceSamples[i] + bgmSample;
                        voiceSamples[i] = Math.Clamp(mixed, -0.99f, 0.99f);
                    }
                }
            }

            return EncodeMonoFloatSamples(voiceSamples, sampleRate, outputFormat);
        }, cancellationToken);
    }

    internal static float[] DecodeToMonoFloatSamples(byte[] bytes, string format, out int sampleRate)
    {
        using var ms = new MemoryStream(bytes, writable: false);
        using WaveStream reader = string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase)
            ? new Mp3FileReader(ms)
            : new WaveFileReader(ms);

        return ReadAllMonoSamples(reader.ToSampleProvider(), out sampleRate);
    }

    internal static float[] DecodeFileToMonoFloatSamples(string filePath, int targetRate)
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

    private static float[] ReadAllMonoSamples(ISampleProvider provider, out int sampleRate)
    {
        ISampleProvider current = provider;
        if (current.WaveFormat.Channels == 2)
        {
            current = new StereoToMonoSampleProvider(current);
        }
        if (current.WaveFormat.SampleRate != TargetSampleRate)
        {
            current = new WdlResamplingSampleProvider(current, TargetSampleRate);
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
}
