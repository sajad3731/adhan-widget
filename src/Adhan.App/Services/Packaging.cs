using Microsoft.Win32;
using Windows.ApplicationModel;

namespace Adhan.App.Services;

public static class Packaging
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "PrayerTimes";

    public static bool IsPackaged { get; } = Detect();

    public static async Task<bool> GetStartupAsync()
    {
        if (IsPackaged)
            return (await StartupTask.GetAsync(Name)).State
                is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;

        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Name) is not null;
    }

    /// <summary>Returns the state actually in effect; Windows may refuse to enable.</summary>
    public static async Task<bool> SetStartupAsync(bool enabled)
    {
        if (IsPackaged)
        {
            var task = await StartupTask.GetAsync(Name);
            if (enabled) await task.RequestEnableAsync();
            else task.Disable();
        }
        else
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue(Name, $"\"{Environment.ProcessPath}\" --background");
            else key.DeleteValue(Name, throwOnMissingValue: false);
        }
        return await GetStartupAsync();
    }

    private static bool Detect()
    {
        try
        {
            return Package.Current.Id is not null;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
