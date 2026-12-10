namespace ScadaWebUI.Data;

/// <summary>
/// Збережене показання датчика (або стан світильника: 1 — увімкнено, 0 — вимкнено).
/// </summary>
public class SensorSample
{
    public int Id { get; set; }
    public string Topic { get; set; } = string.Empty;
    public double Value { get; set; }
    public string Unit { get; set; } = string.Empty;
    public DateTimeOffset MeasuredAtUtc { get; set; }

    /// <summary>Хто зберіг: «auto» — автоматичний запис, інакше логін оператора.</summary>
    public string SavedBy { get; set; } = string.Empty;
}
