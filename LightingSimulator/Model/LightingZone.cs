using LightingScada.Core;
using LightingSimulator.Actuators;
using LightingSimulator.Sensors;

namespace LightingSimulator.Model;

/// <summary>
/// Зона освітлення: датчики освітленості й присутності, світильник та стан керування.
/// </summary>
public class LightingZone
{
    public LightingZone(ZoneInfo info, DaylightModel daylight, Random random, OccupancyModel occupancy)
    {
        Info = info;
        Lamp = new LedLamp(info);
        Occupancy = occupancy;
        Illuminance = new IlluminanceSensor(this, daylight, random);
        Presence = new PresenceSensor(this);
    }

    public ZoneInfo Info { get; }
    public LedLamp Lamp { get; }
    public OccupancyModel Occupancy { get; }
    public IlluminanceSensor Illuminance { get; }
    public PresenceSensor Presence { get; }

    /// <summary>Поточний режим керування зоною (авто / ручний).</summary>
    public LampMode Mode { get; set; } = LampMode.Auto;

    /// <summary>Коли востаннє датчик бачив людей (для затримки вимкнення).</summary>
    public DateTime LastPresenceUtc { get; set; } = DateTime.MinValue;

    /// <summary>Причина останнього перемикання (передається на мнемосхему).</summary>
    public string LastReason { get; set; } = "Початковий стан";

    public DateTimeOffset LastChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public IEnumerable<Sensor> Sensors => new Sensor[] { Illuminance, Presence };
}
