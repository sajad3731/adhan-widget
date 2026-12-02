using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace Adhan.App.Services;

/// <summary>Notification area icon built on Shell_NotifyIcon; WinUI has no control for it.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 1;
    private const int LeftButtonUp = 0x0202;
    private const int RightButtonUp = 0x0205;
    private const int Add = 0, Modify = 1, Delete = 2;
    private const int HasMessage = 0x1, HasIcon = 0x2, HasTip = 0x4, ShowTip = 0x80;
    private const int OpenCommand = 1, StopCommand = 2, ExitCommand = 3;

    private readonly IntPtr _window;
    private readonly Action _open;
    private readonly Action _exit;
    private readonly SubclassProc _procedure;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private NotifyIconData _data;

    public TrayIcon(Window window, Action open, Action exit)
    {
        _window = Native.Handle(window);
        _open = open;
        _exit = exit;
        _procedure = Process;
        SetWindowSubclass(_window, _procedure, 1, 0);

        _data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(),
            Window = _window,
            Id = 1,
            Flags = HasMessage | HasIcon | HasTip | ShowTip,
            Callback = CallbackMessage,
            Icon = LoadImage(IntPtr.Zero, Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"),
                1, 0, 0, 0x10 | 0x40),
            Tip = "",
            Info = "",
            InfoTitle = "",
        };
        Shell_NotifyIcon(Add, ref _data);
    }

    public void Update(string tooltip)
    {
        _data.Tip = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        Shell_NotifyIcon(Modify, ref _data);
    }

    public void Dispose()
    {
        Shell_NotifyIcon(Delete, ref _data);
        RemoveWindowSubclass(_window, _procedure, 1);
    }

    private IntPtr Process(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, nuint id, nuint data)
    {
        if (message == CallbackMessage)
        {
            var mouse = (int)(lParam.ToInt64() & 0xFFFF);
            if (mouse == LeftButtonUp) _open();
            else if (mouse == RightButtonUp) ShowMenu();
            return IntPtr.Zero;
        }
        // Explorer restarted: the icon has to be added again.
        if (message == _taskbarCreated) Shell_NotifyIcon(Add, ref _data);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        var text = AppState.Text;
        var flags = text.IsRightToLeft ? 0x8000u : 0u; // TPM_LAYOUTRTL
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, OpenCommand, text["Open"]);
        AppendMenu(menu, 0, StopCommand, text["StopAdhan"]);
        AppendMenu(menu, 0x800, 0, null);
        AppendMenu(menu, 0, ExitCommand, text["Exit"]);

        var cursor = Native.Cursor();
        SetForegroundWindow(_window);
        var command = TrackPopupMenu(menu, flags | 0x100 | 0x2, cursor.X, cursor.Y, 0, _window, IntPtr.Zero);
        DestroyMenu(menu);

        switch (command)
        {
            case OpenCommand: _open(); break;
            case StopCommand: AdhanPlayer.Stop(); break;
            case ExitCommand: _exit(); break;
        }
    }

    private delegate IntPtr SubclassProc(
        IntPtr window, uint message, IntPtr wParam, IntPtr lParam, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int Size;
        public IntPtr Window;
        public int Id;
        public int Flags;
        public int Callback;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State;
        public int StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW")]
    private static extern bool Shell_NotifyIcon(int message, ref NotifyIconData data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr window, SubclassProc procedure, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc procedure, nuint id);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint load);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(
        IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rectangle);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
}
