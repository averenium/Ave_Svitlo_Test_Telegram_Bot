using AVE.ElectricityBot.Services.Implementations;

namespace AVE.ElectricityBot.Services.Interfaces;

/// <summary>
/// Події екстрених відключень: відкриття, підтвердження й закриття за сигналами різних джерел
/// </summary>
public interface IOutageEventService
{
    /// <summary>
    /// Поточний стан Yasno для DSO: для кожної групи (id з довідника) — чи стоїть статус EmergencyShutdowns на сьогодні
    /// </summary>
    Task ApplyYasnoStateAsync(int dsoId, IReadOnlyDictionary<short, bool> emergencyByGroup, CancellationToken cancellationToken = default);

    /// <summary>
    /// Пост каналу: якщо це загальноміський пост про введення чи скасування екстрених — оновити події
    /// </summary>
    Task ApplyChannelPostAsync(string text, ChannelMessageInfo info, string channel, long messageId, DateTime publishedUtc,
        CancellationToken cancellationToken = default);
}
