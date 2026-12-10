using ScadaWebUI.Data;

namespace ScadaWebUI.Services;

/// <summary>
/// Фонова служба: кожні History:IntervalSeconds секунд автоматично записує зріз показань у БД.
/// Саме з цих даних будуються історія, тренди та експорт у CSV.
/// </summary>
public class HistoryRecorder : BackgroundService
{
    private readonly SnapshotBuilder _snapshots;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<HistoryRecorder> _logger;
    private readonly TimeSpan _interval;

    public HistoryRecorder(
        SnapshotBuilder snapshots,
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<HistoryRecorder> logger)
    {
        _snapshots = snapshots;
        _scopeFactory = scopeFactory;
        _logger = logger;

        int seconds = int.TryParse(config["History:IntervalSeconds"], out int s) && s >= 2 ? s : 10;
        _interval = TimeSpan.FromSeconds(seconds);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                List<SensorSample> samples = _snapshots.Build("auto");
                if (samples.Count == 0)
                {
                    continue;
                }

                using IServiceScope scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.SensorSamples.AddRange(samples);
                await db.SaveChangesAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Не вдалося записати історію: {Message}", ex.Message);
            }
        }
    }
}
