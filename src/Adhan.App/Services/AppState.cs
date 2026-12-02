using Adhan.Core;

namespace Adhan.App.Services;

public static class AppState
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrayerTimes");

    private static readonly string SettingsPath = Path.Combine(Folder, "settings.json");

    public static AppSettings Settings { get; } = AppSettings.Load(SettingsPath);

    public static Localizer Text { get; private set; } = new(Settings.Language);

    public static event Action? Changed;

    /// <summary>Persists a settings change and lets every surface redraw.</summary>
    public static void Update(Action<AppSettings> change)
    {
        change(Settings);
        Save();
        if (Text.Language != Settings.Language) Text = new Localizer(Settings.Language);
        Changed?.Invoke();
    }

    public static void Save()
    {
        try
        {
            Settings.Save(SettingsPath);
        }
        catch (IOException e)
        {
            Log.Write(e);
        }
    }

    /// <summary>One line description of the next prayer, used by the tray tooltip.</summary>
    public static string Summary(DateTimeOffset now)
    {
        if (!Settings.HasLocation) return Text["ChooseLocation"];
        var next = Schedule.Next(Settings, now);
        if (next is null) return Text["NoPrayer"];
        return $"{Text.Name(next.Prayer)} {Text.Time(next.Time, Settings.Use24Hour)}\n"
            + string.Format(Text["Remaining"], Text.Countdown(next.Time - now));
    }
}

public static class Log
{
    public static void Write(Exception e)
    {
        try
        {
            Directory.CreateDirectory(AppState.Folder);
            var path = Path.Combine(AppState.Folder, "error.log");
            if (new FileInfo(path) is { Exists: true, Length: > 1_000_000 }) File.Delete(path);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O} {e}\n");
        }
        catch (IOException)
        {
            // Logging must never take the app down.
        }
    }
}
