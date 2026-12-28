namespace Gezira.Core;

/// <summary>How a country works out Fajr and Isha. With no Isha angle it is fixed minutes after Maghrib (Umm al-Qura), longer in Ramadan.</summary>
public sealed record CalculationMethod(double FajrAngle, double? IshaAngle, int IshaMinutes = 0, int IshaMinutesRamadan = 0)
{
    public static readonly CalculationMethod Egypt = new(19.5, 17.5), UmmAlQura = new(18.5, null, 90, 120), Kuwait = new(18, 17.5),
        Gulf = new(18.2, 18.2), Jordan = new(18, 18), Algeria = new(18, 17), Morocco = new(19, 17), WorldLeague = new(18, 17);
}

public sealed record City(string Id, string Name, double Latitude, double Longitude, string TimeZoneId, CalculationMethod Method)
{
    public TimeZoneInfo TimeZone { get; } = TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var z) ? z : TimeZoneInfo.Local;

    public static readonly IReadOnlyList<City> All =
    [
        new("cairo", "القاهرة", 30.0444, 31.2357, "Africa/Cairo", CalculationMethod.Egypt),
        new("alexandria", "الإسكندرية", 31.2001, 29.9187, "Africa/Cairo", CalculationMethod.Egypt),
        new("mansoura", "المنصورة", 31.0409, 31.3785, "Africa/Cairo", CalculationMethod.Egypt),
        new("tanta", "طنطا", 30.7865, 31.0004, "Africa/Cairo", CalculationMethod.Egypt),
        new("portsaid", "بورسعيد", 31.2653, 32.3019, "Africa/Cairo", CalculationMethod.Egypt),
        new("suez", "السويس", 29.9668, 32.5498, "Africa/Cairo", CalculationMethod.Egypt),
        new("assiut", "أسيوط", 27.1809, 31.1837, "Africa/Cairo", CalculationMethod.Egypt),
        new("luxor", "الأقصر", 25.6872, 32.6396, "Africa/Cairo", CalculationMethod.Egypt),
        new("aswan", "أسوان", 24.0889, 32.8998, "Africa/Cairo", CalculationMethod.Egypt),
        new("makkah", "مكة", 21.4225, 39.8262, "Asia/Riyadh", CalculationMethod.UmmAlQura),
        new("madinah", "المدينة", 24.4672, 39.6111, "Asia/Riyadh", CalculationMethod.UmmAlQura),
        new("riyadh", "الرياض", 24.7136, 46.6753, "Asia/Riyadh", CalculationMethod.UmmAlQura),
        new("jeddah", "جدة", 21.4858, 39.1925, "Asia/Riyadh", CalculationMethod.UmmAlQura),
        new("kuwait", "الكويت", 29.3759, 47.9774, "Asia/Kuwait", CalculationMethod.Kuwait),
        new("dubai", "دبي", 25.2048, 55.2708, "Asia/Dubai", CalculationMethod.Gulf),
        new("amman", "عمّان", 31.9539, 35.9106, "Asia/Amman", CalculationMethod.Jordan),
        new("jerusalem", "القدس", 31.7683, 35.2137, "Asia/Jerusalem", CalculationMethod.Jordan),
        new("algiers", "الجزائر", 36.7538, 3.0588, "Africa/Algiers", CalculationMethod.Algeria),
        new("casablanca", "الدار البيضاء", 33.5731, -7.5898, "Africa/Casablanca", CalculationMethod.Morocco),
        new("istanbul", "إسطنبول", 41.0082, 28.9784, "Europe/Istanbul", CalculationMethod.WorldLeague),
    ];

    public static City Find(string? id) => All.FirstOrDefault(c => c.Id == id) ?? All[0];
}
