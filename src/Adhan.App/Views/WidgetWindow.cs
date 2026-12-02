using Adhan.App.Services;
using Adhan.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Adhan.App.Views;

/// <summary>Borderless acrylic panel on the desktop. Drag to move, double-click to open the app.</summary>
public sealed class WidgetWindow : Window
{
    private const int Width = 260;
    private const int Height = 340;

    private readonly Grid _root = new() { Padding = new Thickness(12) };
    private readonly OverlappedPresenter _presenter;
    private PointInt32? _grabCursor;
    private PointInt32 _grabWindow;

    public WidgetWindow(Action open)
    {
        Title = "Prayer Times widget";
        SystemBackdrop = new DesktopAcrylicBackdrop();
        Content = _root;

        _presenter = OverlappedPresenter.CreateForToolWindow();
        _presenter.IsResizable = false;
        _presenter.IsMaximizable = false;
        _presenter.IsMinimizable = false;
        _presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(_presenter);
        AppWindow.IsShownInSwitchers = false;
        Native.RoundCorners(this);
        Native.Resize(this, Width, Height);
        Place();

        // Measuring needs a loaded tree, which comes after the first render.
        _root.Loaded += (_, _) => FitHeight();
        _root.DoubleTapped += (_, _) => open();
        _root.PointerPressed += StartDrag;
        _root.PointerMoved += Drag;
        _root.PointerReleased += EndDrag;

        var close = new MenuFlyoutItem();
        var openItem = new MenuFlyoutItem();
        openItem.Click += (_, _) => open();
        close.Click += (_, _) => AppState.Update(s => s.ShowDesktopWidget = false);
        var menu = new MenuFlyout { Items = { openItem, close } };
        menu.Opening += (_, _) =>
        {
            openItem.Text = AppState.Text["Open"];
            close.Text = AppState.Text["Close"];
            openItem.FontFamily = close.FontFamily = Ui.Font;
        };
        _root.ContextFlyout = menu;

        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            AppState.Update(s => s.ShowDesktopWidget = false);
        };
    }

    public void Render()
    {
        var settings = AppState.Settings;
        var text = AppState.Text;
        var now = DateTimeOffset.Now;
        var next = Schedule.Next(settings, now);

        _presenter.IsAlwaysOnTop = settings.WidgetOnTop;
        _root.FlowDirection = text.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        if (!settings.HasLocation)
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.Stack(2, Ui.Text(text["ChooseLocation"])));
            FitHeight();
            return;
        }

        var panel = Ui.Stack(2, Ui.Text(settings.CityName, "SecondaryText"));
        if (next is not null)
        {
            panel.Children.Add(Ui.Text(
                $"{text.Name(next.Prayer)}  {text.Time(next.Time, settings.Use24Hour)}", "SubtitleTextBlockStyle"));
            var remaining = Ui.Text(string.Format(text["Remaining"], text.Countdown(next.Time - now)), "SecondaryText");
            remaining.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(remaining);
        }

        foreach (var time in Schedule.ForDay(settings, Schedule.Today(settings, now)))
        {
            var current = next is not null && next.Prayer == time.Prayer && next.Time == time.Time;
            panel.Children.Add(Ui.Card(
                Ui.Pair(Ui.Text(text.Name(time.Prayer)), Ui.Text(text.Time(time.Time, settings.Use24Hour))),
                current ? "HighlightRow" : "PlainRow"));
        }

        _root.Children.Clear();
        _root.Children.Add(panel);
        FitHeight();
    }

    // The number of rows and the line height differ by language and location.
    private void FitHeight()
    {
        if (!_root.IsLoaded || _root.ActualHeight <= 0) return;
        var scale = Native.Scale(this);
        // Measured against what is shown now: ResizeClient miscounts a hidden title bar.
        var frame = AppWindow.Size.Height - (int)Math.Round(_root.ActualHeight * scale);
        var panel = (FrameworkElement)_root.Children[0];
        panel.Measure(new Windows.Foundation.Size(
            _root.ActualWidth - _root.Padding.Left - _root.Padding.Right, double.PositiveInfinity));
        var content = panel.DesiredSize.Height + _root.Padding.Top + _root.Padding.Bottom;
        AppWindow.Resize(new SizeInt32(AppWindow.Size.Width, (int)Math.Ceiling(content * scale) + frame));
    }

    private void Place()
    {
        var settings = AppState.Settings;
        var scale = Native.Scale(this);
        var primary = DisplayArea.Primary.WorkArea;
        var margin = (int)(16 * scale);
        var position = new PointInt32(
            settings.WidgetX ?? primary.X + primary.Width - (int)(Width * scale) - margin,
            settings.WidgetY ?? primary.Y + margin);

        // A saved position may belong to a monitor that is no longer connected.
        var area = DisplayArea.GetFromPoint(position, DisplayAreaFallback.Nearest).WorkArea;
        position.X = Math.Clamp(position.X, area.X, Math.Max(area.X, area.X + area.Width - AppWindow.Size.Width));
        position.Y = Math.Clamp(position.Y, area.Y, Math.Max(area.Y, area.Y + area.Height - AppWindow.Size.Height));
        AppWindow.Move(position);
    }

    private void StartDrag(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed) return;
        _grabCursor = Native.Cursor();
        _grabWindow = AppWindow.Position;
        _root.CapturePointer(e.Pointer);
    }

    private void Drag(object sender, PointerRoutedEventArgs e)
    {
        if (_grabCursor is not { } start) return;
        var cursor = Native.Cursor();
        AppWindow.Move(new PointInt32(_grabWindow.X + cursor.X - start.X, _grabWindow.Y + cursor.Y - start.Y));
    }

    private void EndDrag(object sender, PointerRoutedEventArgs e)
    {
        if (_grabCursor is null) return;
        _grabCursor = null;
        _root.ReleasePointerCapture(e.Pointer);
        AppState.Settings.WidgetX = AppWindow.Position.X;
        AppState.Settings.WidgetY = AppWindow.Position.Y;
        AppState.Save();
    }
}
