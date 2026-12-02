using Adhan.App.Services;
using Adhan.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Adhan.App.Views;

/// <summary>One column when narrow, the next prayer beside the day's list when wide.</summary>
public sealed class TodayView : Grid
{
    private const double TwoColumnWidth = 640;

    private readonly StackPanel _summary = new() { Spacing = 12 };
    private readonly StackPanel _list = new() { Spacing = 4 };
    private bool? _wide;

    public TodayView()
    {
        ColumnSpacing = 16;
        RowSpacing = 12;
        VerticalAlignment = VerticalAlignment.Top;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(_summary);
        Children.Add(_list);
        SizeChanged += (_, e) => Arrange(e.NewSize.Width >= TwoColumnWidth);
        Arrange(false);
    }

    private void Arrange(bool wide)
    {
        if (_wide == wide) return;
        _wide = wide;

        ColumnDefinitions.Clear();
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (wide) ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        SetColumn(_list, wide ? 1 : 0);
        SetRow(_list, wide ? 0 : 1);
    }

    public void Render()
    {
        var settings = AppState.Settings;
        var text = AppState.Text;
        var now = DateTimeOffset.Now;
        var date = Schedule.Today(settings, now);
        var next = Schedule.Next(settings, now);

        _summary.Children.Clear();
        _list.Children.Clear();

        if (!settings.HasLocation)
            _summary.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Message = text["ChooseLocation"] });

        // One date per line so none of them breaks in the middle.
        var dates = Ui.Stack(2, Ui.Text(settings.CityName, "TitleTextBlockStyle"));
        if (text.Language == "fa") dates.Children.Add(Ui.Text(text.Jalali(date), "SecondaryText"));
        dates.Children.Add(Ui.Text(text.Gregorian(date), "SecondaryText"));
        dates.Children.Add(Ui.Text(text.Hijri(date, settings.HijriAdjustment), "SecondaryText"));
        _summary.Children.Add(dates);

        if (next is null)
        {
            _summary.Children.Add(Ui.Card(Ui.Text(text["NoPrayer"])));
        }
        else
        {
            var title = Ui.Text($"{text.Name(next.Prayer)}  {text.Time(next.Time, settings.Use24Hour)}", "OnAccentText");
            title.FontSize = 28;
            title.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            _summary.Children.Add(Ui.Card(Ui.Stack(2,
                Ui.Text(text["NextPrayer"], "OnAccentText"),
                title,
                Ui.Text(string.Format(text["Remaining"], text.Countdown(next.Time - now)), "OnAccentText")),
                "AccentCard"));
        }

        var stop = new Button { Content = text["StopAdhan"], FontFamily = Ui.Font };
        stop.Click += (_, _) => AdhanPlayer.Stop();
        _summary.Children.Add(stop);

        foreach (var time in Schedule.ForDay(settings, date))
        {
            var name = Ui.Text(text.Name(time.Prayer), "BodyTextBlockStyle");
            var value = Ui.Text(text.Time(time.Time, settings.Use24Hour), "BodyStrongTextBlockStyle");
            var current = next is not null && next.Prayer == time.Prayer && next.Time == time.Time;
            var card = Ui.Card(Ui.Pair(name, value), current ? "HighlightRow" : "Card");
            card.Padding = new Thickness(current ? 15 : 16, 8, current ? 15 : 16, 8);
            _list.Children.Add(card);
        }
    }
}
