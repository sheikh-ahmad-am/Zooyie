using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace Zooyie.Services;

/// <summary>
/// The Live Ticker feed. Lines come from Data/ticker-feed.json next to the
/// EXE, so the user can point it at real data later by editing that file
/// (or replacing it with a generated one). V1 ships with placeholder lines.
/// </summary>
public class TickerService
{
    private readonly DispatcherTimer _timer;
    private List<string> _lines = new() { "Welcome to Zooyie." };
    private int _index;

    public event Action<string>? LineChanged;

    public string CurrentLine { get; private set; } = string.Empty;

    public int RefreshSeconds { get; private set; } = 8;

    public TickerService()
    {
        _timer = new DispatcherTimer();
        _timer.Tick += (_, _) => Advance();
        LoadFeed();
    }

    public void Start()
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(2, RefreshSeconds));
        Advance();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    public void Reload()
    {
        LoadFeed();
        _index = 0;
        Advance();
    }

    private void LoadFeed()
    {
        try
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "ticker-feed.json");
            if (!File.Exists(path))
            {
                return;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("refreshSeconds", out var refresh))
            {
                RefreshSeconds = Math.Max(2, refresh.GetInt32());
            }

            if (doc.RootElement.TryGetProperty("lines", out var lines))
            {
                var list = lines.EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .Select(s => s!)
                    .ToList();
                if (list.Count > 0)
                {
                    _lines = list;
                }
            }
        }
        catch
        {
            // Bad feed file: keep the lines we already have.
        }
    }

    private void Advance()
    {
        if (_lines.Count == 0)
        {
            return;
        }

        CurrentLine = _lines[_index % _lines.Count];
        _index++;
        LineChanged?.Invoke(CurrentLine);
    }
}
