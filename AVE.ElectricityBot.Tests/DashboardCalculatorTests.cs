using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Dashboard;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Розрахунки дашборда: план по слотах, зміни графіка, інтервали точок, факт групи, підсумки інтервалів
/// </summary>
public class DashboardCalculatorTests
{
    // 12.11.2026 — Київ UTC+2: місцева північ = 11.11 22:00 UTC
    private static readonly DateOnly Day = new(2026, 11, 12);
    private static readonly DateTime DayStart = KyivTime.DayStartUtc(Day);

    private static PlanSnapshot Snap(int hourUtcOffset, string status, params (int s, int e)[] slots) =>
        new(DayStart.AddHours(hourUtcOffset), status, slots.Select(x => new PlanSlot(x.s, x.e)).ToList());

    private static LightPointStatusChange Change(DateTime since, LightStatus status) =>
        new() { ChannelId = "p", StatusSince = since, Status = status };

    [Fact]
    public void DayStartIsKyivMidnight()
    {
        Assert.Equal(new DateTime(2026, 11, 11, 22, 0, 0, DateTimeKind.Utc), DayStart);
    }

    [Fact]
    public void ParsesSlotsJsonFromScheduleHistory()
    {
        var slots = DashboardCalculator.ParseSlots("[{\"Start\":120,\"End\":180,\"Type\":\"Definite\"},{\"Start\":750,\"End\":990,\"Type\":\"Definite\"}]");

        Assert.Equal([new PlanSlot(120, 180), new PlanSlot(750, 990)], slots);
        Assert.Empty(DashboardCalculator.ParseSlots("not json"));
        Assert.Empty(DashboardCalculator.ParseSlots(null));
    }

    [Fact]
    public void PlanMarksSlotsOverlappingOutages()
    {
        var plan = DashboardCalculator.BuildDayPlan([Snap(-10, "ScheduleApplies", (120, 180))], DayStart);

        Assert.True(plan.HasPlan);
        Assert.Equal([4, 5], Enumerable.Range(0, 48).Where(i => plan.PlannedOff[i]));
    }

    [Fact]
    public void LaterScheduleChangeDoesNotRewriteEarlierSlots()
    {
        // До 10:00 обіцяли відключення 08:00–09:00, о 10:00 графік змінили на 12:00–13:00
        var plan = DashboardCalculator.BuildDayPlan(
        [
            Snap(-10, "ScheduleApplies", (480, 540)),
            Snap(10, "ScheduleApplies", (720, 780)),
        ], DayStart);

        Assert.Equal([16, 17, 24, 25], Enumerable.Range(0, 48).Where(i => plan.PlannedOff[i]));
    }

    [Fact]
    public void EmergencyStatusHasNoPlannedOutages()
    {
        var plan = DashboardCalculator.BuildDayPlan([Snap(-10, "EmergencyShutdowns")], DayStart);

        Assert.All(plan.PlannedOff, Assert.False);
        Assert.All(plan.YasnoEmergency, Assert.True);
    }

    [Fact]
    public void FirstPublicationIsNotAChange()
    {
        var changes = DashboardCalculator.ScheduleChanges(
        [
            Snap(-12, "WaitingForSchedule"),
            Snap(-11, "ScheduleApplies", (120, 180)),
            Snap(-10, "ScheduleApplies", (120, 180)),
            Snap(5, "ScheduleApplies", (120, 240)),
            Snap(9, "EmergencyShutdowns"),
        ]);

        Assert.Equal([DayStart.AddHours(5), DayStart.AddHours(9)], changes);
    }

    [Fact]
    public void PointIntervalsStartFromStateBeforeWindow()
    {
        var to = DayStart.AddHours(24);
        var intervals = DashboardCalculator.PointIntervals(
            Change(DayStart.AddHours(-5), LightStatus.On),
            [Change(DayStart.AddHours(2), LightStatus.Off), Change(DayStart.AddHours(6), LightStatus.On)],
            DayStart, to);

        Assert.Equal(
        [
            new StatusInterval(DayStart, DayStart.AddHours(2), LightStatus.On),
            new StatusInterval(DayStart.AddHours(2), DayStart.AddHours(6), LightStatus.Off),
            new StatusInterval(DayStart.AddHours(6), to, LightStatus.On),
        ], intervals);
    }

