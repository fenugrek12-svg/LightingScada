using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScadaWebUI.Notifications;
using ScadaWebUI.Security;

namespace ScadaWebUI.Controllers;

/// <summary>Стан каналів сповіщень і надсилання тестового повідомлення (ЛР13).</summary>
[Authorize(Policy = Policies.CanConfigure)]
public class NotificationsController : Controller
{
    private readonly NotificationService _notifications;

    public NotificationsController(NotificationService notifications)
    {
        _notifications = notifications;
    }

    public IActionResult Index() => View(_notifications.Channels);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Test()
    {
        string text = "Тестове повідомлення SCADA системи освітлення будівлі. Надіслав: " + User.Identity?.Name;

        int configured = _notifications.Channels.Count(c => c.IsConfigured);
        int delivered = await _notifications.SendAsync(text);

        TempData["Message"] = $"Доставлено через {delivered} з {configured} налаштованих каналів.";
        return RedirectToAction(nameof(Index));
    }
}
