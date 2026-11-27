namespace AVE.ElectricityBot.Services.Dashboard;

// Відповіді read-only API дашборда. Час — UTC (ISO 8601), дати — місцеві (Київ).
// Масиви слотів: 48 значень по 30 хв від місцевої півночі (DayStartUtc).

public sealed record EventSourceDto(string Source, string Kind, DateTime DetectedAt, string? Channel, long? MessageId, string? Excerpt);

public sealed record EventDto(
    long Id, int DsoId, short? GroupId, DateTime StartedAt, DateTime? EndedAt,
    string Confidence, string? EndReason, IReadOnlyList<EventSourceDto> Sources);

public sealed record NowGroupDto(
    short GroupId, string Name, bool? PlannedOff, bool Emergency,
    int Points, int Off, int On, int Unknown, bool Mismatch);

public sealed record NowResponse(
    int DsoId, DateTime? ObservedAt,
    int Points, int PointsOff, int PointsOn, int PointsUnknown,
    int PlannedOffGroups, int Mismatches,
    IReadOnlyList<NowGroupDto> Groups, IReadOnlyList<EventDto> ActiveEvents);

public sealed record IntervalDto(DateTime From, DateTime To, string Status);

public sealed record DayPointDto(string ChannelId, string Address, string? Street, int? Subscribers, IReadOnlyList<IntervalDto> Intervals);

public sealed record DayResponse(
    short GroupId, string Name, int DsoId, DateOnly Date, DateTime DayStartUtc, int SlotMinutes,
    bool HasPlan, bool[] PlannedOff, bool[] Emergency, bool?[] FactOff, double?[] FactShare,
    IReadOnlyList<DateTime> ScheduleChanges, IReadOnlyList<DayPointDto> Points, IReadOnlyList<EventDto> Events);

/// <summary>
/// PlanHours/FactHours — години без світла за графіком і фактично; PlanLightHours/FactLightHours — зі світлом
/// (за графіком — лише коли графік діє і немає екстрених). FactKnownHours — скільки годин факт відомий; 0 — даних немає
/// </summary>
public sealed record QuarterDto(
    double PlanHours, double FactHours, double EmergencyFactHours, bool Emergency, double FactKnownHours,
    double PlanLightHours, double FactLightHours);

/// <summary>
/// HasPlan = false — знімків графіка на цю дату немає (план невідомий, а не «без відключень»)
/// </summary>
public sealed record CompareDayDto(DateOnly Date, bool HasPlan, int ScheduleChanges, IReadOnlyList<QuarterDto> Quarters);

public sealed record CompareTotalsDto(
    double PlanHours, double FactHours, double EmergencyFactHours, int ScheduleChanges, int DaysWithPlan, double FactKnownHours,
    double PlanLightHours, double FactLightHours);

public sealed record QuarterTotalsDto(
    string Range, double PlanHours, double FactHours, double EmergencyFactHours, double FactKnownHours,
    double PlanLightHours, double FactLightHours);

public sealed record CompareGroupDto(
    short GroupId, string Name, int DsoId, int Points,
    IReadOnlyList<CompareDayDto> Days, CompareTotalsDto Totals, IReadOnlyList<QuarterTotalsDto> ByQuarter);

public sealed record CompareResponse(DateOnly From, DateOnly To, IReadOnlyList<CompareGroupDto> Groups);
