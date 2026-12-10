namespace LightingScada.Core;

/// <summary>Модельний час доби в симуляторі (щоб показати на мнемосхемі, день зараз чи ніч).</summary>
public class SimClockMessage
{
    /// <summary>Модельний час у форматі HH:mm.</summary>
    public string Time { get; set; } = "00:00";

    /// <summary>Зовнішня освітленість (денне світло), лк — довідково.</summary>
    public double OutdoorLux { get; set; }
}
