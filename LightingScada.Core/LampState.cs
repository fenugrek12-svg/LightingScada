namespace LightingScada.Core;

/// <summary>Режим керування світильником.</summary>
public enum LampMode
{
    /// <summary>Автоматика за освітленістю та присутністю.</summary>
    Auto,
    /// <summary>Ручне керування оператором з вебінтерфейсу.</summary>
    Manual
}

/// <summary>
/// Стан світильника зони, який публікує симулятор (з прапорцем retain).
/// </summary>
public class LampState
{
    public string ZoneId { get; set; } = string.Empty;
    public bool IsOn { get; set; }
    public LampMode Mode { get; set; } = LampMode.Auto;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ChangedAtUtc { get; set; }
}
