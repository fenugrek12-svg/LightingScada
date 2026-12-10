using ScadaWebUI.Data;

namespace ScadaWebUI.Models;

public class JournalViewModel
{
    public string Tab { get; set; } = "alarms";
    public bool CanSeeLogins { get; set; }
    public List<AlarmEvent> Alarms { get; set; } = new();
    public List<OperatorAction> Actions { get; set; } = new();
    public List<LoginEvent> Logins { get; set; } = new();
}
