using System.Globalization;

namespace Adhan.Core;

/// <summary>Runtime-switchable English, Persian and Arabic texts and formats.</summary>
public sealed class Localizer(string language)
{
    public string Language { get; } = language is "fa" or "ar" ? language : "en";

    public bool IsRightToLeft => Language != "en";

    private int Column => Language switch { "fa" => 1, "ar" => 2, _ => 0 };

    public string this[string key] => Texts.TryGetValue(key, out var row) ? row[Column] : key;

    public string Name(Prayer prayer) => this[prayer.ToString()];

    public string Digits(string value)
    {
        if (Language == "en") return value;
        var zero = Language == "fa" ? '۰' : '٠';
        return string.Create(value.Length, value, (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
                span[i] = char.IsAsciiDigit(source[i]) ? (char)(zero + source[i] - '0') : source[i];
        });
    }

    public string Time(DateTimeOffset time, bool use24Hour)
    {
        if (use24Hour) return Digits(time.ToString("HH:mm", CultureInfo.InvariantCulture));
        var suffix = time.Hour < 12 ? this["AM"] : this["PM"];
        return Digits(time.ToString("h:mm", CultureInfo.InvariantCulture)) + " " + suffix;
    }

    public string Countdown(TimeSpan span)
    {
        var minutes = (int)Math.Ceiling(Math.Max(0, span.TotalMinutes));
        return Digits($"{minutes / 60}:{minutes % 60:00}");
    }

