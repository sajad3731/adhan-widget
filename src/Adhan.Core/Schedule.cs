using System.Globalization;

namespace Adhan.Core;

public sealed record PrayerTime(Prayer Prayer, DateTimeOffset Time);

public static class Schedule
{
    /// <summary>The prayers that are listed and announced.</summary>
    public static readonly IReadOnlyList<Prayer> Listed =
        [Prayer.Fajr, Prayer.Sunrise, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha, Prayer.Midnight];

    public static readonly IReadOnlyList<Prayer> Announced =
        [Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha];

    public static DateOnly Today(AppSettings settings, DateTimeOffset now) => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)).DateTime);

    public static IReadOnlyList<PrayerTime> ForDay(AppSettings settings, DateOnly date)
    {
        var options = new CalculationOptions(
            CalculationMethod.ById(settings.MethodId), settings.Asr, settings.HighLatitude, settings.Offsets,
            Ramadan: Dates.Hijri(date, settings.HijriAdjustment).Month == 9);
        var times = PrayerCalculator.Calculate(date, settings.Location, options);
        return Listed.Where(times.ContainsKey).Select(p => new PrayerTime(p, times[p])).ToList();
    }

    /// <summary>
    /// Announcements that fell due in (from, to]. Ones older than two minutes are dropped,
    /// so waking from sleep does not play a long past Adhan.
    /// </summary>
    public static IReadOnlyList<(PrayerTime Prayer, bool Reminder)> Due(
        AppSettings settings, DateTimeOffset from, DateTimeOffset to)
    {
        var earliest = to.AddMinutes(-2) > from ? to.AddMinutes(-2) : from;
        var today = Today(settings, to);
        var lead = TimeSpan.FromMinutes(settings.ReminderMinutes);
        var due = new List<(PrayerTime, bool)>();

        foreach (var time in Enumerable.Range(-1, 3).SelectMany(i => ForDay(settings, today.AddDays(i))))
        {
            if (!Announced.Contains(time.Prayer)) continue;
            if (time.Time > earliest && time.Time <= to) due.Add((time, false));
            var reminder = time.Time - lead;
            if (lead > TimeSpan.Zero && reminder > earliest && reminder <= to) due.Add((time, true));
        }
        return due;
    }

    /// <summary>Next announced prayer strictly after <paramref name="now"/>; null in polar conditions.</summary>
    public static PrayerTime? Next(AppSettings settings, DateTimeOffset now)
    {
        var today = Today(settings, now);
        return Enumerable.Range(-1, 4)
            .SelectMany(i => ForDay(settings, today.AddDays(i)))
            .Where(t => Announced.Contains(t.Prayer) && t.Time > now)
            .MinBy(t => t.Time);
    }
}

public static class Dates
{
    public static (int Year, int Month, int Day) Hijri(DateOnly date, int adjustment)
    {
        var calendar = new UmAlQuraCalendar();
        var value = date.AddDays(adjustment).ToDateTime(new TimeOnly(12, 0));
        return (calendar.GetYear(value), calendar.GetMonth(value), calendar.GetDayOfMonth(value));
    }

    public static (int Year, int Month, int Day) Jalali(DateOnly date)
    {
        var calendar = new PersianCalendar();
        var value = date.ToDateTime(new TimeOnly(12, 0));
        return (calendar.GetYear(value), calendar.GetMonth(value), calendar.GetDayOfMonth(value));
    }
}
