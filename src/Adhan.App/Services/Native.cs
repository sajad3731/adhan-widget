using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Adhan.App.Services;

internal static class Native
{
    public static IntPtr Handle(Window window) => WinRT.Interop.WindowNative.GetWindowHandle(window);

    public static double Scale(Window window) => GetDpiForWindow(Handle(window)) / 96.0;

    /// <summary>Resizes using device independent pixels.</summary>
    public static void Resize(Window window, int width, int height)
    {
        var scale = Scale(window);
        window.AppWindow.Resize(new SizeInt32((int)(width * scale), (int)(height * scale)));
    }

    public static void SetMinimumSize(Window window, int width, int height)
    {
        if (window.AppWindow.Presenter is not OverlappedPresenter presenter) return;
        var scale = Scale(window);
        presenter.PreferredMinimumWidth = (int)(width * scale);
        presenter.PreferredMinimumHeight = (int)(height * scale);
    }

    public static void RoundCorners(Window window)
    {
        var round = 2; // DWMWCP_ROUND
        _ = DwmSetWindowAttribute(Handle(window), 33, ref round, sizeof(int));
    }

    public static PointInt32 Cursor()
    {
        GetCursorPos(out var point);
        return new PointInt32(point.X, point.Y);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