    public string Gregorian(DateOnly date) => Language switch
    {
        "fa" => Digits($"{date.Day} {GregorianFa[date.Month - 1]} {date.Year}"),
        "ar" => Digits($"{date.Day} {GregorianAr[date.Month - 1]} {date.Year}"),
        _ => date.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture),
    };

    public string Hijri(DateOnly date, int adjustment)
    {
        var (year, month, day) = Dates.Hijri(date, adjustment);
        var names = Language == "en" ? HijriEn : HijriAr;
        return Digits($"{day} {names[month - 1]} {year}");
    }

    public string Jalali(DateOnly date)
    {
        var (year, month, day) = Dates.Jalali(date);
        var names = Language == "en" ? JalaliEn : JalaliFa;
        return Digits($"{day} {names[month - 1]} {year}");
    }

    private static readonly string[] HijriEn =
        ["Muharram", "Safar", "Rabi al-Awwal", "Rabi al-Thani", "Jumada al-Ula", "Jumada al-Akhirah",
         "Rajab", "Shaban", "Ramadan", "Shawwal", "Dhu al-Qadah", "Dhu al-Hijjah"];
    private static readonly string[] HijriAr =
        ["محرم", "صفر", "ربیع الأول", "ربیع الآخر", "جمادى الأولى", "جمادى الآخرة",
         "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة"];
    private static readonly string[] JalaliEn =
        ["Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar",
         "Mehr", "Aban", "Azar", "Dey", "Bahman", "Esfand"];
    private static readonly string[] JalaliFa =
        ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
         "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];
    private static readonly string[] GregorianFa =
        ["ژانویه", "فوریه", "مارس", "آوریل", "مه", "ژوئن",
         "ژوئیه", "اوت", "سپتامبر", "اکتبر", "نوامبر", "دسامبر"];
    private static readonly string[] GregorianAr =
        ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو",
         "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];

    // key: English, Persian, Arabic
    public static readonly IReadOnlyDictionary<string, string[]> Texts = new Dictionary<string, string[]>
    {
        ["AppName"] = ["Prayer Times", "اوقات شرعی", "مواقيت الصلاة"],
        ["Fajr"] = ["Fajr", "اذان صبح", "الفجر"],
        ["Sunrise"] = ["Sunrise", "طلوع آفتاب", "الشروق"],
        ["Dhuhr"] = ["Dhuhr", "اذان ظهر", "الظهر"],
        ["Asr"] = ["Asr", "عصر", "العصر"],
        ["Sunset"] = ["Sunset", "غروب آفتاب", "الغروب"],
        ["Maghrib"] = ["Maghrib", "اذان مغرب", "المغرب"],
        ["Isha"] = ["Isha", "عشا", "العشاء"],
        ["Midnight"] = ["Midnight", "نیمه‌شب شرعی", "منتصف الليل"],
        ["AM"] = ["AM", "ق.ظ", "ص"],
        ["PM"] = ["PM", "ب.ظ", "م"],
        ["Today"] = ["Today", "امروز", "اليوم"],
        ["Settings"] = ["Settings", "تنظیمات", "الإعدادات"],
        ["NextPrayer"] = ["Next prayer", "نماز بعدی", "الصلاة القادمة"],
        ["Remaining"] = ["{0} remaining", "{0} مانده", "متبقي {0}"],
        ["NoPrayer"] = ["Times cannot be calculated here today", "امروز محاسبه اوقات در این مکان ممکن نیست", "تعذر حساب المواقيت في هذا المكان اليوم"],
        ["ChooseLocation"] = ["Choose your location in Settings", "موقعیت خود را در تنظیمات انتخاب کنید", "اختر موقعك من الإعدادات"],
        ["Location"] = ["Location", "موقعیت مکانی", "الموقع"],
        ["SearchCity"] = ["Search for a city", "جستجوی شهر", "ابحث عن مدينة"],
        ["Detect"] = ["Use my current location", "استفاده از موقعیت فعلی", "استخدم موقعي الحالي"],
        ["DetectFailed"] = ["Location is unavailable. Check Windows location settings.", "موقعیت در دسترس نیست. تنظیمات مکان ویندوز را بررسی کنید.", "الموقع غير متاح. تحقق من إعدادات الموقع في ويندوز."],
        ["Coordinates"] = ["Coordinates", "مختصات", "الإحداثيات"],
        ["Latitude"] = ["Latitude", "عرض جغرافیایی", "خط العرض"],
        ["Longitude"] = ["Longitude", "طول جغرافیایی", "خط الطول"],
        ["TimeZone"] = ["Time zone", "منطقه زمانی", "المنطقة الزمنية"],
        ["Calculation"] = ["Calculation", "محاسبه", "الحساب"],
        ["Method"] = ["Calculation method", "روش محاسبه", "طريقة الحساب"],
        ["AsrSchool"] = ["Asr method", "روش محاسبه عصر", "مذهب العصر"],
        ["Standard"] = ["Standard", "استاندارد", "الجمهور"],
        ["Hanafi"] = ["Hanafi", "حنفی", "الحنفي"],
        ["HighLatitude"] = ["High latitude rule", "قاعده عرض‌های بالا", "قاعدة خطوط العرض العليا"],
        ["None"] = ["None", "هیچ‌کدام", "بدون"],
        ["NightMiddle"] = ["Middle of the night", "نیمه شب", "منتصف الليل"],
        ["OneSeventh"] = ["One seventh of the night", "یک‌هفتم شب", "سُبع الليل"],
        ["AngleBased"] = ["Angle based", "بر پایه زاویه", "حسب الزاوية"],
        ["Offsets"] = ["Manual correction (minutes)", "تصحیح دستی (دقیقه)", "تعديل يدوي (بالدقائق)"],
        ["HijriAdjustment"] = ["Hijri date adjustment (days)", "تصحیح تاریخ قمری (روز)", "تعديل التاريخ الهجري (بالأيام)"],
        ["Notifications"] = ["Adhan and notifications", "اذان و اعلان‌ها", "الأذان والإشعارات"],
        ["Adhan"] = ["Adhan", "اذان", "الأذان"],
        ["Notify"] = ["Notification", "اعلان", "إشعار"],
        ["Reminder"] = ["Reminder before prayer (minutes, 0 is off)", "یادآوری پیش از وقت (دقیقه، ۰ خاموش)", "تذكير قبل الصلاة (بالدقائق، ٠ للإيقاف)"],
        ["ReminderText"] = ["{0} in {1} minutes", "{1} دقیقه تا {0}", "{0} بعد {1} دقيقة"],
        ["TimeFor"] = ["It is time for {0}", "وقت {0} است", "حان وقت {0}"],
        ["AdhanFile"] = ["Adhan audio", "صدای اذان", "صوت الأذان"],
        ["FajrAdhanFile"] = ["Fajr Adhan audio (optional)", "صدای اذان صبح (اختیاری)", "صوت أذان الفجر (اختياري)"],
        ["DefaultSound"] = ["No file selected: Windows sound", "فایلی انتخاب نشده: صدای ویندوز", "لم يُختر ملف: صوت ويندوز"],
        ["Browse"] = ["Browse", "انتخاب فایل", "استعراض"],
        ["Clear"] = ["Clear", "پاک کردن", "مسح"],
        ["Test"] = ["Play", "پخش", "تشغيل"],
        ["Stop"] = ["Stop", "توقف", "إيقاف"],
        ["StopAdhan"] = ["Stop Adhan", "توقف اذان", "إيقاف الأذان"],
        ["PlaybackFailed"] = ["The audio file could not be played", "فایل صوتی پخش نشد", "تعذر تشغيل الملف الصوتي"],
        ["Volume"] = ["Volume", "بلندی صدا", "مستوى الصوت"],
        ["General"] = ["General", "عمومی", "عام"],
        ["Language"] = ["Language", "زبان", "اللغة"],
        ["Use24Hour"] = ["24-hour clock", "ساعت ۲۴ ساعته", "نظام ٢٤ ساعة"],
        ["DesktopWidget"] = ["Desktop widget", "ویجت دسکتاپ", "أداة سطح المكتب"],
        ["ShowWidget"] = ["Show desktop widget", "نمایش ویجت دسکتاپ", "إظهار أداة سطح المكتب"],
        ["OnTop"] = ["Keep on top", "همیشه روی پنجره‌ها", "البقاء في المقدمة"],
        ["Startup"] = ["Start with Windows", "اجرا همراه ویندوز", "التشغيل مع ويندوز"],
        ["StartupBlocked"] = ["Windows has startup disabled for this app. Enable it in Windows Settings.", "اجرای خودکار در ویندوز غیرفعال است. از تنظیمات ویندوز فعال کنید.", "التشغيل التلقائي معطل. فعّله من إعدادات ويندوز."],
        ["About"] = ["About", "درباره", "حول"],
        ["Credits"] = ["City data from GeoNames (geonames.org), CC BY 4.0. Compare times with your local authority.", "داده شهرها از GeoNames (geonames.org) با مجوز CC BY 4.0. اوقات را با مرجع محلی خود مقایسه کنید.", "بيانات المدن من GeoNames (geonames.org) برخصة CC BY 4.0. قارن المواقيت مع الجهة المحلية."],
        ["Open"] = ["Open", "باز کردن", "فتح"],
        ["Exit"] = ["Exit", "خروج", "خروج"],
        ["Close"] = ["Close", "بستن", "إغلاق"],
    };
}
