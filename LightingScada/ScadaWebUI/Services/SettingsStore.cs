using LightingScada.Core;
using Microsoft.EntityFrameworkCore;
using ScadaWebUI.Data;

namespace ScadaWebUI.Services;

/// <summary>
/// Зберігає в пам'яті поточні уставки автоматики та аварійні межі (копія з БД),
/// щоб фонова служба MQTT могла швидко перевіряти кожне показання без звернення до БД.
/// </summary>
public class SettingsStore
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly object _lock = new();
    private ControlSettings _control = new();
    private List<AlarmLimit> _limits = new();

    public SettingsStore(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public ControlSettings Control
    {
        get { lock (_lock) return _control; }
    }

    public IReadOnlyList<AlarmLimit> Limits
    {
        get { lock (_lock) return _limits.ToList(); }
    }

    public AlarmLimit? FindLimit(string topic)
    {
        lock (_lock) return _limits.FirstOrDefault(l => l.Topic == topic);
    }

    /// <summary>Завантажує налаштування з БД; при першому запуску записує значення за замовчуванням.</summary>
    public async Task LoadAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        ControlSettingsRecord? record = await db.ControlSettings.FirstOrDefaultAsync();
        if (record == null)
        {
            var defaults = new ControlSettings();
            record = new ControlSettingsRecord
            {
                LuxOnBelow = defaults.LuxOnBelow,
                LuxOffAbove = defaults.LuxOffAbove,
                OffDelaySeconds = defaults.OffDelaySeconds,
                UpdatedBy = "system",
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            db.ControlSettings.Add(record);
        }

        foreach (AlarmLimit def in DefaultLimits())
        {
            if (!await db.AlarmLimits.AnyAsync(l => l.Topic == def.Topic))
            {
                db.AlarmLimits.Add(def);
            }
        }

        await db.SaveChangesAsync();

        List<AlarmLimit> limits = await db.AlarmLimits.AsNoTracking().OrderBy(l => l.Id).ToListAsync();
        lock (_lock)
        {
            _control = record.ToSettings();
            _limits = limits;
        }
    }

    public async Task SaveControlAsync(ControlSettings settings, string userName)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        ControlSettingsRecord record = await db.ControlSettings.FirstAsync();
        record.LuxOnBelow = settings.LuxOnBelow;
        record.LuxOffAbove = settings.LuxOffAbove;
        record.OffDelaySeconds = settings.OffDelaySeconds;
        record.UpdatedBy = userName;
        record.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        lock (_lock) _control = settings;
    }

    public async Task<AlarmLimit?> SaveLimitAsync(int id, double? low, double? high)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        AlarmLimit? limit = await db.AlarmLimits.FindAsync(id);
        if (limit == null)
        {
            return null;
        }

        limit.Low = low;
        limit.High = high;
        await db.SaveChangesAsync();

        List<AlarmLimit> limits = await db.AlarmLimits.AsNoTracking().OrderBy(l => l.Id).ToListAsync();
        lock (_lock) _limits = limits;
        return limit;
    }

    private static IEnumerable<AlarmLimit> DefaultLimits()
    {
        foreach (ZoneInfo zone in BuildingLayout.Zones)
        {
            yield return new AlarmLimit
            {
                Topic = Topics.Illuminance(zone.Id),
                Name = $"Освітленість — {zone.Name}",
                Unit = "lx",
                Low = Math.Round(zone.LampLux * 0.4),
                High = null,
                OnlyWhenLampOn = true,
                Description = "Світильник увімкнений, а освітленість нижче мінімальної — лампа не світить (несправна)."
            };
        }

        yield return new AlarmLimit
        {
            Topic = Topics.TotalPower,
            Name = "Споживана потужність освітлення",
            Unit = "W",
            Low = null,
            High = BuildingLayout.TotalLampPowerW + 10,
            OnlyWhenLampOn = false,
            Description = "Споживання вище допустимого — перевантаження лінії освітлення."
        };
    }
}
