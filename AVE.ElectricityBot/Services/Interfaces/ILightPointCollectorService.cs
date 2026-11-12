namespace AVE.ElectricityBot.Services.Interfaces;

/// <summary>
/// Збір фактичного стану світла по точках моніторингу (svitlobot) у БД
/// </summary>
public interface ILightPointCollectorService
{
    /// <summary>
    /// Завантажити фід, оновити поточний стан точок і дописати історію змін
    /// </summary>
    Task<LightPointCollectResult> CollectAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Підсумок одного збору
/// </summary>
public sealed record LightPointCollectResult(
    int FeedPoints,
    int CityPoints,
    int NewPoints,
    int StatusChanges);
