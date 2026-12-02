using Adhan.App.Services;
using Adhan.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.Devices.Geolocation;

namespace Adhan.App.Views;

/// <summary>Settings in expandable groups. Every change is saved and applied at once.</summary>
public sealed class SettingsView : StackPanel
{
    private readonly Window _window;
    private readonly AppSettings _settings = AppState.Settings;
    private readonly Localizer _text = AppState.Text;

    // Location controls that change together when a city is picked.
    private TextBlock _current = null!;
    private NumberBox _latitude = null!;
    private NumberBox _longitude = null!;
    private ComboBox _zone = null!;
    private ComboBox _method = null!;
    private bool _syncing;

    public SettingsView(Window window)
    {
        _window = window;
        Spacing = 8;
        Children.Add(Ui.Text(_text["Settings"], "TitleTextBlockStyle"));
        Add("Location", LocationSection(), expanded: !_settings.HasLocation);
        Add("Calculation", CalculationSection());
        Add("Notifications", NotificationSection());
        Add("General", GeneralSection());
        Add("About", Ui.Text(_text["Credits"], "SecondaryText"));
    }

    private void Add(string key, UIElement content, bool expanded = false) => Children.Add(new Expander
    {
        Header = _text[key],
        Content = content,
        IsExpanded = expanded,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
    });

    private UIElement LocationSection()
    {
        var search = new AutoSuggestBox { PlaceholderText = _text["SearchCity"] };
        search.TextChanged += (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            box.ItemsSource = CityDatabase.Search(box.Text).Select(c => new CityItem(c)).ToList();
        };
        search.SuggestionChosen += (_, e) =>
        {
            var city = ((CityItem)e.SelectedItem).City;
            SetLocation(city.Name, city.CountryCode, city.Latitude, city.Longitude, city.Elevation, city.TimeZoneId);
        };

        _current = Ui.Text("", "SecondaryText");

        var failure = new InfoBar { Severity = InfoBarSeverity.Warning, Message = _text["DetectFailed"] };
        var detect = new Button { Content = _text["Detect"] };
        detect.Click += async (_, _) =>
        {
            detect.IsEnabled = false;
            failure.IsOpen = false;
            try
            {
                if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
                    throw new UnauthorizedAccessException("Location access denied");
                var position = (await new Geolocator().GetGeopositionAsync()).Coordinate.Point.Position;
                var city = CityDatabase.Nearest(position.Latitude, position.Longitude);
                SetLocation(city.Name, city.CountryCode, position.Latitude, position.Longitude,
                    city.Elevation, city.TimeZoneId);
            }
            catch (Exception e)
            {
                Log.Write(e);
                failure.IsOpen = true;
            }
            detect.IsEnabled = true;
        };

        _latitude = Coordinate("Latitude", -90, 90, _settings.Latitude);
        _longitude = Coordinate("Longitude", -180, 180, _settings.Longitude);
        _latitude.ValueChanged += (_, _) => SetCoordinates();
        _longitude.ValueChanged += (_, _) => SetCoordinates();

        var zones = CityDatabase.All.Select(c => c.TimeZoneId).Distinct().Order().ToList();
        _zone = new ComboBox { Header = _text["TimeZone"], ItemsSource = zones, SelectedItem = _settings.TimeZoneId };
        _zone.SelectionChanged += (_, _) =>
        {
            if (!_syncing && _zone.SelectedItem is string id)
                AppState.Update(s => { s.TimeZoneId = id; s.HasLocation = true; });
        };

        ShowCurrent();
        return Ui.Stack(12, search, _current, detect, failure,
            Ui.Text(_text["Coordinates"], "BodyStrongTextBlockStyle"),
            Ui.Halves(_latitude, _longitude), _zone);
    }

    private NumberBox Coordinate(string key, double min, double max, double value) => new()
    {
        Header = _text[key],
        Minimum = min,
        Maximum = max,
        FontFamily = Ui.Font,
        Value = value,
    };

    private void SetCoordinates()
    {
        if (_syncing || double.IsNaN(_latitude.Value) || double.IsNaN(_longitude.Value)) return;
        AppState.Update(s =>
        {
            s.Latitude = _latitude.Value;
            s.Longitude = _longitude.Value;
            s.Elevation = 0;
            s.CityName = CityDatabase.Nearest(s.Latitude, s.Longitude).Name;
            s.HasLocation = true;
        });
        ShowCurrent();
    }

