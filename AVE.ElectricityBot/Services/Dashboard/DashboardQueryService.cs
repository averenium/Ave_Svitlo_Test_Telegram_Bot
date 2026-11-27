using AVE.ElectricityBot.Data.Context;
using AVE.ElectricityBot.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AVE.ElectricityBot.Services.Dashboard;

/// <summary>
/// Read-only запити дашборда: завантажує дані з БД, рахує через <see cref="DashboardCalculator"/>.
/// Відповіді кешуються на хвилину: дані оновлюються раз на 5 хв (точки) і раз на годину (графік).
/// </summary>
public class DashboardQueryService
{
    /// <summary>
    /// Усі групи обох DSO (довідник)
    /// </summary>
    public const int MaxCompareGroups = 24;
    public const int MaxCompareDays = 92;

    /// <summary>
    /// Точка, яку колектор не бачив довше, вважається невідомою
    /// </summary>
    public static readonly TimeSpan StalePointAge = TimeSpan.FromHours(1);

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);
    private static readonly string[] QuarterRanges = ["00–06", "06–12", "12–18", "18–24"];

    private readonly DbContextOptions<PostgresDbContext> _dbOptions;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _time;

    public DashboardQueryService(DbContextOptions<PostgresDbContext> dbOptions, IMemoryCache cache, TimeProvider time)
    {
        _dbOptions = dbOptions;
        _cache = cache;
        _time = time;
    }

    public Task<List<OutageGroup>> GetGroupsAsync(CancellationToken ct) =>
        Cached("groups", async db => await db.OutageGroups.AsNoTracking().OrderBy(g => g.Id).ToListAsync(ct));

    public Task<NowResponse> GetNowAsync(int dsoId, CancellationToken ct) =>
        Cached($"now:{dsoId}", db => BuildNowAsync(db, dsoId, ct));

    public Task<DayResponse> GetDayAsync(OutageGroup group, DateOnly date, CancellationToken ct) =>
        Cached($"day:{group.Id}:{date:yyyy-MM-dd}", db => BuildDayAsync(db, group, date, ct));

    public Task<CompareResponse> GetCompareAsync(IReadOnlyList<OutageGroup> groups, DateOnly from, DateOnly to, CancellationToken ct) =>
        Cached($"cmp:{string.Join(',', groups.Select(g => g.Id))}:{from:yyyy-MM-dd}:{to:yyyy-MM-dd}", db => BuildCompareAsync(db, groups, from, to, ct));

    private async Task<T> Cached<T>(string key, Func<PostgresDbContext, Task<T>> load)
    {
        if (_cache.TryGetValue(key, out T? value) && value is not null)
            return value;

        // Окремий короткоживучий контекст: зареєстрований PostgresDbContext — singleton
        await using var db = new PostgresDbContext(_dbOptions);
        value = await load(db);
        _cache.Set(key, value, CacheDuration);
        return value;
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private async Task<NowResponse> BuildNowAsync(PostgresDbContext db, int dsoId, CancellationToken ct)
    {
        var now = Now;
        var today = KyivTime.DateOf(now);
        var groups = await db.OutageGroups.AsNoTracking().Where(g => g.DsoId == dsoId).OrderBy(g => g.Id).ToListAsync(ct);
        var data = await LoadAsync(db, groups, today, today, now, includeSources: true, includePointHistory: false, ct);

        var points = await VisiblePoints(db).Where(p => p.DsoId == dsoId).ToListAsync(ct);
        var observedAt = points.Count > 0 ? points.Max(p => p.ObservedAt) : (DateTime?)null;
        var slot = Math.Clamp((int)((now - KyivTime.DayStartUtc(today)).TotalMinutes / DashboardCalculator.SlotMinutes), 0, DashboardCalculator.SlotsPerDay - 1);
        var active = data.Events.Where(e => e.EndedAt is null).ToList();

        var groupDtos = new List<NowGroupDto>();
        foreach (var group in groups)
        {
            var plan = data.Plan(group.Id, today);
            var groupPoints = points.Where(p => p.GroupId == group.Id).ToList();
            var off = groupPoints.Count(p => CurrentStatus(p, now) == LightStatus.Off);
            var on = groupPoints.Count(p => CurrentStatus(p, now) == LightStatus.On);
            var emergency = active.Any(e => e.GroupId is null || e.GroupId == group.Id) || plan.YasnoEmergency[slot];
            bool? plannedOff = plan.HasPlan && !emergency ? plan.PlannedOff[slot] : null;

            var known = off + on;
            var share = known > 0 ? (double)off / known : 0;
            var mismatch = known > 0 && plannedOff is { } planned && (planned ? share < 0.3 : share >= 0.5);

            groupDtos.Add(new NowGroupDto(group.Id, group.Name, plannedOff, emergency,
                groupPoints.Count, off, on, groupPoints.Count - known, mismatch));
        }

        var all = points.Select(p => CurrentStatus(p, now)).ToList();
        return new NowResponse(
            dsoId, observedAt,
            all.Count, all.Count(s => s == LightStatus.Off), all.Count(s => s == LightStatus.On), all.Count(s => s == LightStatus.Unknown),
            groupDtos.Count(g => g.PlannedOff == true), groupDtos.Count(g => g.Mismatch),
            groupDtos, active.Select(ToDto).ToList());
    }

    private async Task<DayResponse> BuildDayAsync(PostgresDbContext db, OutageGroup group, DateOnly date, CancellationToken ct)
    {
        var now = Now;
        var data = await LoadAsync(db, [group], date, date, now, includeSources: true, includePointHistory: true, ct);
        var day = data.Day(group.Id, date, now);

        var points = data.Points.Where(p => p.GroupId == group.Id)
            .Select(p => new DayPointDto(p.ChannelId, p.Address, p.Street, p.Subscribers,
                day.PointIntervals[p.ChannelId].Select(i => new IntervalDto(i.From, i.To, i.Status.ToString())).ToList()))
            .ToList();

        var dayStart = KyivTime.DayStartUtc(date);
        var dayEnd = KyivTime.DayStartUtc(date.AddDays(1));
        var events = data.Events.Where(e => e.StartedAt < dayEnd && (e.EndedAt ?? now) > dayStart).Select(ToDto).ToList();

        return new DayResponse(group.Id, group.Name, group.DsoId, date, dayStart, DashboardCalculator.SlotMinutes,
            day.Plan.HasPlan, day.Plan.PlannedOff, day.Emergency, day.FactOff, day.FactShare,
            day.ScheduleChanges, points, events);
    }

    private async Task<CompareResponse> BuildCompareAsync(
        PostgresDbContext db, IReadOnlyList<OutageGroup> groups, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var now = Now;
        var data = await LoadAsync(db, groups, from, to, now, includeSources: false, includePointHistory: true, ct);

        var result = new List<CompareGroupDto>();
        foreach (var group in groups)
        {
            var days = new List<CompareDayDto>();
            var byQuarter = new double[4, 6];
            foreach (var date in Dates(from, to))
            {
                var day = data.Day(group.Id, date, now);
                var quarters = new List<QuarterDto>();
                for (var q = 0; q < 4; q++)
                {
                    var s = DashboardCalculator.Quarter(day.Plan, day.FactOff, day.Emergency, q);
                    quarters.Add(new QuarterDto(s.PlanHours, s.FactHours, s.EmergencyFactHours, s.Emergency, s.FactKnownHours,
                        s.PlanLightHours, s.FactLightHours));
                    byQuarter[q, 0] += s.PlanHours;
                    byQuarter[q, 1] += s.FactHours;
                    byQuarter[q, 2] += s.EmergencyFactHours;
                    byQuarter[q, 3] += s.FactKnownHours;
                    byQuarter[q, 4] += s.PlanLightHours;
                    byQuarter[q, 5] += s.FactLightHours;
                }

                days.Add(new CompareDayDto(date, day.Plan.HasPlan, day.ScheduleChanges.Count, quarters));
            }

            var totals = new CompareTotalsDto(
                days.Sum(d => d.Quarters.Sum(q => q.PlanHours)),
                days.Sum(d => d.Quarters.Sum(q => q.FactHours)),
                days.Sum(d => d.Quarters.Sum(q => q.EmergencyFactHours)),
                days.Sum(d => d.ScheduleChanges),
                days.Count(d => d.HasPlan),
                days.Sum(d => d.Quarters.Sum(q => q.FactKnownHours)),
                days.Sum(d => d.Quarters.Sum(q => q.PlanLightHours)),
                days.Sum(d => d.Quarters.Sum(q => q.FactLightHours)));

            result.Add(new CompareGroupDto(group.Id, group.Name, group.DsoId,
                data.Points.Count(p => p.GroupId == group.Id), days, totals,
                Enumerable.Range(0, 4).Select(q => new QuarterTotalsDto(QuarterRanges[q], byQuarter[q, 0], byQuarter[q, 1], byQuarter[q, 2], byQuarter[q, 3], byQuarter[q, 4], byQuarter[q, 5])).ToList()));
        }

        return new CompareResponse(from, to, result);
    }

    private static LightStatus CurrentStatus(LightPoint point, DateTime now) =>
        now - point.LastSeenAt > StalePointAge ? LightStatus.Unknown : point.Status;

    private static IQueryable<LightPoint> VisiblePoints(PostgresDbContext db) =>
        db.LightPoints.AsNoTracking()
            .Where(p => !db.LightPointOverrides.Any(o => o.ChannelId == p.ChannelId && o.Hidden));

    private static IEnumerable<DateOnly> Dates(DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1))
            yield return d;
    }

    /// <summary>
    /// Усе потрібне для груп за діапазон дат одним набором запитів
    /// </summary>
    private static async Task<RangeData> LoadAsync(
        PostgresDbContext db, IReadOnlyList<OutageGroup> groups, DateOnly from, DateOnly to, DateTime now,
        bool includeSources, bool includePointHistory, CancellationToken ct)
    {
        var groupIds = groups.Select(g => g.Id).ToArray();
        var dsoIds = groups.Select(g => g.DsoId).Distinct().ToArray();
        var rangeStart = KyivTime.DayStartUtc(from);
        var rangeEnd = KyivTime.DayStartUtc(to.AddDays(1));

        var points = await VisiblePoints(db).Where(p => p.GroupId != null && groupIds.Contains(p.GroupId.Value)).ToListAsync(ct);
        var channels = points.Select(p => p.ChannelId).ToArray();

        List<LightPointStatusChange> changes = [];
        List<LightPointStatusChange> before = [];
        if (includePointHistory)
        {
            changes = await db.LightPointStatusChanges.AsNoTracking()
                .Where(c => channels.Contains(c.ChannelId) && c.StatusSince >= rangeStart && c.StatusSince < rangeEnd)
                .ToListAsync(ct);

            before = await db.LightPointStatusChanges.AsNoTracking()
                .Where(c => channels.Contains(c.ChannelId) && c.StatusSince < rangeStart)
                .GroupBy(c => c.ChannelId)
                .Select(g => g.OrderByDescending(c => c.StatusSince).First())
                .ToListAsync(ct);
        }

        // Зміни по каналах, відсортовані за часом: дні діапазону беруть із них зрізи без повного перебору
        var changesByChannel = changes
            .GroupBy(c => c.ChannelId)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.StatusSince).ToList());

        // schedule_date — UTC-момент місцевої півночі дати графіка; невеликий запас на випадок зсуву
        var history = await db.ScheduleHistory.AsNoTracking()
            .Where(h => h.GroupId != null && groupIds.Contains(h.GroupId.Value)
                        && h.ScheduleDate >= rangeStart.AddHours(-3) && h.ScheduleDate < rangeEnd)
            .Select(h => new { h.GroupId, h.ScheduleDate, h.RecordedAt, h.Status, h.SlotsJson })
            .ToListAsync(ct);

        IQueryable<OutageEvent> eventsQuery = db.OutageEvents.AsNoTracking();
        if (includeSources)
            eventsQuery = eventsQuery.Include(e => e.Sources);
        var events = await eventsQuery
            .Where(e => dsoIds.Contains(e.DsoId)
                        && (e.GroupId == null || groupIds.Contains(e.GroupId.Value))
                        && e.StartedAt < rangeEnd && (e.EndedAt == null || e.EndedAt > rangeStart))
            .OrderBy(e => e.StartedAt)
            .ToListAsync(ct);

        var plans = history
            .GroupBy(h => (h.GroupId!.Value, KyivTime.DateOf(h.ScheduleDate)))
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PlanSnapshot>)g.Select(h => new PlanSnapshot(h.RecordedAt, h.Status, DashboardCalculator.ParseSlots(h.SlotsJson))).ToList());

        return new RangeData(groups, points, changesByChannel, before.ToDictionary(c => c.ChannelId), plans, events);
    }

    private static EventDto ToDto(OutageEvent e) => new(
        e.Id, e.DsoId, e.GroupId, e.StartedAt, e.EndedAt, e.Confidence.ToString(),
        e.EndReason == OutageEventEndReason.None ? null : e.EndReason.ToString(),
        e.Sources.OrderBy(s => s.DetectedAt)
            .Select(s => new EventSourceDto(s.Source.ToString(), s.Kind.ToString(), s.DetectedAt, s.Channel, s.MessageId, s.Excerpt))
            .ToList());

    /// <summary>
    /// Індекс першого запису зі status_since >= at (список відсортований)
    /// </summary>
    private static int LowerBound(List<LightPointStatusChange> sorted, DateTime at)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (sorted[mid].StatusSince < at)
                lo = mid + 1;
            else
                hi = mid;
        }

        return lo;
    }

    private sealed record DayData(
        DayPlan Plan, bool[] Emergency, bool?[] FactOff, double?[] FactShare,
        IReadOnlyList<DateTime> ScheduleChanges, IReadOnlyDictionary<string, List<StatusInterval>> PointIntervals);

    private sealed record RangeData(
        IReadOnlyList<OutageGroup> Groups,
        List<LightPoint> Points,
        Dictionary<string, List<LightPointStatusChange>> ChangesByChannel,
        Dictionary<string, LightPointStatusChange> Before,
        Dictionary<(short, DateOnly), IReadOnlyList<PlanSnapshot>> Plans,
        List<OutageEvent> Events)
    {
        public DayPlan Plan(short groupId, DateOnly date) =>
            DashboardCalculator.BuildDayPlan(Plans.GetValueOrDefault((groupId, date)) ?? [], KyivTime.DayStartUtc(date));

        public DayData Day(short groupId, DateOnly date, DateTime now)
        {
            var dayStart = KyivTime.DayStartUtc(date);
            var dayEnd = KyivTime.DayStartUtc(date.AddDays(1));
            var windowEnd = dayEnd < now ? dayEnd : now;
            var plan = Plan(groupId, date);

            var intervals = new Dictionary<string, List<StatusInterval>>();
            foreach (var point in Points.Where(p => p.GroupId == groupId))
            {
                // Стан на початок доби: останній запис до неї (із раніших днів діапазону або до діапазону)
                var list = ChangesByChannel.GetValueOrDefault(point.ChannelId) ?? [];
                var firstInDay = LowerBound(list, dayStart);
                var earlier = firstInDay > 0 ? list[firstInDay - 1] : Before.GetValueOrDefault(point.ChannelId);
                var within = list.Skip(firstInDay).TakeWhile(c => c.StatusSince < dayEnd);
                intervals[point.ChannelId] = DashboardCalculator.PointIntervals(earlier, within, dayStart, windowEnd);
            }

            var (factOff, share) = DashboardCalculator.GroupFact(intervals.Values.Cast<IReadOnlyList<StatusInterval>>().ToList(), dayStart, now);

            var dsoId = Groups.First(g => g.Id == groupId).DsoId;
            var eventSlots = DashboardCalculator.EventSlots(
                Events.Where(e => e.DsoId == dsoId && (e.GroupId is null || e.GroupId == groupId)).Select(e => (e.StartedAt, e.EndedAt)),
                dayStart, now);
            var emergency = eventSlots.Select((v, i) => v || plan.YasnoEmergency[i]).ToArray();

            return new DayData(plan, emergency, factOff, share,
                DashboardCalculator.ScheduleChanges(Plans.GetValueOrDefault((groupId, date)) ?? []), intervals);
        }
    }
}
