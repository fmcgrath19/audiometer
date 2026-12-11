using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Audiometer.Charting;
using Audiometer.Domain;
using Audiometer.Output;
using Audiometer.Presentation;
using Audiometer.Storage;
using Microsoft.Win32;
using ScottPlot.WPF;

namespace Audiometer.App;

/// <summary>
/// Thin view over <see cref="AudiometerController"/>. All workflow rules live in the controller and
/// state machine (unit tested headlessly); this class maps keys/clicks and redraws.
/// </summary>
public partial class MainWindow : Window
{
    private readonly SimulationOutputAdapter _adapter = new();
    private readonly AudiometerController _controller;
    private readonly DispatcherTimer _safetyTicker;
    private int _savedEditCount;

    public MainWindow()
    {
        InitializeComponent();
        _controller = new AudiometerController(_adapter);
        _controller.Changed += (_, _) => Refresh();
        _controller.Machine.StateChanged += (_, _) => Refresh();

        foreach (var plot in new[] { RightPlot, LeftPlot })
        {
            plot.UserInputProcessor.Disable();
            plot.Focusable = false;
        }

        // Checks the (bench-only) safety timeout. It never generates or schedules waveform samples.
        _safetyTicker = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => _controller.Tick(), Dispatcher);
        _safetyTicker.Start();

