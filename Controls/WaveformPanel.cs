namespace FishAudioStudio.Controls;

/// <summary>
/// Panneau WinForms à double tampon affichant la forme d'onde d'un signal audio.
/// </summary>
public sealed class WaveformPanel : Panel
{
    private float[] _samples = Array.Empty<float>();
    private Color _waveColor = Color.FromArgb(79, 70, 229);
    private Color _centerLineColor = Color.FromArgb(203, 213, 225);

    public WaveformPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(250, 250, 248);
        BorderStyle = BorderStyle.FixedSingle;
    }

    public void SetSamples(float[]? samples)
    {
        _samples = samples ?? Array.Empty<float>();
        Invalidate();
    }

    public void SetTheme(bool darkMode)
    {
        if (darkMode)
        {
            BackColor = Color.FromArgb(16, 23, 38);
            _waveColor = Color.FromArgb(129, 140, 248);
            _centerLineColor = Color.FromArgb(51, 65, 85);
        }
        else
        {
            BackColor = Color.FromArgb(250, 250, 248);
            _waveColor = Color.FromArgb(79, 70, 229);
            _centerLineColor = Color.FromArgb(203, 213, 225);
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        if (w <= 0 || h <= 0) return;

        float midY = h / 2f;
        using (var centerPen = new Pen(_centerLineColor, 1f))
        {
            g.DrawLine(centerPen, 0, midY, w, midY);
        }

        if (_samples.Length == 0)
        {
            using var brush = new SolidBrush(ForeColor);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Aucune piste chargée dans le Lab Audio", Font, brush, ClientRectangle, sf);
            return;
        }

        int step = Math.Max(1, _samples.Length / w);
        using var waveBrush = new SolidBrush(_waveColor);

        for (int x = 0; x < w; x++)
        {
            int start = x * step;
            if (start >= _samples.Length) break;

            float min = 1f;
            float max = -1f;
            int end = Math.Min(_samples.Length, start + step);
            for (int j = start; j < end; j++)
            {
                float v = _samples[j];
                if (v < min) min = v;
                if (v > max) max = v;
            }

            float topY = (1f - max) * midY;
            float bottomY = (1f - min) * midY;
            float barH = Math.Max(2f, bottomY - topY);
            g.FillRectangle(waveBrush, x, topY, 1f, barH);
        }
    }
}
