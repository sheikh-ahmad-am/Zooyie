using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Zooyie.Services;
using Zooyie.ViewModels;

namespace Zooyie;

/// <summary>
/// The Live Ticker: a thin bar pinned to the top of the screen showing
/// time, date, the current life-mode line, and the rotating feed line.
/// The feed comes from Data/ticker-feed.json via TickerService.
/// </summary>
public partial class TickerWindow : Window
{
    private readonly TickerService _tickerService;
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _clockTimer;

    public TickerWindow(TickerService tickerService, MainViewModel viewModel)
    {
        _tickerService = tickerService;
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        Loaded += (_, _) =>
        {
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
        };

        _tickerService.LineChanged += _ => UpdateText();
        _viewModel.PropertyChanged += OnViewModelChanged;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateText();
        _clockTimer.Start();
        UpdateText();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentLifeModeTickerText))
        {
            UpdateText();
        }
    }

    private void UpdateText()
    {
        var now = DateTime.Now;
        var parts = new List<string>
        {
            now.ToString("HH:mm:ss"),
            now.ToString("dddd, dd MMMM yyyy")
        };

        var modeText = _viewModel.CurrentLifeModeTickerText;
        if (!string.IsNullOrEmpty(modeText))
        {
            parts.Add(modeText);
        }

        if (!string.IsNullOrEmpty(_tickerService.CurrentLine))
        {
            parts.Add(_tickerService.CurrentLine);
        }

        TickerTextBlock.Text = string.Join("   •   ", parts);
    }
}
