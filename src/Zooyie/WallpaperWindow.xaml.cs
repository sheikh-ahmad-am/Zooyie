using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Zooyie;

/// <summary>
/// The playback window that lives behind the desktop icons.
/// Video: WPF MediaElement, muted, looped on MediaEnded.
/// GIF: GifBitmapDecoder frames cycled on a DispatcherTimer, each frame
/// shown for its own delay from the GIF metadata.
/// </summary>
public partial class WallpaperWindow : Window
{
    /// <summary>Raised when a video file fails to play, with the reason.</summary>
    public event Action<string>? MediaFailed;

    private DispatcherTimer? _gifTimer;
    private BitmapFrame[] _gifFrames = Array.Empty<BitmapFrame>();
    private int[] _gifDelaysMs = Array.Empty<int>();
    private int _gifIndex;
    private bool _gifPlaying;
    private bool _videoPlaying;

    public WallpaperWindow()
    {
        InitializeComponent();
    }

    public void PlayVideo(string path)
    {
        StopPlayback();
        VideoPlayer.Source = new Uri(path, UriKind.Absolute);
        VideoPlayer.Play();
        _videoPlaying = true;
    }

    /// <summary>E8 — video sound on/off. Muted by default; the toggle lives on the Live Wallpaper tab.</summary>
    public void SetSoundEnabled(bool enabled)
    {
        VideoPlayer.IsMuted = !enabled;
        VideoPlayer.Volume = enabled ? 0.5 : 0;
    }

    public void PlayGif(string path)
    {
        StopPlayback();

        var decoder = new GifBitmapDecoder(
            new Uri(path, UriKind.Absolute),
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        if (decoder.Frames.Count == 0)
        {
            throw new InvalidDataException("No frames in GIF: " + path);
        }

        _gifFrames = decoder.Frames.ToArray();
        _gifDelaysMs = new int[_gifFrames.Length];

        for (int i = 0; i < _gifFrames.Length; i++)
        {
            // Delay is stored in hundredths of a second (/grctlext/Delay).
            // 0 means "no delay given" in many files: fall back to 100 ms.
            int delayCs = 10;
            try
            {
                if (_gifFrames[i].Metadata is BitmapMetadata metadata)
                {
                    object? raw = metadata.GetQuery("/grctlext/Delay");
                    if (raw is ushort delay)
                    {
                        delayCs = delay;
                    }
                }
            }
            catch
            {
                // Keep the default.
            }

            if (delayCs <= 0)
            {
                delayCs = 10;
            }

            _gifDelaysMs[i] = delayCs * 10;
        }

        _gifIndex = 0;
        _gifPlaying = true;
        ShowGifFrame();

        _gifTimer = new DispatcherTimer();
        _gifTimer.Tick += AdvanceGifFrame;
        _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifDelaysMs[0]);
        _gifTimer.Start();
    }

    public void PausePlayback()
    {
        if (_videoPlaying)
        {
            VideoPlayer.Pause();
        }

        _gifTimer?.Stop();
    }

    public void ResumePlayback()
    {
        if (_videoPlaying)
        {
            VideoPlayer.Play();
        }

        if (_gifPlaying)
        {
            _gifTimer?.Start();
        }
    }

    public void StopPlayback()
    {
        _gifTimer?.Stop();
        _gifTimer = null;
        _gifPlaying = false;
        _videoPlaying = false;

        try
        {
            VideoPlayer.Stop();
        }
        catch
        {
            // Already stopped.
        }

        VideoPlayer.Source = null;
        GifImage.Source = null;
    }

    private void ShowGifFrame()
    {
        GifImage.Source = _gifFrames[_gifIndex];
    }

    private void AdvanceGifFrame(object? sender, EventArgs e)
    {
        _gifIndex = (_gifIndex + 1) % _gifFrames.Length;
        ShowGifFrame();

        if (_gifTimer != null)
        {
            _gifTimer.Interval = TimeSpan.FromMilliseconds(_gifDelaysMs[_gifIndex]);
        }
    }

    private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        // Loop the video forever.
        VideoPlayer.Position = TimeSpan.Zero;
        VideoPlayer.Play();
    }

    private void VideoPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        MediaFailed?.Invoke(e.ErrorException?.Message ?? "Video failed to play.");
    }
}
