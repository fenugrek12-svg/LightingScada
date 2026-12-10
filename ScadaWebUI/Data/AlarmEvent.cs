namespace ScadaWebUI.Data;

/// <summary>
/// Запис журналу аварій: виникнення аварії (IsRaised = true) або повернення до норми (false).
/// </summary>
public class AlarmEvent
{
    public int Id { get; set; }

    /// <summary>Тема датчика, за яким спрацювала аварія.</summary>
    public string AlarmKey { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public bool IsRaised { get; set; }
    public double Value { get; set; }
    public string Unit { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset TimeUtc { get; set; }
}
