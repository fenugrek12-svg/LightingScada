using LightingScada.Core;
using ScadaWebUI.Data;
using ScadaWebUI.Notifications;

namespace ScadaWebUI.Services;

/// <summary>Активна (не знята) аварія для відображення на мнемосхемі.</summary>
public record ActiveAlarm(string Topic, string Title, string Text, DateTimeOffset SinceUtc);

/// <summary>
/// Серверна перевірка показань на вихід за допустимі межі (розвиток AlarmMonitor з ЛР13).
///  • Аварія фіксується, якщо порушення триває 2 вимірювання поспіль (захист від хибних спрацювань).
///  • Сповіщення надсилається лише при зміні стану: «норма → аварія» та «аварія → норма».
///  • Між повторними аваріями по тому самому параметру — пауза Cooldown (захист від спаму в Telegram).
///  • Кожна зміна стану записується в журнал аварій (таблиця AlarmEvents).
/// </summary>
public class AlarmMonitor
{
    private const int ConfirmSamples = 2;
    private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);

    private readonly SettingsStore _settings;
    private readonly LampStateCache _lamps;
    private readonly NotificationService _notifications;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AlarmMonitor> _logger;
    private readonly Dictionary<string, AlarmState> _states = new();
    private readonly object _lock = new();

    public AlarmMonitor(
        SettingsStore settings,
        LampStateCache lamps,
        NotificationService notifications,
        IServiceScopeFactory scopeFactory,
        ILogger<AlarmMonitor> logger)
    {
        _settings = settings;
        _lamps = lamps;
        _notifications = notifications;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public IReadOnlyList<ActiveAlarm> GetActive()
    {
        lock (_lock)
        {
            return _states
                .Where(kv => kv.Value.Active)
                .Select(kv => new ActiveAlarm(kv.Key, kv.Value.Title, kv.Value.Text, kv.Value.SinceUtc))
                .OrderBy(a => a.SinceUtc)
                .ToList();
        }
    }

    public bool IsActive(string topic)
    {
        lock (_lock) return _states.TryGetValue(topic, out var s) && s.Active;
    }

    public async Task CheckAsync(string topic, double value)
    {
        AlarmLimit? limit = _settings.FindLimit(topic);
        if (limit == null)
        {
            return;
        }

        string? zoneId = Topics.ZoneFromTopic(topic);
        bool applies = !limit.OnlyWhenLampOn || (zoneId != null && _lamps.IsOn(zoneId));

        string? violation = null;
        if (applies)
        {
            if (limit.Low.HasValue && value < limit.Low.Value)
                violation = $"нижче мінімуму {limit.Low:F0}";
            else if (limit.High.HasValue && value > limit.High.Value)
                violation = $"вище максимуму {limit.High:F0}";
        }

        string unit = UnitText(limit.Unit);
        string time = DateTime.Now.ToString("HH:mm:ss");
        AlarmEvent? journalEntry = null;
        string? message = null;

        lock (_lock)
        {
            if (!_states.TryGetValue(topic, out AlarmState? state))
            {
                state = new AlarmState();
                _states[topic] = state;
            }

            if (violation != null)
            {
                state.ViolationCount++;
                if (!state.Active && state.ViolationCount >= ConfirmSamples)
                {
                    state.Active = true;
                    state.SinceUtc = DateTimeOffset.UtcNow;
                    state.Title = AlarmTitle(limit);
                    state.Text = $"{value:F0} {unit} — {violation} {unit}";

                    journalEntry = NewEvent(topic, state.Title, true, value, limit.Unit,
                        $"{state.Text}. {limit.Description}");

                    if (DateTimeOffset.UtcNow - state.LastSentUtc >= Cooldown)
                    {
                        state.AlarmSent = true;
                        state.LastSentUtc = DateTimeOffset.UtcNow;
                        message = $"🔴 АВАРІЯ {time}\n{state.Title}\n{limit.Name}: {state.Text}\n{limit.Description}";
                    }
                }
                else if (state.Active)
                {
                    state.Text = $"{value:F0} {unit} — {violation} {unit}";
                }
            }
            else
            {
                state.ViolationCount = 0;
                if (state.Active)
                {
                    state.Active = false;
                    string why = applies ? $"{value:F0} {unit}" : "світильник вимкнено";
                    journalEntry = NewEvent(topic, state.Title, false, value, limit.Unit, $"Повернення до норми: {why}");

                    if (state.AlarmSent)
                    {
                        state.AlarmSent = false;
                        message = $"🟢 НОРМА {time}\n{state.Title}\n{limit.Name}: {why}";
                    }
                }
            }
        }

        if (journalEntry != null)
        {
            await SaveEventAsync(journalEntry);
        }

        if (message != null)
        {
            await _notifications.SendAsync(message);
        }
    }

    private static string AlarmTitle(AlarmLimit limit)
    {
        string? zoneId = Topics.ZoneFromTopic(limit.Topic);
        ZoneInfo? zone = zoneId != null ? BuildingLayout.FindZone(zoneId) : null;

        if (limit.OnlyWhenLampOn && zone != null)
            return $"Лампа не світить — {zone.Name}";

        if (limit.Topic == Topics.TotalPower)
            return "Перевантаження лінії освітлення";

        return $"Вихід за межі — {limit.Name}";
    }

    private static AlarmEvent NewEvent(string topic, string title, bool raised, double value, string unit, string message) => new()
    {
        AlarmKey = topic,
        Title = title,
        IsRaised = raised,
        Value = Math.Round(value, 1),
        Unit = unit,
        Message = message,
        TimeUtc = DateTimeOffset.UtcNow
    };

    private async Task SaveEventAsync(AlarmEvent entry)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.AlarmEvents.Add(entry);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Не вдалося записати подію аварії в БД: {Message}", ex.Message);
        }
    }

    private static string UnitText(string unit) => unit switch
    {
        "lx" => "лк",
        "W" => "Вт",
        _ => unit
    };

    private class AlarmState
    {
        public bool Active { get; set; }
        public int ViolationCount { get; set; }
        public bool AlarmSent { get; set; }
        public DateTimeOffset LastSentUtc { get; set; } = DateTimeOffset.MinValue;
        public DateTimeOffset SinceUtc { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }
}
