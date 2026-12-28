using System.ComponentModel;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Zooyie.Models;
using Zooyie.Services;
using Zooyie.ViewModels;

namespace Zooyie;

/// <summary>
/// E5 — desktop widgets as an overlay: clock/date, weather (open-meteo,
/// no key), CPU/RAM/network, the ticker's current line, and a notes box.
/// Borderless, topmost, draggable; its position is remembered in settings.
/// Weather is best effort: no network or a bad city just shows "unavailable".
/// </summary>
public partial class WidgetsWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly ZooyieSettings _settings;
    private readonly TickerService _tickerService;
    private readonly DispatcherTimer _timer;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private int _weatherCountdownSeconds = 0;

    // CPU sampling (GetSystemTimes).
    private long _prevIdle;
    private long _prevKernel;
    private long _prevUser;
    private bool _haveCpuSample;

    // Network sampling (per-second byte deltas).
    private long _prevBytesReceived;
    private long _prevBytesSent;
    private bool _haveNetSample;

    public WidgetsWindow(MainViewModel viewModel, ZooyieSettings settings, TickerService tickerService)
    {
        _viewModel = viewModel;
        _settings = settings;
        _tickerService = tickerService;
        DataContext = viewModel;
        InitializeComponent();

        if (settings.HasWidgetsPosition)
        {
            Left = settings.WidgetsLeft;
            Top = settings.WidgetsTop;
        }
        else
        {
            Left = SystemParameters.PrimaryScreenWidth - Width - 24;
            Top = 56;
        }

        NotesBox.Text = settings.WidgetNote ?? string.Empty;

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += (_, _) => SavePosition();

        _tickerService.LineChanged += _ => UpdateTickerLine();
        _viewModel.PropertyChanged += OnViewModelChanged;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();
        _ = RefreshWeatherAsync();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.TickerCurrentLine))
        {
            UpdateTickerLine();
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove can throw if the mouse is released oddly; ignore it.
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        SaveNotes();
        _viewModel.WidgetsEnabled = false;
    }

    private void NotesBox_LostFocus(object sender, RoutedEventArgs e)
    {
        SaveNotes();
    }

    private void SaveNotes()
    {
        if (_settings.WidgetNote != NotesBox.Text)
        {
            _settings.WidgetNote = NotesBox.Text;
            SettingsStore.Save(_settings);
        }
    }

    private void SavePosition()
    {
        _settings.WidgetsLeft = Left;
        _settings.WidgetsTop = Top;
        SettingsStore.Save(_settings);
    }

    private void Tick()
    {
        ClockText.Text = DateTime.Now.ToString("HH:mm");
        DateText.Text = DateTime.Now.ToString("dddd, d MMMM yyyy");
        UpdateSystemText();
        UpdateTickerLine();

        _weatherCountdownSeconds--;
        if (_weatherCountdownSeconds <= 0)
        {
            _weatherCountdownSeconds = 1800; // every 30 minutes
            _ = RefreshWeatherAsync();
        }
    }

    private void UpdateTickerLine()
    {
        TickerTextBlock.Text = string.IsNullOrWhiteSpace(_tickerService.CurrentLine)
            ? string.Empty
            : "♪ " + _tickerService.CurrentLine;
    }

    private void UpdateSystemText()
    {
        string cpu = CpuPercent();
        string ram = RamPercent();
        string net = NetRates();
        SystemText.Text = $"CPU {cpu} · RAM {ram} · {net}";
    }

    private string CpuPercent()
    {
        try
        {
            if (!GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user))
            {
                return "—";
            }

            long idleTicks = FileTimeToLong(idle);
            long kernelTicks = FileTimeToLong(kernel);
            long userTicks = FileTimeToLong(user);

            if (!_haveCpuSample)
            {
                _prevIdle = idleTicks;
                _prevKernel = kernelTicks;
                _prevUser = userTicks;
                _haveCpuSample = true;
                return "—";
            }

            long idleDelta = idleTicks - _prevIdle;
            long totalDelta = (kernelTicks + userTicks) - (_prevKernel + _prevUser);
            _prevIdle = idleTicks;
            _prevKernel = kernelTicks;
            _prevUser = userTicks;

            if (totalDelta <= 0)
            {
                return "0%";
            }

            double usage = 100.0 * (1.0 - (double)idleDelta / totalDelta);
            return $"{Math.Clamp(usage, 0, 100):F0}%";
        }
        catch
        {
            return "—";
        }
    }

    private static string RamPercent()
    {
        try
        {
            var status = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (!GlobalMemoryStatusEx(ref status))
            {
                return "—";
            }

            return $"{status.dwMemoryLoad}%";
        }
        catch
        {
            return "—";
        }
    }

    private string NetRates()
    {
        try
        {
            long received = 0;
            long sent = 0;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                var stats = nic.GetIPv4Statistics();
                received += stats.BytesReceived;
                sent += stats.BytesSent;
            }

            if (!_haveNetSample)
            {
                _prevBytesReceived = received;
                _prevBytesSent = sent;
                _haveNetSample = true;
                return "↓ — · ↑ —";
            }

            long down = received - _prevBytesReceived;
            long up = sent - _prevBytesSent;
            _prevBytesReceived = received;
            _prevBytesSent = sent;
            return $"↓ {FormatBytesPerSecond(down)} · ↑ {FormatBytesPerSecond(up)}";
        }
        catch
        {
            return "↓ — · ↑ —";
        }
    }

    private static string FormatBytesPerSecond(long bytes)
    {
        if (bytes < 0)
        {
            bytes = 0;
        }

        return bytes >= 1024 * 1024
            ? $"{bytes / 1024.0 / 1024.0:F1} MB/s"
            : bytes >= 1024
                ? $"{bytes / 1024.0:F0} KB/s"
                : $"{bytes} B/s";
    }

    private async Task RefreshWeatherAsync()
    {
        string city = string.IsNullOrWhiteSpace(_settings.WidgetCity) ? "Patna" : _settings.WidgetCity.Trim();
        try
        {
            string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?name="
                + Uri.EscapeDataString(city) + "&count=1";
            string geoJson = await _http.GetStringAsync(geoUrl);
            using var geoDoc = JsonDocument.Parse(geoJson);
            var results = geoDoc.RootElement.GetProperty("results");
            if (results.GetArrayLength() == 0)
            {
                WeatherText.Text = $"Weather unavailable for {city}.";
                return;
            }

            var first = results[0];
            double lat = first.GetProperty("latitude").GetDouble();
            double lon = first.GetProperty("longitude").GetDouble();
            string name = first.TryGetProperty("name", out var n) ? n.GetString() ?? city : city;

            string fcUrl = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}"
                + "&current=temperature_2m,weather_code";
            string fcJson = await _http.GetStringAsync(fcUrl);
            using var fcDoc = JsonDocument.Parse(fcJson);
            var current = fcDoc.RootElement.GetProperty("current");
            double temp = current.GetProperty("temperature_2m").GetDouble();
            int code = current.GetProperty("weather_code").GetInt32();

            WeatherText.Text = $"{name} · {temp:F0}°C · {WeatherCodeText(code)}";
        }
        catch
        {
            WeatherText.Text = "Weather unavailable (no connection).";
        }
    }

    private static string WeatherCodeText(int code)
    {
        return code switch
        {
            0 => "Clear sky",
            1 => "Mainly clear",
            2 => "Partly cloudy",
            3 => "Overcast",
            45 or 48 => "Fog",
            51 or 53 or 55 => "Drizzle",
            56 or 57 => "Freezing drizzle",
            61 => "Light rain",
            63 => "Rain",
            65 => "Heavy rain",
            66 or 67 => "Freezing rain",
            71 or 73 or 75 => "Snow",
            77 => "Snow grains",
            80 or 81 or 82 => "Rain showers",
            85 or 86 => "Snow showers",
            95 => "Thunderstorm",
            96 or 99 => "Thunderstorm with hail",
            _ => "—"
        };
    }

    private static long FileTimeToLong(FILETIME ft)
    {
        return ((long)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}
