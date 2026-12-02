using System.Text.Json;
using System.Text.Json.Serialization;

namespace Adhan.Core;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";

    public bool HasLocation { get; set; }
    public string CityName { get; set; } = "Makkah";
    public string CountryCode { get; set; } = "SA";
    public double Latitude { get; set; } = 21.4225;
    public double Longitude { get; set; } = 39.8262;
    public double Elevation { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Riyadh";

    public string MethodId { get; set; } = "Makkah";
    public AsrSchool Asr { get; set; } = AsrSchool.Standard;
    public HighLatitudeRule HighLatitude { get; set; } = HighLatitudeRule.AngleBased;
    public Dictionary<Prayer, int> Offsets { get; set; } = [];
    public int HijriAdjustment { get; set; }

    public bool Use24Hour { get; set; } = true;
    public HashSet<Prayer> AdhanFor { get; set; } = [Prayer.Fajr, Prayer.Dhuhr, Prayer.Maghrib];
    public HashSet<Prayer> NotifyFor { get; set; } = [Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha];
    public int ReminderMinutes { get; set; }
    public string? AdhanFile { get; set; }
    public string? FajrAdhanFile { get; set; }
    public double Volume { get; set; } = 0.8;

    public bool ShowDesktopWidget { get; set; } = true;
    public bool WidgetOnTop { get; set; }
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }

    [JsonIgnore]
    public GeoLocation Location => new(Latitude, Longitude, Elevation, TimeZoneId);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings();
        }
        catch (JsonException)
        {
            // Keep the unreadable file for inspection and start from defaults.
            File.Copy(path, path + ".bad", overwrite: true);
        }
        return new AppSettings();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, path, overwrite: true);
    }
}
