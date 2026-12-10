using System.Globalization;
using LightingScada.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

namespace ScadaWebUI.Controllers;

/// <summary>
/// Налаштування (технічний спеціаліст, адміністратор):
///  • уставки автоматики — керують світильниками, передаються симулятору через MQTT;
///  • аварійні межі — лише сигналізують (підсвічування, журнал, Telegram).
/// </summary>
[Authorize(Policy = Policies.CanConfigure)]
public class SettingsController : Controller
{
    private const double MinLimit = 0;
    private const double MaxLimit = 100_000;

    private readonly SettingsStore _settings;
    private readonly ControlService _control;

    public SettingsController(SettingsStore settings, ControlService control)
    {
        _settings = settings;
        _control = control;
    }

    public IActionResult Index()
    {
        return View(new SettingsViewModel
        {
            Control = _settings.Control,
            Limits = _settings.Limits
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateControl(double luxOnBelow, double luxOffAbove, int offDelaySeconds)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Некоректні значення уставок.";
            return RedirectToAction(nameof(Index));
        }

        var settings = new ControlSettings
        {
            LuxOnBelow = luxOnBelow,
            LuxOffAbove = luxOffAbove,
            OffDelaySeconds = offDelaySeconds
        };

        ControlResult result = await _control.ApplySettingsAsync(settings, User.Identity?.Name ?? "unknown");
        TempData[result.Success ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateLimit(int id, string? low, string? high)
    {
        if (!TryParseOptional(low, out double? lowValue) || !TryParseOptional(high, out double? highValue))
        {
            TempData["Error"] = "Межа має бути числом (або порожньою, якщо не контролюється).";
            return RedirectToAction(nameof(Index));
        }

        if ((lowValue is < MinLimit or > MaxLimit) || (highValue is < MinLimit or > MaxLimit))
        {
            TempData["Error"] = $"Межі мають бути в діапазоні {MinLimit}–{MaxLimit}.";
            return RedirectToAction(nameof(Index));
        }

        if (lowValue.HasValue && highValue.HasValue && lowValue >= highValue)
        {
            TempData["Error"] = "Нижня межа має бути меншою за верхню.";
            return RedirectToAction(nameof(Index));
        }

        AlarmLimit? old = _settings.Limits.FirstOrDefault(l => l.Id == id);
        AlarmLimit? saved = await _settings.SaveLimitAsync(id, lowValue, highValue);
        if (saved == null || old == null)
        {
            return NotFound();
        }

        await _control.LogAsync(User.Identity?.Name ?? "unknown", ActionCategories.Limits,
            $"{saved.Name}: мін {Show(old.Low)}→{Show(lowValue)}, макс {Show(old.High)}→{Show(highValue)}");

        TempData["Message"] = $"Межі «{saved.Name}» збережено.";
        return RedirectToAction(nameof(Index));
    }

    private static bool TryParseOptional(string? text, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        text = text.Trim().Replace(',', '.');
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            && !double.IsNaN(v) && !double.IsInfinity(v))
        {
            value = v;
            return true;
        }
        return false;
    }

    private static string Show(double? v) => v.HasValue ? v.Value.ToString("0.##") : "—";
}