    [Fact]
    public void PointWithoutHistoryIsUnknownUntilFirstChange()
    {
        var intervals = DashboardCalculator.PointIntervals(null, [Change(DayStart.AddHours(3), LightStatus.Off)], DayStart, DayStart.AddHours(5));

        Assert.Equal(LightStatus.Unknown, intervals[0].Status);
        Assert.Equal(DayStart.AddHours(3), intervals[0].To);
    }

    [Fact]
    public void GroupFactIsMajorityOfKnownPoints()
    {
        var now = DayStart.AddHours(2);
        IReadOnlyList<StatusInterval> Off() => [new(DayStart, now, LightStatus.Off)];
        IReadOnlyList<StatusInterval> On() => [new(DayStart, now, LightStatus.On)];
        IReadOnlyList<StatusInterval> Unknown() => [new(DayStart, now, LightStatus.Unknown)];

        var (off, share) = DashboardCalculator.GroupFact([Off(), Off(), On(), Unknown()], DayStart, now);

        Assert.True(off[0]);
        Assert.Equal(2.0 / 3, share[0]!.Value, 3);
        Assert.Null(off[4]); // майбутній слот
    }

    [Fact]
    public void SinglePointDecidesForGroup()
    {
        var now = DayStart.AddHours(1);
        var (off, _) = DashboardCalculator.GroupFact([[new StatusInterval(DayStart, now, LightStatus.Off)]], DayStart, now);

        Assert.True(off[0]);
        Assert.True(off[1]);
    }

    [Fact]
    public void QuarterSumsPlanFactAndEmergencyHours()
    {
        var plan = DashboardCalculator.BuildDayPlan([Snap(-10, "ScheduleApplies", (0, 120))], DayStart);
        var fact = new bool?[48];
        for (var i = 0; i < 6; i++) fact[i] = true;
        var emergency = DashboardCalculator.EventSlots([(DayStart.AddHours(2), DayStart.AddHours(3))], DayStart, DayStart.AddHours(24));

        var q = DashboardCalculator.Quarter(plan, fact, emergency, 0);
        Assert.Equal(3.0, q.FactKnownHours);

        Assert.Equal(2.0, q.PlanHours);
        Assert.Equal(3.0, q.FactHours);
        Assert.Equal(1.0, q.EmergencyFactHours);
        Assert.True(q.Emergency);
        Assert.False(DashboardCalculator.Quarter(plan, fact, emergency, 1).Emergency);
    }

    [Fact]
    public void QuarterCountsLightHoursOnlyWhereScheduleApplies()
    {
        // Відключення 00:00–02:00, екстрені 02:00–03:00: світло за графіком — лише 03:00–06:00
        var plan = DashboardCalculator.BuildDayPlan([Snap(-10, "ScheduleApplies", (0, 120))], DayStart);
        var fact = new bool?[48];
        for (var i = 0; i < 12; i++) fact[i] = i < 4; // без світла до 02:00, далі світло є
        var emergency = DashboardCalculator.EventSlots([(DayStart.AddHours(2), DayStart.AddHours(3))], DayStart, DayStart.AddHours(24));

        var q = DashboardCalculator.Quarter(plan, fact, emergency, 0);

        Assert.Equal(3.0, q.PlanLightHours);
        Assert.Equal(4.0, q.FactLightHours);
        Assert.Equal(6.0, q.FactKnownHours);

        // Без графіка світло «за графіком» не рахується
        var noPlan = DashboardCalculator.BuildDayPlan([], DayStart);
        Assert.Equal(0.0, DashboardCalculator.Quarter(noPlan, fact, new bool[48], 0).PlanLightHours);
    }
}
