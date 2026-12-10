using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;

namespace ScadaWebUI.Controllers;

/// <summary>
/// Журнали: аварії, дії користувачів (команди, уставки, ролі), входи в систему (лише адміністратор).
/// </summary>
[Authorize(Policy = Policies.CanMonitor)]
public class JournalController : Controller
{
    private const int Limit = 200;
    private readonly ApplicationDbContext _db;

    public JournalController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string tab = "alarms")
    {
        bool isAdmin = User.IsInRole(AppRoles.Admin);
        if (tab == "logins" && !isAdmin)
        {
            return Forbid();
        }

        var model = new JournalViewModel { Tab = tab, CanSeeLogins = isAdmin };

        switch (tab)
        {
            case "actions":
                model.Actions = await _db.OperatorActions.OrderByDescending(a => a.Id).Take(Limit).ToListAsync();
                break;
            case "logins":
                model.Logins = await _db.LoginEvents.OrderByDescending(e => e.Id).Take(Limit).ToListAsync();
                break;
            default:
                model.Tab = "alarms";
                model.Alarms = await _db.AlarmEvents.OrderByDescending(a => a.Id).Take(Limit).ToListAsync();
                break;
        }

        return View(model);
    }
}
