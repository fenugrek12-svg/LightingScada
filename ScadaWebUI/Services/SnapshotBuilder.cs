using LightingScada.Core;
using ScadaWebUI.Data;

namespace ScadaWebUI.Services;

/// <summary>
/// Формує «зріз» поточних показань для запису в БД: усі свіжі показання датчиків
/// і стани світильників (1 — увімкнено, 0 — вимкнено).
/// </summary>
public class SnapshotBuilder
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(30);

    private readonly TelemetryCache _telemetry;
    private readonly LampStateCache _lamps;

    public SnapshotBuilder(TelemetryCache telemetry, LampStateCache lamps)
    {
        _telemetry = telemetry;
        _lamps = lamps;
    }

    public List<SensorSample> Build(string savedBy)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var samples = new List<SensorSample>();

        foreach (SensorReading r in _telemetry.GetAll())
        {
            if (now - r.MeasuredAtUtc > MaxAge)
            {
                continue; // застарілі дані (симулятор зупинено) не зберігаємо
            }

            samples.Add(new SensorSample
            {
                Topic = r.Topic,
                Value = r.Value,
                Unit = r.Unit,
                MeasuredAtUtc = r.MeasuredAtUtc,
                SavedBy = savedBy
            });
        }

        if (samples.Count == 0)
        {
            return samples;
        }

        foreach (LampState lamp in _lamps.GetAll())
        {
            samples.Add(new SensorSample
            {
                Topic = Topics.LampState(lamp.ZoneId),
                Value = lamp.IsOn ? 1 : 0,
                Unit = "",
                MeasuredAtUtc = now,
                SavedBy = savedBy
            });
        }

        return samples;
    }
}
