using System.Text.Json;
using AVE.ElectricityBot.Data.Entities;

namespace AVE.ElectricityBot.Services.Dashboard;

/// <summary>
/// Знімок графіка групи на дату (рядок schedule_history)
/// </summary>
public sealed record PlanSnapshot(DateTime RecordedAt, string Status, IReadOnlyList<PlanSlot> Slots);

/// <summary>
/// Слот відключення за графіком у хвилинах від місцевої півночі
/// </summary>
public readonly record struct PlanSlot(int Start, int End);

/// <summary>
/// Інтервал стану точки (UTC)
/// </summary>
public sealed record StatusInterval(DateTime From, DateTime To, LightStatus Status);

/// <summary>
/// План групи на добу по 30-хвилинних слотах
/// </summary>
public sealed record DayPlan(bool HasPlan, bool[] PlannedOff, bool[] YasnoEmergency);

/// <summary>
/// Підсумок 6-годинного інтервалу (див. <see cref="DashboardCalculator.Quarter"/>)
/// </summary>
public readonly record struct QuarterStats(
    double PlanHours, double FactHours, double EmergencyFactHours, bool Emergency, double FactKnownHours,
    double PlanLightHours, double FactLightHours);

/// <summary>
/// Розрахунки дашборда без БД. Доба — місцева (Київ), 48 слотів по 30 хв від місцевої півночі.
/// </summary>
public static class DashboardCalculator
{
    public const int SlotMinutes = 30;
    public const int SlotsPerDay = 24 * 60 / SlotMinutes;
    public const int SlotsPerQuarter = 6 * 60 / SlotMinutes;
    public const double SlotHours = SlotMinutes / 60.0;

    public const string StatusScheduleApplies = "ScheduleApplies";
    public const string StatusEmergency = "EmergencyShutdowns";

    private static readonly TimeSpan Slot = TimeSpan.FromMinutes(SlotMinutes);

    public static DateTime SlotStart(DateTime dayStartUtc, int slot) => dayStartUtc + Slot * slot;