        Refresh();
    }

    private static string DefaultFolder
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AudiometerPrototype");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private bool IsDirty => _controller.Session.ResultEdits.Count != _savedEditCount;

    // ---------------- Keyboard ----------------
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        switch (e.Key)
        {
            case Key.Space:
                _controller.SpaceDown(e.IsRepeat);
                break;
            case Key.Escape:
                _controller.Escape();
                break;
            case Key.Left:
                _controller.FrequencyLower();
                break;
            case Key.Right:
                _controller.FrequencyHigher();
                break;
            case Key.Up:
                _controller.LevelUpKey();
                break;
            case Key.Down:
                _controller.LevelDownKey();
                break;
            case Key.S when !ctrl && !e.IsRepeat:
                _controller.CommitThreshold();
                break;
            case Key.N when !ctrl && !e.IsRepeat:
                _controller.CommitNoResponse();
                break;
            case Key.M when !ctrl && !e.IsRepeat:
                _controller.Reserved();
                break;
            case Key.Z when ctrl && !e.IsRepeat:
                _controller.Undo();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            _controller.SpaceUp();
            e.Handled = true;
        }
    }

    private void OnDeactivated(object? sender, EventArgs e) => _controller.FocusLost();

    // ---------------- Chart clicks ----------------
    private void OnRightPlotClick(object sender, MouseButtonEventArgs e) => SelectFromPlot(RightPlot, Ear.Right, e);

    private void OnLeftPlotClick(object sender, MouseButtonEventArgs e) => SelectFromPlot(LeftPlot, Ear.Left, e);

    private void SelectFromPlot(WpfPlot plot, Ear ear, MouseButtonEventArgs e)
    {
        var pixel = plot.GetPlotPixelPosition(e);
        var c = plot.Plot.GetCoordinates(pixel);
        _controller.SelectFromChart(ear, AudiogramGeometry.XToFrequency(c.X), AudiogramGeometry.YToLevel(c.Y));
    }

    // ---------------- Buttons ----------------
    private void OnRightEar(object sender, RoutedEventArgs e) => _controller.SelectEar(Ear.Right);

    private void OnLeftEar(object sender, RoutedEventArgs e) => _controller.SelectEar(Ear.Left);

    private void OnThreshold(object sender, RoutedEventArgs e) => _controller.CommitThreshold();

    private void OnNoResponse(object sender, RoutedEventArgs e) => _controller.CommitNoResponse();

    private void OnIncomplete(object sender, RoutedEventArgs e) => _controller.MarkIncomplete();

    private void OnUnavailable(object sender, RoutedEventArgs e) => _controller.MarkUnavailable();

    private void OnUndo(object sender, RoutedEventArgs e) => _controller.Undo();

    private void OnRearm(object sender, RoutedEventArgs e) => _controller.Rearm();

    private void OnSimulateFault(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } element)
        {
            menu.PlacementTarget = element;
            menu.IsOpen = true;
        }
    }

    private void OnFaultRoute(object sender, RoutedEventArgs e) => _adapter.InjectFault(OutputFaultKind.RouteChanged, "Simulated route change.");

    private void OnFaultGain(object sender, RoutedEventArgs e) => _adapter.InjectFault(OutputFaultKind.GainChanged, "Simulated endpoint gain change.");

    private void OnFaultLost(object sender, RoutedEventArgs e) => _adapter.InjectFault(OutputFaultKind.OutputLost, "Simulated output device lost.");

    private void OnFaultFailure(object sender, RoutedEventArgs e) => _adapter.InjectFault(OutputFaultKind.AudioFailure, "Simulated audio failure.");

    private void OnFaultFormat(object sender, RoutedEventArgs e)
    {
        _adapter.SimulateUnsupportedFormat = FormatFaultItem.IsChecked;
        Refresh();
    }

    // ---------------- Files ----------------
    private void OnNewSession(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        _controller.ReplaceSession(AudiometerController.NewSession(_adapter, _adapter.Ceilings, SystemClock.Instance));
        _savedEditCount = 0;
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard())
        {
            return;
        }

        var dlg = new OpenFileDialog
        {
            InitialDirectory = DefaultFolder,
            Filter = $"Synthetic session (*{SessionStore.FileExtension})|*{SessionStore.FileExtension}|JSON (*.json)|*.json",
        };
        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var session = SessionStore.Load(dlg.FileName);
            _controller.ReplaceSession(session);
            _savedEditCount = session.ResultEdits.Count;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Could not open session", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSave(object sender, RoutedEventArgs e) => Save();

    private bool Save()
    {
        var dlg = new SaveFileDialog
        {
            InitialDirectory = DefaultFolder,
            FileName = _controller.Session.SessionId + SessionStore.FileExtension,
            Filter = $"Synthetic session (*{SessionStore.FileExtension})|*{SessionStore.FileExtension}",
        };
        if (dlg.ShowDialog(this) != true)
        {
            return false;
        }

        SessionStore.Save(_controller.Session, dlg.FileName);
        _savedEditCount = _controller.Session.ResultEdits.Count;
        Refresh();
        return true;
    }

    private void OnExportCsv(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            InitialDirectory = DefaultFolder,
            FileName = _controller.Session.SessionId + "-SYNTHETIC.csv",
            Filter = "CSV (*.csv)|*.csv",
        };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllText(dlg.FileName, CsvExporter.Export(_controller.Session));
        }
    }

    private bool ConfirmDiscard()
    {
        if (!IsDirty)
        {
            return true;
        }

        var answer = MessageBox.Show(this, "The current synthetic session has unsaved changes. Save first?", "Unsaved session",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return answer switch
        {
            MessageBoxResult.Yes => Save(),
            MessageBoxResult.No => true,
            _ => false,
        };
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _controller.Escape();
        _controller.FocusLost();
        if (!ConfirmDiscard())
        {
            e.Cancel = true;
        }
    }

    // ---------------- Rendering ----------------
    private void Refresh()
    {
        var target = _controller.Target;
        var state = _controller.Machine.State;
        TargetReadout.Text = $"{target.Ear.Label()}   {target.FrequencyHz} Hz   Level {target.Level}";
        var fresh = _controller.HasFreshValidPresentation ? "Valid presentation at this target: S / N available." : "No valid presentation at this target yet.";
        var ceiling = _controller.CeilingFor(target.FrequencyHz);
        DetailReadout.Text = $"{LevelScale.UnitLabel}. Digital gain: n/a in simulation (dBFS not defined). Route: {_adapter.RouteId}.\n" +
                             $"Maximum (simulated ceiling) at {target.FrequencyHz} Hz: {ceiling}. N (no response) is accepted only after presenting at {ceiling}. {fresh}";

        (ToneIndicatorText.Text, ToneIndicator.Background) = state switch
        {
            PresentationState.Presenting => ("PRESENTING (simulated, no audio)", (Brush)new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x80))),
            PresentationState.NeedsRearm => ("OUTPUT FAULT: re-arm required", new SolidColorBrush(Color.FromRgb(0xF4, 0xB0, 0xB0))),
            PresentationState.AwaitingRelease => ("SILENT: release Space", new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0))),
            _ => ("SILENT", new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0))),
        };

        StatusText.Text = _controller.Status;
        StatusText.Foreground = _controller.LastWasRefusal ? new SolidColorBrush(Color.FromRgb(0xB0, 0x00, 0x00)) : Brushes.Black;
        StatusText.FontWeight = _controller.LastWasRefusal ? FontWeights.Bold : FontWeights.Normal;
        SessionLabel.Text = $"Session {_controller.Session.SessionId} (SYNTHETIC){(IsDirty ? " *unsaved" : string.Empty)}";

        var highlight = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20));
        RightBorder.BorderBrush = target.Ear == Ear.Right ? highlight : Brushes.Transparent;
        LeftBorder.BorderBrush = target.Ear == Ear.Left ? highlight : Brushes.Transparent;

        AudiogramPlotter.Render(RightPlot.Plot, EarChartModel.Build(_controller.Session, Ear.Right), target, target.Ear == Ear.Right, _controller.Session.Synthetic);
        AudiogramPlotter.Render(LeftPlot.Plot, EarChartModel.Build(_controller.Session, Ear.Left), target, target.Ear == Ear.Left, _controller.Session.Synthetic);
        RightPlot.Refresh();
        LeftPlot.Refresh();
    }
}
