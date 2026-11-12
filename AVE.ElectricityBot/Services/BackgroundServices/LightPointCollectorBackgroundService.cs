using AVE.ElectricityBot.Configuration;
using AVE.ElectricityBot.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace AVE.ElectricityBot.Services.BackgroundServices;

/// <summary>
/// Фонова служба збору фактичного стану світла по точках svitlobot (за замовчуванням раз на 5 хвилин)
/// </summary>
public class LightPointCollectorBackgroundService : BackgroundService
{
    private static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    private readonly ILightPointCollectorService _collector;
    private readonly IOptionsMonitor<LightMonitorConfiguration> _config;
    private readonly ILogger<LightPointCollectorBackgroundService> _logger;

    public LightPointCollectorBackgroundService(
        ILightPointCollectorService collector,
        IOptionsMonitor<LightMonitorConfiguration> config,
        ILogger<LightPointCollectorBackgroundService> logger)
    {
        _collector = collector;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Фонова служба збору точок світла запущена. Інтервал: {Interval}", GetInterval());

        // Невелика затримка, щоб не навантажувати старт застосунку
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            if (_config.CurrentValue.Enabled)
            {
                try
                {
                    await _collector.CollectAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Помилка під час збору точок світла");
                }
            }

            await Task.Delay(GetInterval(), stoppingToken);
        }

        _logger.LogInformation("Фонова служба збору точок світла зупинена");
    }

    private TimeSpan GetInterval()
    {
        var interval = _config.CurrentValue.Interval;
        return interval < MinInterval ? MinInterval : interval;
    }
}
