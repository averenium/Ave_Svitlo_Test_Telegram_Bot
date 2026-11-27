namespace AVE.ElectricityBot.Services.Dashboard;

/// <summary>
/// Київський час: графіки (хвилини від місцевої півночі) і доби дашборда рахуються в ньому
/// </summary>
public static class KyivTime
{
    public static readonly TimeZoneInfo Zone = Find();

    /// <summary>
    /// UTC-момент місцевої півночі дати
    /// </summary>
    public static DateTime DayStartUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Zone);

    /// <summary>
    /// Місцевий час у UTC
    /// </summary>
    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    /// <summary>
    /// Місцева дата UTC-моменту
    /// </summary>
    public static DateOnly DateOf(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone));

    private static TimeZoneInfo Find()
    {
        foreach (var id in new[] { "Europe/Kyiv", "Europe/Kiev", "FLE Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
                return tz;
        }

        return TimeZoneInfo.Utc;
    }
}
