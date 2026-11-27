using System.Globalization;
using AVE.ElectricityBot.Configuration;
using AVE.ElectricityBot.Data.Context;
using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AVE.ElectricityBot.Services.Implementations;

/// <summary>
/// Завантажує фід svitlobot, залишає точки потрібного міста і зберігає
/// поточний стан (light_points) та зміни стану (light_point_status_changes).
/// </summary>
public class LightPointCollectorService : ILightPointCollectorService
{
    public const string HttpClientName = "svitlobot";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DbContextOptions<PostgresDbContext> _dbOptions;
    private readonly IOptionsMonitor<LightMonitorConfiguration> _config;
    private readonly ILogger<LightPointCollectorService> _logger;

    public LightPointCollectorService(
        IHttpClientFactory httpClientFactory,
        DbContextOptions<PostgresDbContext> dbOptions,
        IOptionsMonitor<LightMonitorConfiguration> config,
        ILogger<LightPointCollectorService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _dbOptions = dbOptions;
        _config = config;
        _logger = logger;
    }

    public async Task<LightPointCollectResult> CollectAsync(CancellationToken cancellationToken = default)
    {
        var config = _config.CurrentValue;
        var (body, observedAt) = await DownloadAsync(config.SourceUrl, cancellationToken);

        var points = SvitlobotMapParser.Parse(body);

        // Окремий короткоживучий контекст: зареєстрований PostgresDbContext — singleton,
        // і паралельне використання з іншими сервісами бота небезпечне
        await using var db = new PostgresDbContext(_dbOptions);

        var overrides = await db.LightPointOverrides.AsNoTracking()
            .ToDictionaryAsync(o => o.ChannelId, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var cityPoints = ApplyOverrides(points.Where(p => SvitlobotMapParser.IsInCity(p, config.City)), overrides);

        var existing = await db.LightPoints.ToListAsync(cancellationToken);
        var merge = Merge(existing, cityPoints, observedAt, DateTime.UtcNow);

        // Стан міг повернутися до вже записаного (On з T1 -> Unknown з T1 -> On з T1):
        // такий запис уже є в історії, повторна вставка порушила б унікальний індекс і зламала весь збір
        var changes = new List<LightPointStatusChange>();
        foreach (var change in merge.Changes)
        {
            var exists = await db.LightPointStatusChanges.AnyAsync(c =>
                c.ChannelId == change.ChannelId && c.StatusSince == change.StatusSince && c.Status == change.Status,
                cancellationToken);
            if (!exists)
                changes.Add(change);
        }

        db.LightPoints.AddRange(merge.NewPoints);
        db.LightPointStatusChanges.AddRange(changes);
        await db.SaveChangesAsync(cancellationToken);

        var result = new LightPointCollectResult(points.Count, cityPoints.Count, merge.NewPoints.Count, changes.Count);
        _logger.LogInformation(
            "💡 Точки світла: у фіді {Feed}, {City}: {CityPoints}, нових {New}, змін стану {Changes}",
            result.FeedPoints, config.City, result.CityPoints, result.NewPoints, result.StatusChanges);
        return result;
    }

    /// <summary>
    /// Накласти ручні правки (light_point_overrides): приховані точки відкидаються, задана група замінює групу з фіду
    /// </summary>
    internal static List<SvitlobotPoint> ApplyOverrides(
        IEnumerable<SvitlobotPoint> points, IReadOnlyDictionary<string, LightPointOverride> overrides)
    {
        var result = new List<SvitlobotPoint>();
        foreach (var point in points)
        {
            if (!overrides.TryGetValue(point.ChannelId, out var o))
            {
                result.Add(point);
                continue;
            }

            if (o.Hidden)
                continue;

            if (o.GroupId is { } groupId)
            {
                var (dsoId, name) = OutageGroup.Decode(groupId);
                result.Add(point with { GroupName = name, DsoId = dsoId });
            }
            else
            {
                result.Add(point);
            }
        }

        return result;
    }

    /// <summary>
    /// Оновити наявні точки (вони змінюються in-place) і повернути нові точки та записи історії.
    /// Запис історії з'являється для нової точки та при зміні статусу або часу «з якого».
    /// </summary>
    internal static LightPointMergeResult Merge(
        IEnumerable<LightPoint> existing,
        IEnumerable<SvitlobotPoint> incoming,
        DateTime observedAt,
        DateTime now)
    {
        var byChannel = new Dictionary<string, LightPoint>(StringComparer.OrdinalIgnoreCase);
        foreach (var point in existing)
            byChannel.TryAdd(point.ChannelId, point);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newPoints = new List<LightPoint>();
        var changes = new List<LightPointStatusChange>();

        foreach (var src in incoming)
        {
            if (!seen.Add(src.ChannelId))
                continue;

            if (!byChannel.TryGetValue(src.ChannelId, out var point))
            {
                point = new LightPoint
                {
                    ChannelId = src.ChannelId,
                    FirstSeenAt = now,
                    Status = src.Status,
                    StatusSince = src.StatusSince ?? observedAt,
                };
                Apply(point, src, observedAt, now);
                newPoints.Add(point);
                changes.Add(ToChange(point, observedAt));
                continue;
            }

            // Застарілий знімок (CDN може віддати stale-копію): не відкочуємо стан назад
            if (src.StatusSince is { } srcSince && srcSince < point.StatusSince)
            {
                point.LastSeenAt = now;
                continue;
            }

            var since = src.StatusSince ?? (point.Status == src.Status ? point.StatusSince : observedAt);
            var changed = point.Status != src.Status || point.StatusSince != since;

            point.Status = src.Status;
            point.StatusSince = since;
            Apply(point, src, observedAt, now);

            if (changed)
                changes.Add(ToChange(point, observedAt));
        }

        return new LightPointMergeResult(newPoints, changes);
    }

    private static void Apply(LightPoint point, SvitlobotPoint src, DateTime observedAt, DateTime now)
    {
        point.Address = Truncate(src.Address, 300);
        point.City = TruncateOrNull(src.City, 100);
        point.Street = TruncateOrNull(src.Street, 300);
        point.Latitude = src.Latitude;
        point.Longitude = src.Longitude;
        point.GroupId = OutageGroup.ComputeId(src.DsoId, src.GroupName);
        point.DsoId = src.DsoId;
        point.GroupRaw = TruncateOrNull(src.GroupRaw, 200);
        point.Subscribers = src.Subscribers;
        point.ObservedAt = observedAt;
        point.LastSeenAt = now;
    }

    private static LightPointStatusChange ToChange(LightPoint point, DateTime observedAt) => new()
    {
        ChannelId = point.ChannelId,
        Status = point.Status,
        StatusSince = point.StatusSince,
        ObservedAt = observedAt,
        GroupId = point.GroupId,
        DsoId = point.DsoId,
    };

    private async Task<(string Body, DateTime ObservedAt)> DownloadAsync(string url, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return (body, GetObservedAt(response));
    }

    /// <summary>
    /// «Станом на»: коли джерело оновило кеш (X-Cache-Updated-At), інакше Last-Modified, інакше зараз
    /// </summary>
    internal static DateTime GetObservedAt(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("X-Cache-Updated-At", out var values)
            && DateTimeOffset.TryParse(values.FirstOrDefault(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var updatedAt))
        {
            return updatedAt.UtcDateTime;
        }

        return response.Content.Headers.LastModified?.UtcDateTime ?? DateTime.UtcNow;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static string? TruncateOrNull(string? value, int max) => value is null ? null : Truncate(value, max);
}

internal sealed record LightPointMergeResult(List<LightPoint> NewPoints, List<LightPointStatusChange> Changes);
