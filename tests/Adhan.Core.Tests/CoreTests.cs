using Adhan.Core;
using Xunit;

namespace Adhan.Core.Tests;

public class CoreTests
{
    private static readonly GeoLocation Greenwich = new(51.4769, 0, 0, "UTC");
    private static readonly GeoLocation Tehran = new(35.6944, 51.4215, 1179, "Asia/Tehran");

    private static IReadOnlyDictionary<Prayer, DateTimeOffset> Times(
        DateOnly date, GeoLocation location, string method = "MWL", AsrSchool asr = AsrSchool.Standard) =>
        PrayerCalculator.Calculate(date, location, new CalculationOptions(CalculationMethod.ById(method), asr));

    private static void Near(string expected, DateTimeOffset actual, int minutes) =>
        Assert.InRange((actual.TimeOfDay - TimeSpan.Parse(expected)).TotalMinutes, -minutes, minutes);

    // Solar noon at longitude 0 follows the published equation of time.
    [Theory]
    [InlineData(2026, 11, 3, "11:44")]
    [InlineData(2026, 2, 11, "12:14")]
    public void Noon_follows_equation_of_time(int y, int m, int d, string expected) =>
        Near(expected, Times(new DateOnly(y, m, d), Greenwich)[Prayer.Dhuhr], 1);

    // Almanac sunrise and sunset for London at the June solstice (UTC).
    [Fact]
    public void Solstice_sunrise_and_sunset_match_almanac()
    {
        var times = Times(new DateOnly(2026, 6, 21), Greenwich);
        Near("03:43", times[Prayer.Sunrise], 2);
        Near("20:21", times[Prayer.Sunset], 2);
    }

    [Theory]
    [InlineData("Tehran")]
    [InlineData("MWL")]
    [InlineData("Makkah")]
    public void Prayers_are_in_order(string method)
    {
        var t = Times(new DateOnly(2026, 12, 2), Tehran, method);
        Prayer[] order = [Prayer.Fajr, Prayer.Sunrise, Prayer.Dhuhr, Prayer.Asr, Prayer.Sunset, Prayer.Maghrib, Prayer.Isha, Prayer.Midnight];
        for (var i = 1; i < order.Length; i++)
            Assert.True(t[order[i - 1]] <= t[order[i]], $"{order[i - 1]} after {order[i]}");
    }

    [Fact]
    public void Times_use_the_zone_of_the_location() =>
        Assert.Equal(TimeSpan.FromHours(3.5), Times(new DateOnly(2026, 12, 2), Tehran, "Tehran")[Prayer.Dhuhr].Offset);

    [Fact]
    public void Makkah_isha_is_ninety_minutes_after_maghrib()
    {
        var t = Times(new DateOnly(2026, 12, 2), Tehran, "Makkah");
        Assert.Equal(90, (t[Prayer.Isha] - t[Prayer.Maghrib]).TotalMinutes, 1.0);
    }

    [Fact]
    public void Hanafi_asr_is_later()
    {
        var date = new DateOnly(2026, 12, 2);
        Assert.True(Times(date, Tehran, asr: AsrSchool.Hanafi)[Prayer.Asr] > Times(date, Tehran)[Prayer.Asr]);
    }

    [Fact]
    public void High_latitude_rule_fills_missing_twilight()
    {
        var oslo = new GeoLocation(59.91, 10.75, 0, "Europe/Oslo");
        var t = Times(new DateOnly(2026, 6, 21), oslo);
        Assert.True(t.ContainsKey(Prayer.Fajr));
        Assert.True(t.ContainsKey(Prayer.Isha));
    }

    [Fact]
    public void Polar_day_omits_sunrise_without_throwing()
    {
        var svalbard = new GeoLocation(78.22, 15.65, 0, "Arctic/Longyearbyen");
        var t = Times(new DateOnly(2026, 6, 21), svalbard);
        Assert.False(t.ContainsKey(Prayer.Sunrise));
        Assert.True(t.ContainsKey(Prayer.Dhuhr));
    }

    [Fact]
    public void Next_prayer_rolls_over_to_tomorrow()
    {
        var settings = new AppSettings();
        var lateEvening = new DateTimeOffset(2026, 12, 2, 23, 30, 0, TimeSpan.FromHours(3));
        var next = Schedule.Next(settings, lateEvening)!;
        Assert.Equal(Prayer.Fajr, next.Prayer);
        Assert.Equal(3, next.Time.Day);
    }

    [Fact]
    public void Due_fires_once_and_skips_stale_prayers()
    {
        var settings = new AppSettings { ReminderMinutes = 10 };
        var dhuhr = Schedule.ForDay(settings, new DateOnly(2026, 12, 2)).Single(t => t.Prayer == Prayer.Dhuhr).Time;

        Assert.Single(Schedule.Due(settings, dhuhr.AddSeconds(-1), dhuhr));
        Assert.Empty(Schedule.Due(settings, dhuhr, dhuhr.AddSeconds(1)));
        Assert.Empty(Schedule.Due(settings, dhuhr.AddHours(-1), dhuhr.AddMinutes(30)));
        Assert.True(Schedule.Due(settings, dhuhr.AddMinutes(-11), dhuhr.AddMinutes(-10)).Single().Reminder);
    }

    [Theory]
    [InlineData("tehran", "IR")]
    [InlineData("تهران", "IR")]
    [InlineData("london", "GB")]
    [InlineData("jakarta", "ID")]
    public void City_search_finds_cities_worldwide(string query, string country) =>
        Assert.Equal(country, CityDatabase.Search(query)[0].CountryCode);

    [Fact]
    public void Every_city_time_zone_is_known()
    {
        var unknown = CityDatabase.All.Select(c => c.TimeZoneId).Distinct()
            .Where(id => !TimeZoneInfo.TryFindSystemTimeZoneById(id, out _)).ToList();
        Assert.Empty(unknown);
    }

    [Fact]
    public void Every_text_has_three_languages() =>
        Assert.All(Localizer.Texts, t => Assert.Equal(3, t.Value.Count(v => v.Length > 0)));

    [Fact]
    public void Dates_convert_to_jalali() =>
        Assert.Equal((1405, 1, 1), Dates.Jalali(new DateOnly(2026, 3, 21)));

    [Fact]
    public void Settings_round_trip()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        var settings = new AppSettings { Language = "fa", Offsets = { [Prayer.Fajr] = 2 } };
        settings.Save(path);
        var loaded = AppSettings.Load(path);
        Assert.Equal("fa", loaded.Language);
        Assert.Equal(2, loaded.Offsets[Prayer.Fajr]);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}
