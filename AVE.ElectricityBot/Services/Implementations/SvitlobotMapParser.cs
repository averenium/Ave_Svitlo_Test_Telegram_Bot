using System.Globalization;
using System.Text.RegularExpressions;
using AVE.ElectricityBot.Data.Entities;

namespace AVE.ElectricityBot.Services.Implementations;

/// <summary>
/// Точка моніторингу з фіду svitlobot getChannelsForMap
/// </summary>
public sealed record SvitlobotPoint(
    string ChannelId,
    LightStatus Status,
    DateTime? StatusSince,
    string Address,
    string? City,
    string? Street,
    double Latitude,
    double Longitude,
    int? Subscribers,
    string? GroupName,
    int? DsoId,
    string? GroupRaw);

/// <summary>
/// Розбір фіду https://api.svitlobot.in.ua/website/getChannelsForMap (його ж показує ggswatch.com).
/// Формат: один рядок на точку, поля розділені ";&amp;&amp;&amp;;":
/// <code>
/// [0] -1 | [1] статус (1 є, 2 немає, 3 невідомо) | [2] з якого часу, ISO 8601 |
/// [3] "Місто -> адреса" | [4] канал | [5] підписники | [6] lat | [7] lng |
/// [8] ? | [9] група ("Дніпро (ДТЕК) — група 5.1" або "-") | [10] ? | [11] сусідні адреси
/// </code>
/// </summary>
public static partial class SvitlobotMapParser
{
    public const int DtekDsoId = 301;
    public const int CekDsoId = 303;

    private const string FieldSeparator = ";&&&;";
    private const int MinFields = 8;

    private static readonly string[] AddressSeparators = ["->", " - "];

    private static readonly string[] LocalTimeFormats =
    [
        "d.M.yyyy H:mm", "d.M.yyyy H:mm:ss", "d.M.yyyy, H:mm:ss", "yyyy-M-d H:mm", "yyyy-M-d H:mm:ss",
    ];

    private static readonly TimeZoneInfo KyivTimeZone = FindKyivTimeZone();

    [GeneratedRegex(@"(?<![\d.])(\d{1,2}\.\d{1,2})(?![\d.])")]
    private static partial Regex GroupRegex();

    /// <summary>
    /// Розібрати весь фід. Некоректні рядки пропускаються.
    /// </summary>
    public static List<SvitlobotPoint> Parse(string feed)
    {
        var result = new List<SvitlobotPoint>();
        if (string.IsNullOrEmpty(feed))
            return result;

        foreach (var line in feed.Split('\n'))
        {
            var point = ParseLine(line);
            if (point is not null)
                result.Add(point);
        }

        return result;
    }

    /// <summary>
    /// Розібрати один рядок фіду. Повертає null, якщо рядок не схожий на точку.
    /// </summary>
    public static SvitlobotPoint? ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        var fields = line.TrimEnd('\r').Split(FieldSeparator);
        if (fields.Length < MinFields)
            return null;

        var channelId = fields[4].Trim().TrimStart('@');
        if (channelId.Length == 0)
            return null;

        if (!TryParseCoordinate(fields[6], out var lat) || !TryParseCoordinate(fields[7], out var lng))
            return null;

        var address = fields[3].Trim();
        var (city, street) = SplitAddress(address);

        var groupRaw = fields.Length > 9 ? NullIfEmpty(fields[9]) : null;

        return new SvitlobotPoint(
            ChannelId: channelId,
            Status: ParseStatus(fields[1]),
            StatusSince: ParseTimestamp(fields[2]),
            Address: address,
            City: city,
            Street: street,
            Latitude: lat,
            Longitude: lng,
            Subscribers: int.TryParse(fields[5].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var subs) ? subs : null,
            GroupName: ParseGroupName(groupRaw),
            DsoId: ParseDsoId(groupRaw),
            GroupRaw: groupRaw);
    }

    /// <summary>
    /// Чи належить точка до населеного пункту (порівняння назв без регістру,
    /// з урахуванням латинської "i" замість "і" та префіксів "м." / "місто").
    /// </summary>
    public static bool IsInCity(SvitlobotPoint point, string city) =>
        point.City is not null && NormalizeCity(point.City) == NormalizeCity(city);

    internal static LightStatus ParseStatus(string raw) => raw.Trim() switch
    {
        "1" => LightStatus.On,
        "2" => LightStatus.Off,
        _ => LightStatus.Unknown,
    };

    /// <summary>
    /// Час у фіді — ISO 8601 зі зсувом. Про всяк випадок підтримуємо й "dd.MM.yyyy HH:mm[:ss]"
    /// без зсуву (так його розбирає ggswatch) — трактуємо як київський час.
    /// </summary>
    internal static DateTime? ParseTimestamp(string raw)
    {
        var value = raw.Trim();
        if (value.Length == 0)
            return null;

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto)
            && HasExplicitOffset(value))
        {
            return dto.UtcDateTime;
        }

        if (DateTime.TryParseExact(value, LocalTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var local)
            || DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out local))
        {
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), KyivTimeZone);
        }

        return null;
    }

    internal static string? ParseGroupName(string? groupRaw)
    {
        if (groupRaw is null)
            return null;

        var match = GroupRegex().Match(groupRaw);
        return match.Success ? match.Groups[1].Value : null;
    }

    internal static int? ParseDsoId(string? groupRaw)
    {
        if (groupRaw is null)
            return null;

        var upper = groupRaw.ToUpperInvariant();
        if (upper.Contains("ДТЕК") || upper.Contains("DTEK"))
            return DtekDsoId;
        if (upper.Contains("ЦЕК") || upper.Contains("CEK"))
            return CekDsoId;
        return null;
    }

    internal static (string? City, string? Street) SplitAddress(string address)
    {
        if (address.Length == 0)
            return (null, null);

        foreach (var separator in AddressSeparators)
        {
            var idx = address.IndexOf(separator, StringComparison.Ordinal);
            if (idx > 0)
                return (NullIfEmpty(address[..idx]), NullIfEmpty(address[(idx + separator.Length)..]));
        }

        var comma = address.IndexOf(',');
        if (comma > 0)
            return (NullIfEmpty(address[..comma]), NullIfEmpty(address[(comma + 1)..]));

        return (null, address);
    }

    internal static string NormalizeCity(string city)
    {
        var value = city.Trim().ToLowerInvariant().Replace('i', 'і');
        foreach (var prefix in new[] { "місто ", "м. ", "м.", "м " })
        {
            if (value.StartsWith(prefix, StringComparison.Ordinal))
            {
                value = value[prefix.Length..].TrimStart();
                break;
            }
        }

        return value;
    }

    private static bool TryParseCoordinate(string raw, out double value) =>
        double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && value != 0 && double.IsFinite(value);

    private static bool HasExplicitOffset(string value)
    {
        var timeStart = value.IndexOfAny(['T', ' ']);
        if (timeStart < 0)
            return false;
        var time = value[timeStart..];
        return time.EndsWith('Z') || time.Contains('+') || time.LastIndexOf('-') > 0;
    }

    private static string? NullIfEmpty(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length == 0 || trimmed == "-" ? null : trimmed;
    }

    private static TimeZoneInfo FindKyivTimeZone()
    {
        foreach (var id in new[] { "Europe/Kyiv", "Europe/Kiev", "FLE Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
                return tz;
        }

        return TimeZoneInfo.Utc;
    }
}
