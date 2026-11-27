using AVE.ElectricityBot.Data.Context;
using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Services.Implementations;

/// <summary>
/// Зберігає події екстрених відключень (outage_events) за сигналами Yasno і постами каналів.
/// Логіка — в <see cref="OutageEventPlanner"/>; тут лише завантаження/збереження.
/// </summary>
public class OutageEventService : IOutageEventService
{
    private static readonly TimeSpan RecentWindow = TimeSpan.FromDays(1);
    private const int ExcerptLength = 300;

    private readonly DbContextOptions<PostgresDbContext> _dbOptions;
    private readonly ILogger<OutageEventService> _logger;

    // Викликається з двох фонових циклів (сповіщення та скрапінг каналів) — серіалізуємо
    private readonly SemaphoreSlim _lock = new(1, 1);

    public OutageEventService(DbContextOptions<PostgresDbContext> dbOptions, ILogger<OutageEventService> logger)
    {
        _dbOptions = dbOptions;
        _logger = logger;
    }

    public Task ApplyYasnoStateAsync(int dsoId, IReadOnlyDictionary<short, bool> emergencyByGroup, CancellationToken cancellationToken = default) =>
        ApplyAsync([dsoId], events => OutageEventPlanner.ApplyYasnoState(events, dsoId, emergencyByGroup, DateTime.UtcNow),
            $"Yasno DSO={dsoId}", cancellationToken);

    public Task ApplyChannelPostAsync(
        string text, ChannelMessageInfo info, string channel, long messageId, DateTime publishedUtc,
        CancellationToken cancellationToken = default)
    {
        var announcement = ChannelMessageClassifier.GetEmergencyAnnouncement(text, info);
        if (announcement is null)
            return Task.CompletedTask;

        var kind = announcement == EmergencyAnnouncement.Started ? OutageEventSourceKind.Start : OutageEventSourceKind.End;
        var dsoIds = ChannelMessageClassifier.GetEmergencyDsoIds(info);
        var excerpt = Excerpt(text);

        return ApplyAsync(dsoIds, events =>
        {
            var created = new List<OutageEvent>();
            foreach (var dsoId in dsoIds)
            {
                created.AddRange(OutageEventPlanner.ApplySignal(events, new OutageSignal(
                    dsoId, null, OutageEventSourceType.Channel, kind, publishedUtc, channel, messageId, excerpt)));
            }

            return created;
        }, $"@{channel}/{messageId} ({kind})", cancellationToken);
    }

    private async Task ApplyAsync(
        IReadOnlyCollection<int> dsoIds,
        Func<List<OutageEvent>, List<OutageEvent>> plan,
        string origin,
        CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using var db = new PostgresDbContext(_dbOptions);

            var since = DateTime.UtcNow - RecentWindow;
            var events = await db.OutageEvents
                .Include(e => e.Sources)
                .Where(e => dsoIds.Contains(e.DsoId) && (e.EndedAt == null || e.EndedAt >= since))
                .ToListAsync(cancellationToken);

            var created = plan(events);
            db.OutageEvents.AddRange(created);

            var changed = db.ChangeTracker.Entries().Count(e => e.State is EntityState.Added or EntityState.Modified);
            if (changed == 0)
                return;

            await db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("🚨 Екстрені відключення: {Origin} — нових подій {Created}, змінено записів {Changed}",
                origin, created.Count, changed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Події — допоміжні дані: помилка не повинна ламати сповіщення чи пересилання постів
            _logger.LogError(ex, "Помилка при оновленні подій екстрених відключень ({Origin})", origin);
        }
        finally
        {
            _lock.Release();
        }
    }

    internal static string? Excerpt(string text)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (line is null)
            return null;
        return line.Length <= ExcerptLength ? line : line[..ExcerptLength];
    }
}
