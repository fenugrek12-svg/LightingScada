using System.Collections.Concurrent;
using LightingScada.Core;

namespace ScadaWebUI.Services;

/// <summary>Останнє отримане показання датчика.</summary>
public record SensorReading(string Topic, double Value, string Unit, DateTimeOffset MeasuredAtUtc);

/// <summary>
/// Потокобезпечний кеш останніх показань датчиків і модельного часу симулятора.
/// Наповнюється фоновою службою MQTT, читається контролерами.
/// </summary>
public class TelemetryCache
{
    private readonly ConcurrentDictionary<string, SensorReading> _readings = new();

    public SimClockMessage? SimClock { get; private set; }

    public DateTimeOffset? LastMessageUtc { get; private set; }

    public void Update(SensorReading reading)
    {
        _readings[reading.Topic] = reading;
        LastMessageUtc = DateTimeOffset.UtcNow;
    }

    public void UpdateClock(SimClockMessage clock) => SimClock = clock;

    public SensorReading? Get(string topic) => _readings.TryGetValue(topic, out var r) ? r : null;

    public IReadOnlyList<SensorReading> GetAll() => _readings.Values.ToList();

    /// <summary>Чи надходять дані від симулятора (останнє повідомлення не старше 10 с).</summary>
    public bool IsSimulatorOnline =>
        LastMessageUtc.HasValue && DateTimeOffset.UtcNow - LastMessageUtc.Value < TimeSpan.FromSeconds(10);
}
