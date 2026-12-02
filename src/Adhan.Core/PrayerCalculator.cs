namespace Adhan.Core;

public sealed record GeoLocation(double Latitude, double Longitude, double Elevation, string TimeZoneId);

public sealed record CalculationOptions(
    CalculationMethod Method,
    AsrSchool Asr = AsrSchool.Standard,
    HighLatitudeRule HighLatitude = HighLatitudeRule.AngleBased,
    IReadOnlyDictionary<Prayer, int>? UserOffsets = null,
    bool Ramadan = false);

/// <summary>
/// Astronomical prayer time calculation (low precision solar position, good to about a minute).
/// </summary>
public static class PrayerCalculator
{
    private const double Horizon = 0.833;

    /// <summary>
    /// Times of one civil day at a location. A prayer is absent when the sun never reaches
    /// the required position (polar day or night).
    /// </summary>
    public static IReadOnlyDictionary<Prayer, DateTimeOffset> Calculate(
        DateOnly date, GeoLocation location, CalculationOptions options)
    {
        var method = options.Method;
        var lat = location.Latitude;
        var julian = date.ToDateTime(new TimeOnly(0, 0)).ToOADate() + 2415018.5 - location.Longitude / 360.0;

        // Hours in local mean solar time.
        double Noon(double guess) => Fix(12 - Sun(julian + guess / 24).EquationOfTime, 24);

        double AtDepression(double angle, double guess, bool beforeNoon)
        {
            var t = guess;
            for (var i = 0; i < 3 && !double.IsNaN(t); i++)
            {
                var decl = Sun(julian + t / 24).Declination;
                var cos = (-Sin(angle) - Sin(decl) * Sin(lat)) / (Cos(decl) * Cos(lat));
                if (cos is < -1 or > 1) return double.NaN;
                var arc = Math.Acos(cos) * 180 / Math.PI / 15;
                t = Noon(t) + (beforeNoon ? -arc : arc);
            }
            return t;
        }

        double AsrTime()
        {
            var factor = options.Asr == AsrSchool.Hanafi ? 2 : 1;
            var decl = Sun(julian + 15.0 / 24).Declination;
            var altitude = Math.Atan(1 / (factor + Math.Tan(Math.Abs(lat - decl) * Math.PI / 180))) * 180 / Math.PI;
            return AtDepression(-altitude, 15, beforeNoon: false);
        }

        var rise = Horizon + 0.0347 * Math.Sqrt(Math.Max(0, location.Elevation));
        var sunrise = AtDepression(rise, 6, true);
        var sunset = AtDepression(rise, 18, false);
        var fajr = AtDepression(method.FajrAngle, 5, true);
        var maghrib = method.MaghribAngle > 0 ? AtDepression(method.MaghribAngle, 18, false) : sunset;
        var isha = method.IshaMinutesAfterMaghrib > 0
            ? double.NaN
            : AtDepression(method.IshaAngle, 20, false);

        var night = Fix(sunrise - sunset, 24);
        if (options.HighLatitude != HighLatitudeRule.None && !double.IsNaN(night))
        {
            fajr = Limit(fajr, sunrise, method.FajrAngle, night, options.HighLatitude, beforeBase: true);
            if (method.IshaMinutesAfterMaghrib == 0)
                isha = Limit(isha, sunset, method.IshaAngle, night, options.HighLatitude, beforeBase: false);
            if (method.MaghribAngle > 0)
                maghrib = Limit(maghrib, sunset, method.MaghribAngle, night, options.HighLatitude, beforeBase: false);
        }

        if (method.IshaMinutesAfterMaghrib > 0)
        {
            // Umm al-Qura moves Isha to 120 minutes during Ramadan.
            var minutes = options.Ramadan && method.Id == "Makkah" ? 120 : method.IshaMinutesAfterMaghrib;
            isha = maghrib + minutes / 60.0;
        }

        var nightEnd = method.JafariMidnight ? fajr : sunrise;
        var midnight = sunset + Fix(nightEnd - sunset, 24) / 2;

        var hours = new Dictionary<Prayer, double>
        {
            [Prayer.Fajr] = fajr,
            [Prayer.Sunrise] = sunrise,
            [Prayer.Dhuhr] = Noon(12),
            [Prayer.Asr] = AsrTime(),
            [Prayer.Sunset] = sunset,
            [Prayer.Maghrib] = maghrib,
            [Prayer.Isha] = isha,
            [Prayer.Midnight] = midnight,
        };

        var zone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZoneId);
        var utcMidnight = new DateTimeOffset(date.ToDateTime(new TimeOnly(0, 0)), TimeSpan.Zero)
            .AddHours(-location.Longitude / 15);

        var result = new Dictionary<Prayer, DateTimeOffset>();
        foreach (var (prayer, value) in hours)
        {
            if (double.IsNaN(value)) continue;
            var offset = method.Offsets.GetValueOrDefault(prayer)
                + (options.UserOffsets?.GetValueOrDefault(prayer) ?? 0);
            var instant = utcMidnight.AddHours(value).AddMinutes(offset);
            // Round to the nearest minute, as published timetables do.
            instant = new DateTimeOffset(
                (instant.UtcTicks + TimeSpan.TicksPerMinute / 2) / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute,
                TimeSpan.Zero);
            result[prayer] = TimeZoneInfo.ConvertTime(instant, zone);
        }
        return result;
    }

    private static double Limit(
        double time, double baseTime, double angle, double night, HighLatitudeRule rule, bool beforeBase)
    {
        var portion = night * rule switch
        {
            HighLatitudeRule.NightMiddle => 0.5,
            HighLatitudeRule.OneSeventh => 1.0 / 7,
            _ => angle / 60,
        };
        var difference = beforeBase ? Fix(baseTime - time, 24) : Fix(time - baseTime, 24);
        if (double.IsNaN(time) || difference > portion)
            return baseTime + (beforeBase ? -portion : portion);
        return time;
    }

    private static (double Declination, double EquationOfTime) Sun(double julianDate)
    {
        var d = julianDate - 2451545.0;
        var g = Fix(357.529 + 0.98560028 * d, 360);
        var q = Fix(280.459 + 0.98564736 * d, 360);
        var l = Fix(q + 1.915 * Sin(g) + 0.020 * Sin(2 * g), 360);
        var e = 23.439 - 0.00000036 * d;
        var rightAscension = Fix(Math.Atan2(Cos(e) * Sin(l), Cos(l)) * 180 / Math.PI / 15, 24);
        var declination = Math.Asin(Sin(e) * Sin(l)) * 180 / Math.PI;
        var equation = q / 15 - rightAscension;
        if (equation > 12) equation -= 24;
        if (equation < -12) equation += 24;
        return (declination, equation);
    }

    private static double Sin(double degrees) => Math.Sin(degrees * Math.PI / 180);
    private static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180);
    private static double Fix(double value, double range) => value - range * Math.Floor(value / range);
}
