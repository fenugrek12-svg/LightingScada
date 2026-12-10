using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

namespace ScadaWebUI.Controllers;

/// <summary>Керування ролями користувачів (лише адміністратор, ЛР11).</summary>
[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ControlService _control;

    public UsersController(UserManager<IdentityUser> userManager, ControlService control)
    {
        _userManager = userManager;
        _control = control;
    }

    public async Task<IActionResult> Index()
    {
        var rows = new List<UserRoleRow>();
        List<IdentityUser> users = _userManager.Users.OrderBy(u => u.Email).ToList();

        foreach (IdentityUser user in users)
        {
            IList<string> roles = await _userManager.GetRolesAsync(user);
            rows.Add(new UserRoleRow
            {
                Id = user.Id,
                Email = user.Email ?? "",
                Role = roles.Count > 0 ? roles[0] : ""
            });
        }

        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(string id, string role)
    {
        if (!AppRoles.All.Contains(role))
        {
            return BadRequest();
        }

        IdentityUser? user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User) && role != AppRoles.Admin)
        {
            TempData["Error"] = "Не можна зняти роль адміністратора із самого себе.";
            return RedirectToAction(nameof(Index));
        }

        IList<string> currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, role);
        await _userManager.UpdateSecurityStampAsync(user);

        await _control.LogAsync(User.Identity?.Name ?? "unknown", ActionCategories.Roles,
            $"{user.Email}: {string.Join(", ", currentRoles.Select(AppRoles.DisplayName))} → {AppRoles.DisplayName(role)}");

        TempData["Message"] = $"{user.Email} тепер має роль «{AppRoles.DisplayName(role)}».";
        return RedirectToAction(nameof(Index));
    }
}
