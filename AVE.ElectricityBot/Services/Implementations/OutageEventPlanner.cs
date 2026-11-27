using AVE.ElectricityBot.Data.Entities;

namespace AVE.ElectricityBot.Services.Implementations;

/// <summary>
/// Сигнал про екстрене відключення від одного джерела. <see cref="GroupId"/> = null — усе місто.
/// </summary>
public sealed record OutageSignal(
    int DsoId,
    short? GroupId,
    OutageEventSourceType Source,
    OutageEventSourceKind Kind,
    DateTime At,
    string? Channel = null,
    long? MessageId = null,
    string? Excerpt = null);

/// <summary>
/// Логіка подій екстрених відключень без БД: працює зі списком недавніх подій одного DSO
/// (відкриті й закриті за останню добу), змінює їх на місці й повертає нові.
/// </summary>
public static class OutageEventPlanner
{
    /// <summary>
    /// Частка груп зі статусом EmergencyShutdowns, з якої це подія на все місто
    /// </summary>
    public const double CityShare = 2.0 / 3.0;

    /// <summary>
    /// Охоплення за станом Yasno: усе місто (≥ 2/3 груп) або перелік груп
    /// </summary>
    public static (bool City, IReadOnlyList<short> Groups) ResolveYasnoScope(IReadOnlyDictionary<short, bool> emergencyByGroup)
    {
        var groups = emergencyByGroup.Where(g => g.Value).Select(g => g.Key).OrderBy(g => g).ToList();
        if (emergencyByGroup.Count == 0 || groups.Count == 0)
            return (false, []);

        return groups.Count >= emergencyByGroup.Count * CityShare ? (true, []) : (false, groups);
    }

    /// <summary>
    /// Застосувати поточний стан Yasno для DSO. Yasno — сигнал рівня («зараз діє»), тож:
    /// відкриваємо/підтверджуємо події для поточного охоплення і закриваємо ті, які Yasno підтверджував раніше,
    /// а тепер ні. Події, яких Yasno не підтверджував (лише канали), Yasno не закриває: API часто запізнюється.
    /// </summary>
    public static List<OutageEvent> ApplyYasnoState(
        List<OutageEvent> events, int dsoId, IReadOnlyDictionary<short, bool> emergencyByGroup, DateTime at)
    {
        var created = new List<OutageEvent>();
        var (city, groups) = ResolveYasnoScope(emergencyByGroup);

        // Спершу закриваємо те, що Yasno більше не підтверджує (інакше старти груп «прилипли» б до міської події,
        // яку цей самий виклик закриває)
        var end = new OutageSignal(dsoId, null, OutageEventSourceType.Yasno, OutageEventSourceKind.End, at);
        foreach (var e in Open(events, dsoId).ToList())
        {
            if (!HasSource(e, OutageEventSourceType.Yasno, OutageEventSourceKind.Start))
                continue;

            // Місто: події груп не закриваємо тут — їх поглине подія міста (Superseded)
            var stillActive = city || (e.GroupId is { } g && groups.Contains(g));
            if (!stillActive)
                Close(e, end, OutageEventEndReason.ApiCleared);
        }

        // Канал скасував подію, яку підтверджував Yasno, а Yasno відтоді ще не прибирав статус — це запізнення API,
        // а не нове відключення. Не відкриваємо знову, доки Yasno не «погодиться» (не прибере статус хоча б раз)
        var cancelledAwaitingYasno = events
            .Where(e => e.DsoId == dsoId && e.EndReason == OutageEventEndReason.Cancelled
                        && HasSource(e, OutageEventSourceType.Yasno, OutageEventSourceKind.Start)
                        && !HasSource(e, OutageEventSourceType.Yasno, OutageEventSourceKind.End))
            .ToList();

        if (!city && groups.Count == 0)
        {
            foreach (var e in cancelledAwaitingYasno)
                AddSource(e, end);
            return created;
        }

        if (cancelledAwaitingYasno.Count > 0)
            return created;

        if (city)
        {
            Start(events, created, new OutageSignal(dsoId, null, OutageEventSourceType.Yasno, OutageEventSourceKind.Start, at));
        }
        else
        {
            foreach (var group in groups)
                Start(events, created, new OutageSignal(dsoId, group, OutageEventSourceType.Yasno, OutageEventSourceKind.Start, at));
        }

        return created;
    }

