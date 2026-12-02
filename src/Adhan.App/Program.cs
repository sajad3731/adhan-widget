using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace Adhan.App;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var current = AppInstance.GetCurrent();
        // Started by Windows sign-in or by the widgets host: stay in the tray.
        var hidden = args.Contains("--background")
            || args.Contains("-RegisterProcessAsComServer")
            || current.GetActivatedEventArgs().Kind == ExtendedActivationKind.StartupTask;

        var main = AppInstance.FindOrRegisterForKey("main");
        if (!main.IsCurrent)
        {
            // A background start must not pop up the window of the running instance.
            if (hidden) return;
            var activation = current.GetActivatedEventArgs();
            Task.Run(() => main.RedirectActivationToAsync(activation).AsTask()).Wait();
            return;
        }

        Application.Start(callback =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(hidden);
        });
    }
}
