using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Zooyie.Models;
using Zooyie.Services;
using Zooyie.ViewModels;

namespace Zooyie;

/// <summary>
/// The floating Zoya companion: a small always-on-top Z logo.
/// Drag it anywhere; left double-click opens the control centre,
/// right-click shows the menu. Its position is remembered in settings.
/// The label under the logo shows the current life mode.
/// </summary>
public partial class FloatingZoyaWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly ZooyieSettings _settings;
    private readonly DispatcherTimer _labelTimer;

    public FloatingZoyaWindow(MainViewModel viewModel, ZooyieSettings settings)
    {
        _viewModel = viewModel;
        _settings = settings;
        DataContext = viewModel;
        InitializeComponent();

        // Default spot: bottom right, just above the taskbar.
        if (settings.HasFloatingZoyaPosition)
        {
            Left = settings.FloatingZoyaLeft;
            Top = settings.FloatingZoyaTop;
        }
        else
        {
            Left = SystemParameters.PrimaryScreenWidth - Width - 24;
            Top = SystemParameters.PrimaryScreenHeight - Height - 72;
        }

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += (_, _) => SavePosition();

        _viewModel.PropertyChanged += OnViewModelChanged;

        _labelTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _labelTimer.Tick += (_, _) => UpdateLabel();
        _labelTimer.Start();
        UpdateLabel();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentLifeMode))
        {
            UpdateLabel();
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _viewModel.OpenControlCentreCommand.Execute(null);
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove can throw if the mouse is released oddly; ignore it.
        }
    }

    private void SavePosition()
    {
        _settings.FloatingZoyaLeft = Left;
        _settings.FloatingZoyaTop = Top;
        SettingsStore.Save(_settings);
    }

    private void UpdateLabel()
    {
        McaDaysLabel.Text = $"Zoya - {_viewModel.CurrentLifeMode}";
    }
}
