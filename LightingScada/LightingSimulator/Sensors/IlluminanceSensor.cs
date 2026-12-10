using LightingScada.Core;
using LightingSimulator.Model;

namespace LightingSimulator.Sensors;

/// <summary>
/// Датчик освітленості в зоні, лк.
/// Бачить суму денного світла з вікон і світла від світильника, плюс невеликий шум вимірювання.
/// </summary>
public class IlluminanceSensor : Sensor
{
    private readonly LightingZone _zone;
    private readonly DaylightModel _daylight;
    private readonly Random _random;

    public IlluminanceSensor(LightingZone zone, DaylightModel daylight, Random random)
        : base($"Освітленість ({zone.Info.Name})", Topics.Illuminance(zone.Info.Id), "lx")
    {
        _zone = zone;
        _daylight = daylight;
        _random = random;
    }

    public override void Measure()
    {
        double fromWindows = _daylight.OutdoorLux * _zone.Info.WindowFactor;
        double fromLamp = _zone.Lamp.LightOutputLux;
        double noise = 1 + (_random.NextDouble() - 0.5) * 0.04; // ±2 %

        Value = Math.Max(0, (fromWindows + fromLamp) * noise + _random.NextDouble() * 3);
    }
}
