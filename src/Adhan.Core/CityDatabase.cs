using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Adhan.Core;

public sealed record City(
    string Name,
    string AsciiName,
    string[] AlternateNames,
    double Latitude,
    double Longitude,
    string CountryCode,
    long Population,
    double Elevation,
    string TimeZoneId);

/// <summary>Offline city search over GeoNames cities15000 (CC BY 4.0).</summary>
public static class CityDatabase
{
    private static readonly Lazy<IReadOnlyList<City>> Cities = new(Load);

    public static IReadOnlyList<City> All => Cities.Value;

    public static IReadOnlyList<City> Search(string query, int limit = 20)
    {
        var needle = Normalize(query);
        if (needle.Length < 2) return [];

        return All
            .Select(city => (city, rank: Rank(city, needle)))
            .Where(x => x.rank < 3)
            .OrderBy(x => x.rank)
            .ThenByDescending(x => x.city.Population)
            .Take(limit)
            .Select(x => x.city)
            .ToList();
    }

    public static City Nearest(double latitude, double longitude)
    {
        var scale = Math.Cos(latitude * Math.PI / 180);
        return All.MinBy(c =>
        {
            var dLat = c.Latitude - latitude;
            var dLng = Math.IEEERemainder(c.Longitude - longitude, 360) * scale;
            return dLat * dLat + dLng * dLng;
        })!;
    }

    private static int Rank(City city, string needle)
    {
        string[] names = [city.Name, city.AsciiName, .. city.AlternateNames];
        var best = 3;
        foreach (var name in names)
        {
            var candidate = Normalize(name);
            if (candidate == needle) return 0;
            if (candidate.StartsWith(needle, StringComparison.Ordinal)) best = Math.Min(best, 1);
            else if (candidate.Contains(needle, StringComparison.Ordinal)) best = Math.Min(best, 2);
        }
        return best;
    }

    // Arabic and Persian keyboards produce different code points for the same letters.
    private static string Normalize(string value) => value.Trim().ToLowerInvariant()
        .Replace('ي', 'ی').Replace('ك', 'ک').Replace("‌", "");

    private static IReadOnlyList<City> Load()
    {
        using var resource = typeof(CityDatabase).Assembly.GetManifestResourceStream("cities.tsv.gz")!;
        using var reader = new StreamReader(new GZipStream(resource, CompressionMode.Decompress), Encoding.UTF8);

        var cities = new List<City>(35000);
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split('\t');
            cities.Add(new City(
                f[0], f[1], f[2].Split(',', StringSplitOptions.RemoveEmptyEntries),
                double.Parse(f[3], CultureInfo.InvariantCulture),
                double.Parse(f[4], CultureInfo.InvariantCulture),
                f[5],
                long.Parse(f[6], CultureInfo.InvariantCulture),
                // GeoNames marks missing terrain data with -9999.
                double.TryParse(f[7], CultureInfo.InvariantCulture, out var e) && e > -1000 ? e : 0,
                KnownZone(f[8])));
        }
        return cities;
    }

    // Zones missing from the Windows time zone data, mapped to ones with the same civil time.
    private static string KnownZone(string id) => id switch
    {
        "America/Coyhaique" => "America/Punta_Arenas",
        "America/Ciudad_Juarez" => "America/Denver",
        "Asia/Urumqi" => "Asia/Shanghai",
        _ => id,
    };
}
