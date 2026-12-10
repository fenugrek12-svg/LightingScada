namespace LightingScada.Core;

/// <summary>
/// Повідомлення з показанням датчика: значення, одиниця вимірювання та час вимірювання.
/// Для дискретного датчика присутності Value = 1 (є люди) або 0 (немає).
/// </summary>
public class SensorMessage
{
    public double Value { get; set; }
    public string Unit { get; set; } = string.Empty;
    public DateTimeOffset MeasuredAtUtc { get; set; }
}
