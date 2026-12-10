using LightingScada.Core;
using LightingSimulator.Model;

namespace LightingSimulator.Sensors;

/// <summary>
/// Лічильник споживаної потужності лінії освітлення, Вт.
/// Сума потужностей увімкнених справних світильників + можливе стороннє навантаження (імітація аварії).
/// </summary>
public class PowerMeter : Sensor
{
    private readonly Building _building;
    private readonly Random _random;

    public PowerMeter(Building building, Random random)
        : base("Споживана потужність освітлення", Topics.TotalPower, "W")
    {
        _building = building;
        _random = random;
    }

    public override void Measure()
    {
        double lamps = _building.Zones.Sum(z => z.Lamp.PowerDrawW);
        double extra = _building.OverloadActive ? Building.OverloadPowerW : 0;
        double noise = lamps + extra > 0 ? (_random.NextDouble() - 0.5) * 1.0 : 0;

        Value = Math.Max(0, lamps + extra + noise);
    }
}
