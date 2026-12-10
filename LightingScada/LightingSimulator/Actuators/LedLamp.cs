using LightingScada.Core;

namespace LightingSimulator.Actuators;

/// <summary>
/// Світлодіодний світильник зони з релейним керуванням (увімк/вимк).
/// Може «перегоріти» (IsFaulty): реле замкнене, але світла і споживання немає —
/// саме таку ситуацію SCADA має виявити як аварію.
/// </summary>
public class LedLamp : IActuator
{
    private readonly ZoneInfo _zone;

    public LedLamp(ZoneInfo zone)
    {
        _zone = zone;
    }

    public string Name => $"Світильник ({_zone.Name})";

    /// <summary>Стан реле: true — на світильник подано живлення.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Несправність світильника (імітація перегорання).</summary>
    public bool IsFaulty { get; set; }

    /// <summary>Світло, яке світильник реально дає в зону, лк.</summary>
    public double LightOutputLux => IsOn && !IsFaulty ? _zone.LampLux : 0;

    /// <summary>Потужність, яку світильник реально споживає, Вт.</summary>
    public double PowerDrawW => IsOn && !IsFaulty ? _zone.LampPowerW : 0;

    public void TurnOn()
    {
        if (IsOn) return;
        IsOn = true;
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  [МЕХАНІЗМ] {Name}: УВІМКНЕНО");
        Console.ResetColor();
    }

    public void TurnOff()
    {
        if (!IsOn) return;
        IsOn = false;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"  [МЕХАНІЗМ] {Name}: ВИМКНЕНО");
        Console.ResetColor();
    }
}
