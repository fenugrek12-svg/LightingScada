using LightingScada.Core;
using LightingSimulator.Sensors;

namespace LightingSimulator.Model;

/// <summary>
/// Об'єкт керування — будівля з кількома зонами освітлення та спільним лічильником потужності.
/// </summary>
public class Building
{
    /// <summary>Додаткове стороннє навантаження при імітації аварії «перевантаження лінії», Вт.</summary>
    public const double OverloadPowerW = 70;

    public Building(Random random)
    {
        Daylight = new DaylightModel();

        Zones = BuildingLayout.Zones
            .Select(info => new LightingZone(info, Daylight, random, CreateOccupancy(info, random)))
            .ToList();

        PowerMeter = new PowerMeter(this, random);
    }

    public DaylightModel Daylight { get; }
    public List<LightingZone> Zones { get; }
    public PowerMeter PowerMeter { get; }

    /// <summary>Імітація аварії: на лінії освітлення з'явилося стороннє навантаження.</summary>
    public bool OverloadActive { get; set; }

    public LightingZone? FindZone(string zoneId) => Zones.FirstOrDefault(z => z.Info.Id == zoneId);

    public IEnumerable<Sensor> AllSensors =>
        Zones.SelectMany(z => z.Sensors).Append(PowerMeter);

    private static OccupancyModel CreateOccupancy(ZoneInfo info, Random random)
    {
        // У коридорі люди проходять швидко, у кабінеті й переговорній — затримуються довше.
        return info.Id == "corridor"
            ? new OccupancyModel(random, presentSeconds: (8, 20), absentSeconds: (15, 40))
            : new OccupancyModel(random, presentSeconds: (30, 70), absentSeconds: (20, 50));
    }
}
