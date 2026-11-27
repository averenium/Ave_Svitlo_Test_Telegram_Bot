using AVE.ElectricityBot.Data.Entities;
using AVE.ElectricityBot.Services.Implementations;

namespace AVE.ElectricityBot.Tests;

/// <summary>
/// Події екстрених відключень: охоплення за Yasno, підтвердження, закриття
/// </summary>
public class OutageEventPlannerTests
{
    private const int Dtek = 301;
    private static readonly DateTime T0 = new(2026, 11, 12, 15, 30, 0, DateTimeKind.Utc);

    // 12 груп, як їх віддає Yasno (ДТЕК 1.1–12.1). Не весь довідник: у ньому ДТЕК 1.1–18.2 разом з історичними .2,
    // а тести рахують частку «все місто» саме від груп, присутніх у стані Yasno
    private static readonly short[] DtekGroups = Enumerable.Range(1, 12)
        .Select(g => OutageGroup.ComputeId(Dtek, g, 1)!.Value)
        .ToArray();

    private static Dictionary<short, bool> Yasno(int emergencyCount) =>
        DtekGroups.Select((g, i) => (g, i < emergencyCount)).ToDictionary(x => x.g, x => x.Item2);

    private static OutageSignal Channel(OutageEventSourceKind kind, DateTime at, int dso = Dtek) =>
        new(dso, null, OutageEventSourceType.Channel, kind, at, "dnipro_svet", 100, "Введені екстрені відключення");

    [Theory]
    [InlineData(12, true, 0)]
    [InlineData(8, true, 0)]   // рівно 2/3
    [InlineData(7, false, 7)]
    [InlineData(1, false, 1)]
    [InlineData(0, false, 0)]
    public void YasnoScopeIsCityFromTwoThirdsOfGroups(int emergency, bool city, int groups)
    {
        var scope = OutageEventPlanner.ResolveYasnoScope(Yasno(emergency));

        Assert.Equal(city, scope.City);
        Assert.Equal(groups, scope.Groups.Count);
    }

    [Fact]
    public void YasnoCityStatusOpensOneCityEvent()
    {
        var events = new List<OutageEvent>();

        var created = OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);

        var e = Assert.Single(created);
        Assert.Null(e.GroupId);
        Assert.Equal(T0, e.StartedAt);
        Assert.Null(e.EndedAt);
        Assert.Equal(OutageEventConfidence.Confirmed, e.Confidence);
        Assert.Equal(OutageEventSourceType.Yasno, Assert.Single(e.Sources).Source);
    }

    [Fact]
    public void RepeatedYasnoStateDoesNotDuplicate()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);

        var created = OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0.AddMinutes(5));

        Assert.Empty(created);
        Assert.Single(Assert.Single(events).Sources);
    }

    [Fact]
    public void YasnoClearingClosesItsEvent()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);

        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(0), T0.AddHours(3));

        var e = Assert.Single(events);
        Assert.Equal(T0.AddHours(3), e.EndedAt);
        Assert.Equal(OutageEventEndReason.ApiCleared, e.EndReason);
        Assert.Contains(e.Sources, s => s.Source == OutageEventSourceType.Yasno && s.Kind == OutageEventSourceKind.End);
    }

    [Fact]
    public void YasnoDoesNotCloseEventItNeverConfirmed()
    {
        // Канали написали про екстрені, а API не оновили — Yasno без статусу не закриває подію
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0));

        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(0), T0.AddMinutes(10));

        Assert.Null(Assert.Single(events).EndedAt);
    }

    [Fact]
    public void ChannelThenYasnoConfirmSameEventAndKeepEarliestStart()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0));

        var created = OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0.AddMinutes(40));

        Assert.Empty(created);
        var e = Assert.Single(events);
        Assert.Equal(T0, e.StartedAt);
        Assert.Equal(2, e.Sources.Count);
    }

    [Fact]
    public void ChannelCancellationClosesCityAndGroupEvents()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(3), T0);
        Assert.Equal(3, events.Count);

        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.End, T0.AddHours(2)));

        Assert.All(events, e =>
        {
            Assert.Equal(T0.AddHours(2), e.EndedAt);
            Assert.Equal(OutageEventEndReason.Cancelled, e.EndReason);
        });
    }

    [Fact]
    public void CityEventSupersedesGroupEvents()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(2), T0);

        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(10), T0.AddHours(1));

        Assert.All(events.Where(e => e.GroupId is not null), e => Assert.Equal(OutageEventEndReason.Superseded, e.EndReason));
        Assert.Single(events, e => e.GroupId is null && e.EndedAt is null);
    }

    [Fact]
    public void CityShrinkingToGroupsOpensGroupEvents()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);

        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(2), T0.AddHours(1));

        var city = Assert.Single(events, e => e.GroupId is null);
        Assert.Equal(OutageEventEndReason.ApiCleared, city.EndReason);
        Assert.Equal(2, events.Count(e => e.GroupId is not null && e.EndedAt is null));
    }

    [Fact]
    public void GroupSignalIsCoveredByOpenCityEvent()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0));

        var created = OutageEventPlanner.ApplySignal(events,
            new OutageSignal(Dtek, DtekGroups[0], OutageEventSourceType.Fact, OutageEventSourceKind.Start, T0.AddMinutes(5)));

        Assert.Empty(created);
        Assert.Single(events);
    }

    [Fact]
    public void LateStartPostDoesNotReopenClosedEvent()
    {
        // Пост «введені» о 15:30 обробили після того, як о 17:00 подію закрили
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0.AddMinutes(-10)));
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.End, T0.AddHours(1.5)));

        var created = OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0) with { MessageId = 101 });

        Assert.Empty(created);
    }

    [Fact]
    public void StaleYasnoDoesNotReopenChannelCancelledEvent()
    {
        // Канал скасував о 18:00, а Yasno ще годину показує EmergencyShutdowns — це запізнення API
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.End, T0.AddHours(2)));

        var created = OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0.AddHours(2).AddMinutes(1));

        Assert.Empty(created);
        Assert.Single(events);
    }

    [Fact]
    public void YasnoCanOpenNewEventAfterItClearedOnce()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0);
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.End, T0.AddHours(2)));
        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(0), T0.AddHours(3));

        var created = OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(12), T0.AddHours(6));

        Assert.Single(created);
        Assert.Contains(events[0].Sources, s => s.Source == OutageEventSourceType.Yasno && s.Kind == OutageEventSourceKind.End);
    }

    [Fact]
    public void FactOnlyEventIsProbableAndUpgradedByConfirmation()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events,
            new OutageSignal(Dtek, null, OutageEventSourceType.Fact, OutageEventSourceKind.Start, T0));
        Assert.Equal(OutageEventConfidence.Probable, Assert.Single(events).Confidence);

        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0.AddMinutes(20)));

        Assert.Equal(OutageEventConfidence.Confirmed, Assert.Single(events).Confidence);
    }

    [Fact]
    public void OtherDsoEventsAreUntouched()
    {
        var events = new List<OutageEvent>();
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.Start, T0, dso: 303));

        OutageEventPlanner.ApplyYasnoState(events, Dtek, Yasno(0), T0.AddHours(1));
        OutageEventPlanner.ApplySignal(events, Channel(OutageEventSourceKind.End, T0.AddHours(1)));

        Assert.Null(Assert.Single(events).EndedAt);
    }
}
