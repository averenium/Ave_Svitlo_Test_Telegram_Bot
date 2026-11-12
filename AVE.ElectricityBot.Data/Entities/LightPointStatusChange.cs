using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Історія змін стану світла точки моніторингу. Пишеться лише при зміні стану,
/// тож інтервал «світла немає» = від StatusSince цього запису до StatusSince наступного.
/// </summary>
[Index(nameof(ChannelId), nameof(StatusSince), nameof(Status), IsUnique = true, Name = "ix_light_point_status_changes_channel_since_status")]
[Index(nameof(GroupId), nameof(StatusSince), Name = "ix_light_point_status_changes_group_since")]
public class LightPointStatusChange
{
    [Key]
    public long Id { get; set; }

    /// <summary>
    /// Username svitlobot-каналу (ключ <see cref="LightPoint"/>)
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>
    /// Новий стан
    /// </summary>
    public LightStatus Status { get; set; }

    /// <summary>
    /// Коли стан змінився за даними джерела (UTC)
    /// </summary>
    public DateTime StatusSince { get; set; }

    /// <summary>
    /// Коли зміну помітив збирач (UTC)
    /// </summary>
    public DateTime ObservedAt { get; set; }

    /// <summary>
    /// Група точки на момент зміни (точка може змінити групу)
    /// </summary>
    public short? GroupId { get; set; }

    /// <summary>
    /// DSO точки на момент зміни
    /// </summary>
    public int? DsoId { get; set; }
}
