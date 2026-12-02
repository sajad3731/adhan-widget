using Adhan.App.Services;
using Adhan.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Adhan.App.Views;

public sealed class TodayView : StackPanel
{
    public TodayView() => Spacing = 8;

    public void Render()
    {
        var settings = AppState.Settings;
        var text = AppState.Text;
        var now = DateTimeOffset.Now;
        var date = Schedule.Today(settings, now);
        var next = Schedule.Next(settings, now);

        Children.Clear();

        if (!settings.HasLocation)
            Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Message = text["ChooseLocation"] });

        var dates = new List<string> { text.Gregorian(date), text.Hijri(date, settings.HijriAdjustment) };
        if (text.Language == "fa") dates.Insert(0, text.Jalali(date));
        Children.Add(Ui.Stack(2,
            Ui.Text(settings.CityName, "TitleTextBlockStyle"),
            Ui.Text(string.Join("  •  ", dates), "SecondaryText")));

        if (next is null)
        {
            Children.Add(Ui.Card(Ui.Text(text["NoPrayer"])));
        }
        else
        {
            var title = Ui.Text($"{text.Name(next.Prayer)}  {text.Time(next.Time, settings.Use24Hour)}", "OnAccentText");
            title.FontSize = 32;
            title.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            Children.Add(Ui.Card(Ui.Stack(4,
                Ui.Text(text["NextPrayer"], "OnAccentText"),
                title,
                Ui.Text(string.Format(text["Remaining"], text.Countdown(next.Time - now)), "OnAccentText")),
                "AccentCard"));
        }

        foreach (var time in Schedule.ForDay(settings, date))
        {
            var name = Ui.Text(text.Name(time.Prayer), "BodyTextBlockStyle");
            var value = Ui.Text(text.Time(time.Time, settings.Use24Hour), "BodyStrongTextBlockStyle");
            var current = next is not null && next.Prayer == time.Prayer && next.Time == time.Time;
            var card = Ui.Card(Ui.Pair(name, value), current ? "HighlightRow" : "Card");
            if (current) card.Padding = new Thickness(15, 11, 15, 11);
            Children.Add(card);
        }

        var stop = new Button { Content = text["StopAdhan"] };
        stop.Click += (_, _) => AdhanPlayer.Stop();
        Children.Add(stop);
    }
}