    private void SetLocation(
        string name, string country, double latitude, double longitude, double elevation, string zone)
    {
        var method = CalculationMethod.SuggestedFor(country);
        AppState.Update(s =>
        {
            s.CityName = name;
            s.CountryCode = country;
            s.Latitude = latitude;
            s.Longitude = longitude;
            s.Elevation = elevation;
            s.TimeZoneId = zone;
            s.MethodId = method;
            s.HasLocation = true;
        });

        _syncing = true;
        _latitude.Value = latitude;
        _longitude.Value = longitude;
        _zone.SelectedItem = zone;
        _method.SelectedIndex = MethodIndex(method);
        _syncing = false;
        ShowCurrent();
    }

    private void ShowCurrent() =>
        _current.Text = $"{_settings.CityName} ({_settings.CountryCode}) · {_settings.TimeZoneId}";

    private static int MethodIndex(string id) =>
        CalculationMethod.All.ToList().FindIndex(m => m.Id == id);

    private UIElement CalculationSection()
    {
        _method = new ComboBox
        {
            Header = _text["Method"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxWidth = 420,
            ItemsSource = CalculationMethod.All.Select(m => m.Name).ToList(),
            SelectedIndex = Math.Max(0, MethodIndex(_settings.MethodId)),
        };
        _method.SelectionChanged += (_, _) =>
        {
            if (!_syncing && _method.SelectedIndex >= 0)
                AppState.Update(s => s.MethodId = CalculationMethod.All[_method.SelectedIndex].Id);
        };

        var asr = Choice("AsrSchool", _settings.Asr, (s, v) => s.Asr = v);
        var latitude = Choice("HighLatitude", _settings.HighLatitude, (s, v) => s.HighLatitude = v);

        var offsets = Ui.Stack(8, Ui.Text(_text["Offsets"], "BodyStrongTextBlockStyle"));
        foreach (var prayer in Schedule.Announced.Append(Prayer.Sunrise))
        {
            var box = Number(_settings.Offsets.GetValueOrDefault(prayer), -60, 60,
                value => AppState.Update(s => s.Offsets[prayer] = value));
            AutomationProperties.SetName(box, _text.Name(prayer));
            offsets.Children.Add(Ui.Pair(Ui.Text(_text.Name(prayer)), box));
        }

        var hijri = Number(_settings.HijriAdjustment, -2, 2,
            value => AppState.Update(s => s.HijriAdjustment = value));
        hijri.Header = _text["HijriAdjustment"];

        offsets.MinWidth = 260;
        offsets.MaxWidth = 360;
        offsets.HorizontalAlignment = HorizontalAlignment.Left;
        hijri.HorizontalAlignment = HorizontalAlignment.Left;

        return Ui.Stack(12, _method, asr, latitude, offsets, hijri);
    }

    private ComboBox Choice<T>(string key, T value, Action<AppSettings, T> apply) where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        var box = new ComboBox
        {
            Header = _text[key],
            ItemsSource = values.Select(v => _text[v.ToString()]).ToList(),
            SelectedIndex = Array.IndexOf(values, value),
        };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) AppState.Update(s => apply(s, values[box.SelectedIndex]));
        };
        return box;
    }

    private static NumberBox Number(int value, int min, int max, Action<int> apply)
    {
        var box = new NumberBox
        {
            FontFamily = Ui.Font,
            Value = value,
            Minimum = min,
            Maximum = max,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            MinWidth = 130,
        };
        box.ValueChanged += (_, e) =>
        {
            if (!double.IsNaN(e.NewValue)) apply((int)Math.Round(e.NewValue));
        };
        return box;
    }

    private UIElement NotificationSection()
    {
        var prayers = Ui.Stack(4);
        foreach (var prayer in Schedule.Announced)
        {
            var adhan = Check("Adhan", prayer, _settings.AdhanFor);
            var notify = Check("Notify", prayer, _settings.NotifyFor);
            prayers.Children.Add(Ui.Pair(Ui.Text(_text.Name(prayer)), Ui.Row(12, adhan, notify)));
        }

        prayers.MinWidth = 280;
        prayers.MaxWidth = 420;
        prayers.HorizontalAlignment = HorizontalAlignment.Left;

        var reminder = Number(_settings.ReminderMinutes, 0, 60,
            value => AppState.Update(s => s.ReminderMinutes = value));
        reminder.Header = _text["Reminder"];
        reminder.HorizontalAlignment = HorizontalAlignment.Left;

        var volume = new Slider { Header = _text["Volume"], Minimum = 0, Maximum = 100, Value = _settings.Volume * 100, MinWidth = 300, HorizontalAlignment = HorizontalAlignment.Left };
        volume.ValueChanged += (_, e) => AppState.Update(s => s.Volume = e.NewValue / 100);

        var stop = new Button { Content = _text["Stop"] };
        stop.Click += (_, _) => AdhanPlayer.Stop();

        return Ui.Stack(12,
            prayers,
            AudioPicker("AdhanFile", () => _settings.AdhanFile, (s, v) => s.AdhanFile = v),
            AudioPicker("FajrAdhanFile", () => _settings.FajrAdhanFile, (s, v) => s.FajrAdhanFile = v),
            volume, stop, reminder);
    }

    private CheckBox Check(string key, Prayer prayer, HashSet<Prayer> set)
    {
        var box = new CheckBox { Content = _text[key], IsChecked = set.Contains(prayer), MinWidth = 0 };
        AutomationProperties.SetName(box, $"{_text[key]} {_text.Name(prayer)}");
        box.Click += (_, _) => AppState.Update(_ =>
        {
            if (box.IsChecked == true) set.Add(prayer);
            else set.Remove(prayer);
        });
        return box;
    }

    private UIElement AudioPicker(string key, Func<string?> read, Action<AppSettings, string?> write)
    {
        var name = Ui.Text("", "SecondaryText");
        void Show() => name.Text = read() is { Length: > 0 } path ? Path.GetFileName(path) : _text["DefaultSound"];

        var browse = new Button { Content = _text["Browse"] };
        browse.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker(_window.AppWindow.Id);
            foreach (var type in new[] { ".mp3", ".m4a", ".wav", ".wma", ".aac", ".flac", ".ogg" })
                picker.FileTypeFilter.Add(type);
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            AppState.Update(s => write(s, file.Path));
            Show();
        };

        var play = new Button { Content = _text["Test"] };
        play.Click += (_, _) => AdhanPlayer.Play(read(), _settings.Volume);

        var clear = new Button { Content = _text["Clear"] };
        clear.Click += (_, _) =>
        {
            AdhanPlayer.Stop();
            AppState.Update(s => write(s, null));
            Show();
        };

        Show();
        return Ui.Stack(4, Ui.Text(_text[key], "BodyStrongTextBlockStyle"), name, Ui.Row(8, browse, play, clear));
    }

    private UIElement GeneralSection()
    {
        string[] codes = ["en", "fa", "ar"];
        var language = new ComboBox
        {
            Header = _text["Language"],
            ItemsSource = new[] { "English", "فارسی", "العربية" },
            SelectedIndex = Math.Max(0, Array.IndexOf(codes, _settings.Language)),
        };
        // Deferred: the language change replaces this view, including the open drop-down.
        language.SelectionChanged += (_, _) => DispatcherQueue.TryEnqueue(
            () => AppState.Update(s => s.Language = codes[language.SelectedIndex]));

        var clock = Toggle("Use24Hour", _settings.Use24Hour, v => AppState.Update(s => s.Use24Hour = v));
        var widget = Toggle("ShowWidget", _settings.ShowDesktopWidget,
            v => AppState.Update(s => s.ShowDesktopWidget = v));
        // The widget can also be closed from its own menu.
        Action sync = () => widget.IsOn = _settings.ShowDesktopWidget;
        widget.Loaded += (_, _) => { AppState.Changed += sync; sync(); };
        widget.Unloaded += (_, _) => AppState.Changed -= sync;
        var onTop = Toggle("OnTop", _settings.WidgetOnTop, v => AppState.Update(s => s.WidgetOnTop = v));

        return Ui.Stack(12, language, clock, widget, onTop, StartupToggle());
    }

    private static ToggleSwitch ToggleControl(string header, bool value) => new() { Header = header, IsOn = value };

    private ToggleSwitch Toggle(string key, bool value, Action<bool> apply)
    {
        var toggle = ToggleControl(_text[key], value);
        toggle.Toggled += (_, _) => apply(toggle.IsOn);
        return toggle;
    }

    private UIElement StartupToggle()
    {
        var toggle = ToggleControl(_text["Startup"], false);
        var blocked = new InfoBar { Severity = InfoBarSeverity.Warning, Message = _text["StartupBlocked"] };
        var loading = true;

        async void Load()
        {
            toggle.IsOn = await Packaging.GetStartupAsync();
            loading = false;
        }

        toggle.Toggled += async (_, _) =>
        {
            if (loading) return;
            loading = true;
            var wanted = toggle.IsOn;
            var actual = await Packaging.SetStartupAsync(wanted);
            toggle.IsOn = actual;
            blocked.IsOpen = wanted != actual;
            loading = false;
        };
        toggle.Loaded += (_, _) => Load();

        return Ui.Stack(4, toggle, blocked);
    }

    private sealed record CityItem(City City)
    {
        public override string ToString() => $"{City.Name}, {City.CountryCode}";
    }
}
