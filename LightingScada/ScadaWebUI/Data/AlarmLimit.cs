namespace ScadaWebUI.Data;

/// <summary>
/// Допустимі межі параметра. Вихід за межі — аварія (підсвічування + Telegram).
/// Low / High можуть бути порожніми, якщо відповідна межа не контролюється.
/// </summary>
public class AlarmLimit
{
    public int Id { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public double? Low { get; set; }
    public double? High { get; set; }

    /// <summary>
    /// Перевіряти межу лише коли світильник зони увімкнений.
    /// Так виявляється ситуація «лампа має світити, але не світить».
    /// </summary>
    public bool OnlyWhenLampOn { get; set; }

    /// <summary>Пояснення для оператора, що означає ця аварія.</summary>
    public string Description { get; set; } = string.Empty;
}
