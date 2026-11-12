using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Фактичний стан світла за даними точки моніторингу (svitlobot-канал)
/// </summary>
public enum LightStatus
{
    /// <summary>
    /// Статус невідомий: точка давно не виходила на зв'язок (svitlobot status = 3)
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// Світло є (svitlobot status = 1)
    /// </summary>
    On = 1,

    /// <summary>
    /// Світла немає (svitlobot status = 2)
    /// </summary>
    Off = 2,
}

/// <summary>
/// Точка моніторингу світла (svitlobot-канал за адресою) з поточним станом.
/// Один рядок на канал, оновлюється при кожному зборі.
/// </summary>
[Index(nameof(GroupId), Name = "ix_light_points_group_id")]
[Index(nameof(LastSeenAt), Name = "ix_light_points_last_seen_at")]
public class LightPoint
{
    /// <summary>
    /// Username svitlobot-каналу без @ (наприклад: svitlobot_nauky24)
    /// </summary>
    [Key]
    [MaxLength(100)]
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>
    /// Адреса так, як її віддає джерело (наприклад: "Дніпро -> Науки 24")
    /// </summary>
    [Required]
    [MaxLength(300)]
    public string Address { get; set; } = string.Empty;

    /// <summary>
    /// Населений пункт з адреси (наприклад: "Дніпро")
    /// </summary>
    [MaxLength(100)]
    public string? City { get; set; }

    /// <summary>
    /// Адреса без населеного пункту (наприклад: "Науки 24")
    /// </summary>
    [MaxLength(300)]
    public string? Street { get; set; }

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    /// <summary>
    /// Група відключень (<see cref="OutageGroup"/>), якщо власник точки вказав групу й DSO.
    /// Якщо групу вказано без DSO або її немає в довіднику — null, а текст лишається в <see cref="GroupRaw"/>.
    /// </summary>
    public short? GroupId { get; set; }

    /// <summary>
    /// ID оператора DSO (301 - ДТЕК, 303 - ЦЕК), якщо вказаний
    /// </summary>
    public int? DsoId { get; set; }

    /// <summary>
    /// Сирий текст групи з джерела (наприклад: "Дніпро (ДТЕК) — група 5.1")
    /// </summary>
    [MaxLength(200)]
    public string? GroupRaw { get; set; }

    /// <summary>
    /// Поточний стан світла
    /// </summary>
    public LightStatus Status { get; set; }

    /// <summary>
    /// З якого часу діє поточний стан (UTC), «Світло є вже ...»
    /// </summary>
    public DateTime StatusSince { get; set; }

    /// <summary>
    /// Час актуальності даних джерела (UTC), «Станом на ...»
    /// </summary>
    public DateTime ObservedAt { get; set; }

    /// <summary>
    /// Кількість підписників каналу
    /// </summary>
    public int? Subscribers { get; set; }

    /// <summary>
    /// Коли точку вперше побачили в джерелі (UTC)
    /// </summary>
    public DateTime FirstSeenAt { get; set; }

    /// <summary>
    /// Коли точку востаннє побачили в джерелі (UTC). Якщо давно — точку прибрали з карти.
    /// </summary>
    public DateTime LastSeenAt { get; set; }
}