    /// <summary>
    /// Слоти з slots_json (формат [{"Start":120,"End":180,"Type":"Definite"}]); некоректний JSON — порожньо
    /// </summary>
    public static List<PlanSlot> ParseSlots(string? json)
    {
        var result = new List<PlanSlot>();
        if (string.IsNullOrWhiteSpace(json))
            return result;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return result;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("Start", out var start) && item.TryGetProperty("End", out var end)
                    && start.TryGetInt32(out var s) && end.TryGetInt32(out var e) && e > s)
                {
                    result.Add(new PlanSlot(s, e));
                }
            }
        }
        catch (JsonException)
        {
        }

        return result;
    }

    /// <summary>
    /// План на добу. Для кожного слота береться останній знімок, відомий на початок слота
    /// (якщо таких немає — найраніший), тож пізніша зміна графіка не переписує те, що обіцяли раніше.
    /// </summary>
    public static DayPlan BuildDayPlan(IReadOnlyList<PlanSnapshot> snapshots, DateTime dayStartUtc)
    {
        var plannedOff = new bool[SlotsPerDay];
        var emergency = new bool[SlotsPerDay];
        if (snapshots.Count == 0)
            return new DayPlan(false, plannedOff, emergency);

        var ordered = snapshots.OrderBy(s => s.RecordedAt).ToList();
        for (var i = 0; i < SlotsPerDay; i++)
        {
            var slotStart = SlotStart(dayStartUtc, i);
            var snapshot = ordered.LastOrDefault(s => s.RecordedAt <= slotStart) ?? ordered[0];

            emergency[i] = snapshot.Status == StatusEmergency;
            if (snapshot.Status == StatusScheduleApplies)
            {
                var from = i * SlotMinutes;
                var to = from + SlotMinutes;
                plannedOff[i] = snapshot.Slots.Any(s => s.Start < to && s.End > from);
            }
        }

        return new DayPlan(true, plannedOff, emergency);
    }

    /// <summary>
    /// Моменти змін графіка: сусідні знімки відрізняються статусом або слотами, а попередній уже був чинним графіком.
    /// Перша публікація (очікування -> графік) не рахується як зміна.
    /// </summary>
    public static List<DateTime> ScheduleChanges(IReadOnlyList<PlanSnapshot> snapshots)
    {
        var ordered = snapshots.OrderBy(s => s.RecordedAt).ToList();
        var result = new List<DateTime>();
        for (var i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var cur = ordered[i];
            if (prev.Status != StatusScheduleApplies)
                continue;
            if (prev.Status != cur.Status || !prev.Slots.SequenceEqual(cur.Slots))
                result.Add(cur.RecordedAt);
        }

        return result;
    }

    /// <summary>
    /// Інтервали стану точки в [from, to): <paramref name="before"/> — останній запис історії до from (якщо є),
    /// <paramref name="within"/> — записи з status_since у [from, to). До першого відомого запису — Unknown.
    /// </summary>
    public static List<StatusInterval> PointIntervals(
        LightPointStatusChange? before, IEnumerable<LightPointStatusChange> within, DateTime from, DateTime to)
    {
        var result = new List<StatusInterval>();
        if (to <= from)
            return result;

        var cursor = from;
        var status = before?.Status ?? LightStatus.Unknown;
        foreach (var change in within.Where(c => c.StatusSince < to).OrderBy(c => c.StatusSince))
        {
            if (change.StatusSince > cursor)
            {
                Add(result, cursor, change.StatusSince, status);
                cursor = change.StatusSince;
            }

            status = change.Status;
        }

        Add(result, cursor, to, status);
        return result;
    }

    private static void Add(List<StatusInterval> list, DateTime from, DateTime to, LightStatus status)
    {
        if (to <= from)
            return;
        if (list.Count > 0 && list[^1].Status == status && list[^1].To == from)
            list[^1] = list[^1] with { To = to };
        else
            list.Add(new StatusInterval(from, to, status));
    }

    /// <summary>
    /// Факт групи по слотах: true — світла немає в більшості точок із відомим станом
    /// (точка «відома» у слоті, якщо невідомий стан займає менше половини слота; «без світла» — якщо Off ≥ половини).
    /// null — майбутній слот або жодної відомої точки. Також повертає частку точок без світла.
    /// </summary>
    public static (bool?[] Off, double?[] Share) GroupFact(
        IReadOnlyList<IReadOnlyList<StatusInterval>> points, DateTime dayStartUtc, DateTime nowUtc)
    {
        var off = new bool?[SlotsPerDay];
        var share = new double?[SlotsPerDay];

        for (var i = 0; i < SlotsPerDay; i++)
        {
            var start = SlotStart(dayStartUtc, i);
            if (start >= nowUtc)
                continue;

            var end = Min(start + Slot, nowUtc);
            var half = (end - start) / 2;
            int known = 0, offCount = 0;

            foreach (var intervals in points)
            {
                var offDuration = Overlap(intervals, LightStatus.Off, start, end);
                var knownDuration = offDuration + Overlap(intervals, LightStatus.On, start, end);
                if (knownDuration <= half)
                    continue;

                known++;
                if (offDuration >= half)
                    offCount++;
            }

            if (known == 0)
                continue;

            off[i] = offCount * 2 > known;
            share[i] = (double)offCount / known;
        }

        return (off, share);
    }

    /// <summary>
    /// Слоти, у яких діяла хоча б одна з подій (кінець null — триває досі)
    /// </summary>
    public static bool[] EventSlots(IEnumerable<(DateTime Start, DateTime? End)> events, DateTime dayStartUtc, DateTime nowUtc)
    {
        var result = new bool[SlotsPerDay];
        foreach (var (eventStart, eventEnd) in events)
        {
            var end = eventEnd ?? nowUtc;
            for (var i = 0; i < SlotsPerDay; i++)
            {
                var start = SlotStart(dayStartUtc, i);
                if (eventStart < start + Slot && end > start)
                    result[i] = true;
            }
        }

        return result;
    }

    /// <summary>
    /// Підсумок 6-годинного інтервалу (quarter 0..3): години відключень за графіком і фактичні (зокрема під час екстрених),
    /// години зі світлом за графіком (графік діє, відключення немає й екстрених немає) і фактичні,
    /// чи були екстрені, і скільки годин факту взагалі відомо (0 — даних немає, а не «світло було»)
    /// </summary>
    public static QuarterStats Quarter(DayPlan plan, bool?[] factOff, bool[] emergency, int quarter)
    {
        double planHours = 0, factHours = 0, emergencyFactHours = 0, factKnownHours = 0, planLightHours = 0, factLightHours = 0;
        var anyEmergency = false;
        for (var i = quarter * SlotsPerQuarter; i < (quarter + 1) * SlotsPerQuarter; i++)
        {
            if (plan.PlannedOff[i])
                planHours += SlotHours;
            else if (plan.HasPlan && !emergency[i])
                planLightHours += SlotHours;
            if (factOff[i] == false)
                factLightHours += SlotHours;
            if (factOff[i] is not null)
                factKnownHours += SlotHours;
            if (factOff[i] == true)
            {
                factHours += SlotHours;
                if (emergency[i])
                    emergencyFactHours += SlotHours;
            }

            anyEmergency |= emergency[i];
        }

        return new QuarterStats(planHours, factHours, emergencyFactHours, anyEmergency, factKnownHours, planLightHours, factLightHours);
    }

    private static TimeSpan Overlap(IReadOnlyList<StatusInterval> intervals, LightStatus status, DateTime from, DateTime to)
    {
        var total = TimeSpan.Zero;
        foreach (var interval in intervals)
        {
            if (interval.Status != status)
                continue;
            var s = interval.From > from ? interval.From : from;
            var e = interval.To < to ? interval.To : to;
            if (e > s)
                total += e - s;
        }

        return total;
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
