namespace ScadaWebUI.Security;

/// <summary>
/// Ролі користувачів SCADA:
///  • Operator   — моніторинг, ручне керування світильниками, історія, тренди, журнал;
///  • Technician — усе, що оператор, + уставки автоматики, аварійні межі, перевірка сповіщень;
///  • Admin      — усе + керування ролями користувачів та журнал входів.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Operator = "Operator";
    public const string Technician = "Technician";

    public static readonly string[] All = { Operator, Technician, Admin };

    public static string DisplayName(string role) => role switch
    {
        Admin => "Адміністратор",
        Technician => "Технічний спеціаліст",
        Operator => "Оператор",
        _ => role
    };
}

/// <summary>Назви політик авторизації.</summary>
public static class Policies
{
    /// <summary>Перегляд мнемосхеми, історії, трендів, журналу аварій і команд.</summary>
    public const string CanMonitor = "CanMonitor";

    /// <summary>Ручне керування світильниками та збереження зрізу показань.</summary>
    public const string CanControl = "CanControl";

    /// <summary>Зміна уставок і аварійних меж, перевірка сповіщень.</summary>
    public const string CanConfigure = "CanConfigure";
}
