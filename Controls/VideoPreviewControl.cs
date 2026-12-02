using System.Windows.Forms.Integration;

namespace FishAudioStudio.Controls;

/// <summary>
/// Contrôle WinForms hébergeant un MediaElement WPF pour prévisualiser une vidéo et capturer son timecode.
/// </summary>
public sealed class VideoPreviewControl : UserControl
{
    private readonly ElementHost _host;
    private readonly System.Windows.Controls.MediaElement _mediaElement;

    public event EventHandler? MediaEnded;

    public VideoPreviewControl()
    {
        BackColor = Color.FromArgb(11, 15, 26);

        _mediaElement = new System.Windows.Controls.MediaElement
        {
            LoadedBehavior = System.Windows.Controls.MediaState.Manual,
            UnloadedBehavior = System.Windows.Controls.MediaState.Stop,
            ScrubbingEnabled = true,
            Stretch = System.Windows.Media.Stretch.Uniform
        };
        _mediaElement.MediaEnded += (_, _) => MediaEnded?.Invoke(this, EventArgs.Empty);

        _host = new ElementHost
        {
            Dock = DockStyle.Fill,
            Child = _mediaElement,
            BackColor = Color.FromArgb(11, 15, 26)
        };

        Controls.Add(_host);
    }

    public bool HasMedia => _mediaElement.Source is not null;

    public double PositionSeconds => _mediaElement.Position.TotalSeconds;

    public double DurationSeconds => _mediaElement.NaturalDuration.HasTimeSpan
        ? _mediaElement.NaturalDuration.TimeSpan.TotalSeconds
        : 0.0;

    public bool IsMuted
    {
        get => _mediaElement.IsMuted;
        set => _mediaElement.IsMuted = value;
    }

    public void LoadVideo(string filePath)
    {
        _mediaElement.Stop();
        _mediaElement.Source = new Uri(filePath, UriKind.Absolute);
        _mediaElement.Position = TimeSpan.Zero;
        _mediaElement.Play();
        _mediaElement.Pause();
    }

    public void Play() => _mediaElement.Play();

    public void Pause() => _mediaElement.Pause();

    public void Stop()
    {
        _mediaElement.Stop();
        _mediaElement.Position = TimeSpan.Zero;
    }

    public void Seek(double seconds)
    {
        _mediaElement.Position = TimeSpan.FromSeconds(Math.Max(0, seconds));
    }
}
