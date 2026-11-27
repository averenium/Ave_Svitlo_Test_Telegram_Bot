using System.ComponentModel.DataAnnotations;

namespace AVE.ElectricityBot.Data.Entities;

/// <summary>
/// Ручна правка точки моніторингу, накладається колектором поверх фіду:
/// задати групу точці без групи, виправити помилкову групу або приховати биту точку.
/// Поки редагується через SQL.
/// </summary>
public class LightPointOverride
{
    /// <summary>
    /// Канал точки (як у light_points.channel_id). Правка може існувати раніше за саму точку, тому без FK
    /// </summary>
    [Key]
    [MaxLength(100)]
    public string ChannelId { get; set; } = string.Empty;

    /// <summary>
    /// Група замість указаної у фіді; null — як у фіді
    /// </summary>
    public short? GroupId { get; set; }

    /// <summary>
    /// Не враховувати точку взагалі
    /// </summary>
    public bool Hidden { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }

    public DateTime UpdatedAt { get; set; }
}
