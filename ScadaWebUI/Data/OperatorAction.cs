namespace ScadaWebUI.Data;

/// <summary>
/// Запис журналу дій користувачів: команди керування, зміна уставок і меж, зміна ролей тощо.
/// </summary>
public class OperatorAction
{
    public int Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTimeOffset TimeUtc { get; set; }
}

public static class ActionCategories
{
    public const string Command = "Команда";
    public const string Setpoints = "Уставки";
    public const string Limits = "Аварійні межі";
    public const string Roles = "Ролі";
    public const string Snapshot = "Збереження";
}
