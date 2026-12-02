using Adhan.App.Services;
using Adhan.App.Views;
using Adhan.App.Widgets;
using Adhan.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace Adhan.App;

public partial class App : Application
{
    private readonly bool _startHidden;
    private MainWindow _main = null!;
    private WidgetWindow? _widget;
    private TrayIcon _tray = null!;
    private DispatcherQueueTimer _timer = null!;
    private DateTimeOffset _lastTick = DateTimeOffset.Now;
    private int _lastMinute = -1;

    public App(bool startHidden)
    {
        _startHidden = startHidden;
        InitializeComponent();
        UnhandledException += (_, e) => Log.Write(e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var dispatcher = DispatcherQueue.GetForCurrentThread();

        Notifier.Register(() => dispatcher.TryEnqueue(AdhanPlayer.Stop));

        _main = new MainWindow();
        _tray = new TrayIcon(_main, ShowMain, ExitApp);
        AppState.Changed += OnSettingsChanged;

        AppInstance.GetCurrent().Activated += (_, e) =>
        {
            if (e.Kind != ExtendedActivationKind.StartupTask) dispatcher.TryEnqueue(ShowMain);
        };

        if (Packaging.IsPackaged) WidgetServer.Start();

        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        OnSettingsChanged();
        if (!_startHidden) ShowMain();
    }

    private void ShowMain()
    {
        _main.AppWindow.Show();
        _main.Activate();
    }

    private void OnSettingsChanged()
    {
        _main.Render();
        if (AppState.Settings.ShowDesktopWidget)
        {
            _widget ??= new WidgetWindow(ShowMain);
            _widget.Render();
            _widget.AppWindow.Show(activateWindow: false);
        }
        else
        {
            _widget?.AppWindow.Hide();
        }
        _lastMinute = -1;
        Tick();
    }

    private void Tick()
    {
        var now = DateTimeOffset.Now;
        try
        {
            if (AppState.Settings.HasLocation)
            {
                foreach (var (prayer, reminder) in Schedule.Due(AppState.Settings, _lastTick, now))
                    Announce(prayer, reminder);
            }

            if (now.Minute != _lastMinute)
            {
                _lastMinute = now.Minute;
                _tray.Update(AppState.Summary(now));
                _main.Refresh();
                _widget?.Render();
                WidgetServer.UpdateAll();
            }
        }
        catch (Exception e)
        {
            Log.Write(e);
        }
        _lastTick = now;
    }

    private static void Announce(PrayerTime prayer, bool reminder)
    {
        var settings = AppState.Settings;
        var text = AppState.Text;
        var name = text.Name(prayer.Prayer);

        if (reminder)
        {
            if (settings.NotifyFor.Contains(prayer.Prayer))
                Notifier.Show(string.Format(text["ReminderText"], name,
                    text.Digits(settings.ReminderMinutes.ToString())), settings.CityName, silent: false);
            return;
        }

        var file = prayer.Prayer == Prayer.Fajr && !string.IsNullOrEmpty(settings.FajrAdhanFile)
            ? settings.FajrAdhanFile
            : settings.AdhanFile;
        var playing = settings.AdhanFor.Contains(prayer.Prayer) && AdhanPlayer.Play(file, settings.Volume);

        if (settings.NotifyFor.Contains(prayer.Prayer) || playing)
            Notifier.Show(
                string.Format(text["TimeFor"], name),
                $"{settings.CityName} · {text.Time(prayer.Time, settings.Use24Hour)}",
                silent: playing,
                stopLabel: playing ? text["StopAdhan"] : null);
    }

    private void ExitApp()
    {
        _timer.Stop();
        AdhanPlayer.Stop();
        _tray.Dispose();
        Notifier.Unregister();
        WidgetServer.Stop();
        Exit();
    }
}
