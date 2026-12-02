namespace Adhan.Core;

public enum Prayer { Fajr, Sunrise, Dhuhr, Asr, Sunset, Maghrib, Isha, Midnight }

public enum AsrSchool { Standard, Hanafi }

public enum HighLatitudeRule { None, NightMiddle, OneSeventh, AngleBased }

/// <summary>Twilight parameters of a calculation authority. Angles are degrees below the horizon.</summary>
public sealed record CalculationMethod(
    string Id,
    string Name,
    double FajrAngle,
    double IshaAngle,
    int IshaMinutesAfterMaghrib = 0,
    double MaghribAngle = 0,
    bool JafariMidnight = false)
{
    // Minute corrections published by the authority itself.
    public IReadOnlyDictionary<Prayer, int> Offsets { get; init; } = new Dictionary<Prayer, int>();

    public static readonly IReadOnlyList<CalculationMethod> All =
    [
        new("MWL", "Muslim World League", 18, 17),
        new("ISNA", "Islamic Society of North America", 15, 15),
        new("Egypt", "Egyptian General Authority of Survey", 19.5, 17.5),
        new("Makkah", "Umm al-Qura, Makkah", 18.5, 0, IshaMinutesAfterMaghrib: 90),
        new("Karachi", "University of Islamic Sciences, Karachi", 18, 18),
        new("Tehran", "Institute of Geophysics, University of Tehran", 17.7, 14, MaghribAngle: 4.5, JafariMidnight: true),
        new("Jafari", "Shia Ithna-Ashari, Leva Institute, Qom", 16, 14, MaghribAngle: 4, JafariMidnight: true),
        new("Gulf", "Gulf Region", 19.5, 0, IshaMinutesAfterMaghrib: 90),
        new("Dubai", "Dubai", 18.2, 18.2),
        new("Kuwait", "Kuwait", 18, 17.5),
        new("Qatar", "Qatar", 18, 0, IshaMinutesAfterMaghrib: 90),
        new("Turkey", "Diyanet, Turkey", 18, 17)
        {
            Offsets = new Dictionary<Prayer, int>
            {
                [Prayer.Sunrise] = -7, [Prayer.Dhuhr] = 5, [Prayer.Asr] = 4, [Prayer.Maghrib] = 7,
            },
        },
        new("Singapore", "Singapore, Malaysia, Indonesia", 20, 18),
        new("France", "Union of Islamic Organisations of France", 12, 12),
        new("Russia", "Spiritual Administration of Muslims of Russia", 16, 15),
        new("Morocco", "Morocco", 19, 17),
    ];

    public static CalculationMethod ById(string? id) => All.FirstOrDefault(m => m.Id == id) ?? All[0];

    /// <summary>Most common authority for an ISO country code; the user can always override.</summary>
    public static string SuggestedFor(string countryCode) => countryCode.ToUpperInvariant() switch
    {
        "IR" => "Tehran",
        "SA" or "YE" => "Makkah",
        "EG" or "SD" or "LY" or "SY" or "LB" => "Egypt",
        "PK" or "IN" or "BD" or "AF" => "Karachi",
        "US" or "CA" => "ISNA",
        "AE" => "Dubai",
        "KW" => "Kuwait",
        "QA" => "Qatar",
        "OM" or "BH" => "Gulf",
        "TR" => "Turkey",
        "SG" or "MY" or "ID" or "BN" => "Singapore",
        "FR" => "France",
        "RU" => "Russia",
        "MA" => "Morocco",
        _ => "MWL",
    };
}
