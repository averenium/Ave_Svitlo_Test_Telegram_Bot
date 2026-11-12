namespace AVE.ElectricityBot.Configuration;

/// <summary>
/// Налаштування збору фактичного стану світла з карти svitlobot (секція "LightMonitor")
/// </summary>
public class LightMonitorConfiguration
{
    /// <summary>
    /// Чи увімкнений фоновий збір
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Адреса фіду точок. Той самий фід використовує ggswatch.com
    /// (ua-settlements-*.json на ggswatch — лише статичний довідник населених пунктів).
    /// </summary>
    public string SourceUrl { get; set; } = "https://api.svitlobot.in.ua/website/getChannelsForMap";

    /// <summary>
    /// Інтервал збору. Джерело кешується на CDN 30 с, фід ~0.5 МБ на всю Україну,
    /// тож частіше ніж раз на кілька хвилин сенсу немає.
    /// </summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Населений пункт, точки якого зберігаємо
    /// </summary>
    public string City { get; set; } = "Дніпро";
}
