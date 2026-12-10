using LightingScada.Core;
using LightingSimulator.Model;

namespace LightingSimulator.Sensors;

/// <summary>
/// Датчик присутності (руху) у зоні. Дискретний: 1 — є люди, 0 — немає.
/// </summary>
public class PresenceSensor : Sensor
{
    private readonly LightingZone _zone;

    public PresenceSensor(LightingZone zone)
        : base($"Присутність ({zone.Info.Name})", Topics.Presence(zone.Info.Id), "")
    {
        _zone = zone;
    }

    public bool IsOccupied => Value >= 0.5;

    public override void Measure()
    {
        Value = _zone.Occupancy.IsOccupied ? 1 : 0;
    }
}