    /// <summary>
    /// Застосувати разовий сигнал (пост каналу, пізніше — факт точок)
    /// </summary>
    public static List<OutageEvent> ApplySignal(List<OutageEvent> events, OutageSignal signal)
    {
        var created = new List<OutageEvent>();
        if (signal.Kind == OutageEventSourceKind.Start)
        {
            Start(events, created, signal);
        }
        else
        {
            // Кінець на все місто закриває і подію міста, і події груп; кінець групи — лише її
            foreach (var e in Open(events, signal.DsoId).Where(e => signal.GroupId is null || e.GroupId == signal.GroupId).ToList())
                Close(e, signal, signal.Source == OutageEventSourceType.Fact ? OutageEventEndReason.FactRestored : OutageEventEndReason.Cancelled);
        }

        return created;
    }

    private static void Start(List<OutageEvent> events, List<OutageEvent> created, OutageSignal signal)
    {
        var open = Open(events, signal.DsoId).ToList();

        // Група вже покрита подією на все місто — окрема подія групи не потрібна
        var target = open.FirstOrDefault(e => e.GroupId == signal.GroupId)
                     ?? (signal.GroupId is not null ? open.FirstOrDefault(e => e.GroupId is null) : null);

        if (target is null)
        {
            // Запізнілий пост (обробили пізніше, ніж подія вже закрилась) — не відкриваємо її знову.
            // Yasno — поточний стан, запізнілим не буває
            if (signal.Source != OutageEventSourceType.Yasno
                && events.Any(e => e.DsoId == signal.DsoId && e.EndedAt is { } ended && ended >= signal.At
                                && (e.GroupId == signal.GroupId || e.GroupId is null)))
                return;

            target = new OutageEvent
            {
                DsoId = signal.DsoId,
                GroupId = signal.GroupId,
                StartedAt = signal.At,
                Confidence = Confidence(signal.Source),
                UpdatedAt = signal.At,
            };
            events.Add(target);
            created.Add(target);
        }

        if (signal.At < target.StartedAt)
            target.StartedAt = signal.At;
        if (Confidence(signal.Source) > target.Confidence)
            target.Confidence = Confidence(signal.Source);
        AddSource(target, signal);

        // Подія на все місто поглинає відкриті події груп
        if (target.GroupId is null)
        {
            foreach (var e in Open(events, signal.DsoId).Where(e => e.GroupId is not null).ToList())
            {
                e.EndedAt = signal.At;
                e.EndReason = OutageEventEndReason.Superseded;
                e.UpdatedAt = signal.At;
            }
        }
    }

    private static void Close(OutageEvent e, OutageSignal signal, OutageEventEndReason reason)
    {
        e.EndedAt = signal.At < e.StartedAt ? e.StartedAt : signal.At;
        e.EndReason = reason;
        e.UpdatedAt = signal.At;
        AddSource(e, signal);
    }

    private static void AddSource(OutageEvent e, OutageSignal signal)
    {
        if (HasSource(e, signal.Source, signal.Kind))
            return;

        e.Sources.Add(new OutageEventSource
        {
            Source = signal.Source,
            Kind = signal.Kind,
            DetectedAt = signal.At,
            Channel = signal.Channel,
            MessageId = signal.MessageId,
            Excerpt = signal.Excerpt,
        });
        e.UpdatedAt = signal.At;
    }

    private static bool HasSource(OutageEvent e, OutageEventSourceType source, OutageEventSourceKind kind) =>
        e.Sources.Any(s => s.Source == source && s.Kind == kind);

    private static IEnumerable<OutageEvent> Open(List<OutageEvent> events, int dsoId) =>
        events.Where(e => e.DsoId == dsoId && e.EndedAt is null);

    private static OutageEventConfidence Confidence(OutageEventSourceType source) =>
        source == OutageEventSourceType.Fact ? OutageEventConfidence.Probable : OutageEventConfidence.Confirmed;
}
