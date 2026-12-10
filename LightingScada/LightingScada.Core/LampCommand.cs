namespace LightingScada.Core;

/// <summary>
/// Команда керування світильником, яку SCADA надсилає симулятору.
/// Action: "on" — увімкнути (ручний режим), "off" — вимкнути (ручний режим),
/// "auto" — повернути зону в автоматичний режим.
/// </summary>
public class LampCommand
{
    public const string On = "on";
    public const string Off = "off";
    public const string Auto = "auto";

    public static readonly IReadOnlyList<string> AllowedActions = new[] { On, Off, Auto };

    public string Action { get; set; } = string.Empty;
    public string IssuedBy { get; set; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; set; }

    public static bool IsValidAction(string? action) =>
        action != null && AllowedActions.Contains(action);

    public static string Describe(string action) => action switch
    {
        On => "Увімкнути (ручний режим)",
        Off => "Вимкнути (ручний режим)",
        Auto => "Перевести в автоматичний режим",
        _ => action
    };
}
