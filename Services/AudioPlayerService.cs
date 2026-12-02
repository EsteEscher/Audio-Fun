using NAudio.Wave;

namespace FishAudioStudio.Services;

/// <summary>
/// Lecteur audio intégré basé sur NAudio pour lire des flux WAV ou MP3 en mémoire.
/// </summary>
public sealed class AudioPlayerService : IDisposable
{
    private WaveOutEvent? _outputDevice;
    private WaveStream? _audioStream;
    private MemoryStream? _memoryStream;

    public event EventHandler? PlaybackStopped;

    public PlaybackState State => _outputDevice?.PlaybackState ?? PlaybackState.Stopped;

    public TimeSpan CurrentTime => _audioStream?.CurrentTime ?? TimeSpan.Zero;

    public TimeSpan TotalTime => _audioStream?.TotalTime ?? TimeSpan.Zero;

    public void Play(byte[] audioBytes, string format)
    {
        ArgumentNullException.ThrowIfNull(audioBytes);
        Stop();

        var sanitized = WavHeaderSanitizer.SanitizeIfNeeded(audioBytes);
        _memoryStream = new MemoryStream(sanitized, writable: false);
        bool isWav = WavHeaderSanitizer.IsWav(sanitized) ||
                     (!string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase) && sanitized.Length >= 44);
        _audioStream = isWav
            ? new WaveFileReader(_memoryStream)
            : new Mp3FileReader(_memoryStream);

        _outputDevice = new WaveOutEvent();
        _outputDevice.PlaybackStopped += OnDevicePlaybackStopped;
        _outputDevice.Init(_audioStream);
        _outputDevice.Play();
    }

    public void PauseOrResume()
    {
        if (_outputDevice is null)
        {
            return;
        }

        if (_outputDevice.PlaybackState == PlaybackState.Playing)
        {
            _outputDevice.Pause();
        }
        else if (_outputDevice.PlaybackState == PlaybackState.Paused)
        {
            _outputDevice.Play();
        }
    }

    public void Stop()
    {
        if (_outputDevice is not null)
        {
            _outputDevice.PlaybackStopped -= OnDevicePlaybackStopped;
            _outputDevice.Stop();
            _outputDevice.Dispose();
            _outputDevice = null;
        }

        _audioStream?.Dispose();
        _audioStream = null;

        _memoryStream?.Dispose();
        _memoryStream = null;
    }

    private void OnDevicePlaybackStopped(object? sender, StoppedEventArgs e)
    {
        PlaybackStopped?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        Stop();
    }
}
