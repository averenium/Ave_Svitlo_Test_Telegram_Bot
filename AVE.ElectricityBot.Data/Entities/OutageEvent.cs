using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Наскільки подія підтверджена
/// </summary>
public enum OutageEventConfidence
{
    /// <summary>
    /// Ймовірна: виявлена лише за фактом точок
    /// </summary>
    Probable = 1,

    /// <summary>
    /// Підтверджена Yasno або постом каналу
    /// </summary>
    Confirmed = 2,
}

/// <summary>
/// Чому подія завершилась
/// </summary>
public enum OutageEventEndReason
{
    None = 0,

    /// <summary>
    /// Пост каналу «екстрені скасовано»
    /// </summary>
    Cancelled = 1,

    /// <summary>
    /// Yasno прибрав статус EmergencyShutdowns
    /// </summary>
    ApiCleared = 2,

    /// <summary>
    /// Точки знову відповідають графіку (для ймовірних подій)
    /// </summary>
    FactRestored = 3,

    /// <summary>
    /// Подію групи поглинула подія на все місто
    /// </summary>
    Superseded = 4,
}

/// <summary>
/// Джерело сигналу про подію
/// </summary>
public enum OutageEventSourceType
{
    Yasno = 1,
    Channel = 2,
    Fact = 3,
}

/// <summary>
/// Що підтверджує джерело: початок чи кінець
/// </summary>
public enum OutageEventSourceKind
{
    Start = 1,
    End = 2,
}

/// <summary>
/// Екстрене відключення (у каналах — «екстрені» або «аварійні», це одна категорія).
/// Охоплення: група (<see cref="GroupId"/>) або все місто для DSO (<see cref="GroupId"/> = null).
/// </summary>
[Index(nameof(DsoId), nameof(EndedAt), Name = "ix_outage_events_dso_ended")]
[Index(nameof(StartedAt), Name = "ix_outage_events_started_at")]
public class OutageEvent
{
    [Key]
    public long Id { get; set; }

    public int DsoId { get; set; }

    /// <summary>
    /// Група, або null — подія на все місто
    /// </summary>
    public short? GroupId { get; set; }

    /// <summary>
    /// Початок (UTC): найраніший сигнал будь-якого джерела
    /// </summary>
    public DateTime StartedAt { get; set; }

    /// <summary>
    /// Кінець (UTC); null — подія триває
    /// </summary>
    public DateTime? EndedAt { get; set; }

    public OutageEventConfidence Confidence { get; set; }

    public OutageEventEndReason EndReason { get; set; }

    /// <summary>
    /// Остання зміна запису (UTC)
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    public List<OutageEventSource> Sources { get; set; } = [];
}

/// <summary>
/// Підтвердження початку або кінця події конкретним джерелом. Одне джерело — одне підтвердження кожного виду.
/// </summary>
[Index(nameof(EventId), nameof(Source), nameof(Kind), IsUnique = true, Name = "ix_outage_event_sources_event_source_kind")]
public class OutageEventSource
{
    [Key]
    public long Id { get; set; }

    public long EventId { get; set; }

    public OutageEventSourceType Source { get; set; }

    public OutageEventSourceKind Kind { get; set; }

    /// <summary>
    /// Коли джерело це повідомило (UTC): час посту, час перевірки Yasno чи збору точок
    /// </summary>
    public DateTime DetectedAt { get; set; }

    /// <summary>
    /// Канал (для постів)
    /// </summary>
    [MaxLength(100)]
    public string? Channel { get; set; }

    public long? MessageId { get; set; }

    /// <summary>
    /// Перший рядок посту (публічний текст каналу), щоб було видно, на що зреагували
    /// </summary>
    [MaxLength(300)]
    public string? Excerpt { get; set; }
}
