using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Adhan.App.Services;

public static class Notifier
{
    private static bool _registered;

    public static void Register(Action stopAdhan)
    {
        try
        {
            // Both the button and a click on the toast silence the Adhan.
            AppNotificationManager.Default.NotificationInvoked += (_, _) => stopAdhan();
            AppNotificationManager.Default.Register();
            _registered = true;
        }
        catch (Exception e)
        {
            Log.Write(e);
        }
    }

    public static void Show(string title, string body, bool silent, string? stopLabel = null)
    {
        if (!_registered) return;
        try
        {
            var builder = new AppNotificationBuilder().AddText(title).AddText(body);
            if (silent) builder.MuteAudio();
            if (stopLabel is not null)
            {
                builder.SetScenario(AppNotificationScenario.Reminder);
                builder.AddButton(new AppNotificationButton(stopLabel).AddArgument("action", "stop"));
            }
            AppNotificationManager.Default.Show(builder.BuildNotification());
        }
        catch (Exception e)
        {
            Log.Write(e);
        }
    }

    public static void Unregister()
    {
        if (_registered) AppNotificationManager.Default.Unregister();
    }
}
