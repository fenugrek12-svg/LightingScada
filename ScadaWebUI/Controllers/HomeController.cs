using System.Diagnostics;
using LightingScada.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

namespace ScadaWebUI.Controllers;

/// <summary>
/// Мнемосхема: поточний стан будівлі, ручне керування світильниками, збереження зрізу.
/// </summary>
[Authorize(Policy = Policies.CanMonitor)]
public class HomeController : Controller
{
    private readonly TelemetryCache _telemetry;
    private readonly LampStateCache _lamps;
    private readonly AlarmMonitor _alarms;
    private readonly SettingsStore _settings;
    private readonly MqttConnection _mqtt;
    private readonly SnapshotBuilder _snapshots;
    private readonly ControlService _control;
    private readonly ApplicationDbContext _db;

    public HomeController(
        TelemetryCache telemetry,
        LampStateCache lamps,
        AlarmMonitor alarms,
        SettingsStore settings,
        MqttConnection mqtt,
        SnapshotBuilder snapshots,
        ControlService control,
        ApplicationDbContext db)
    {
        _telemetry = telemetry;
        _lamps = lamps;
        _alarms = alarms;
        _settings = settings;
        _mqtt = mqtt;
        _snapshots = snapshots;
        _control = control;
        _db = db;
    }

    public IActionResult Index() => View();

    /// <summary>
    /// Поточний стан для мнемосхеми (JS опитує цю дію кожні 2 с, сторінка не перезавантажується).
    /// </summary>
    [HttpGet]
    public IActionResult State()
    {
        var zones = BuildingLayout.Zones.Select(z =>
        {
            SensorReading? lux = _telemetry.Get(Topics.Illuminance(z.Id));
            SensorReading? presence = _telemetry.Get(Topics.Presence(z.Id));
            LampState? lamp = _lamps.Get(z.Id);

            return new ZoneStateDto
            {
                Id = z.Id,
                Name = z.Name,
                Lux = lux?.Value,
                LuxAlarm = _alarms.IsActive(Topics.Illuminance(z.Id)),
                Presence = presence == null ? null : presence.Value >= 0.5,
                LampOn = lamp?.IsOn,
                Mode = lamp?.Mode.ToString(),
                Reason = lamp?.Reason,
                ChangedAt = lamp?.ChangedAtUtc.ToLocalTime().ToString("HH:mm:ss")
            };
        }).ToList();

        SensorReading? power = _telemetry.Get(Topics.TotalPower);
        ControlSettings s = _settings.Control;

        return Json(new
        {
            mqttConnected = _mqtt.IsConnected,
            simulatorOnline = _telemetry.IsSimulatorOnline,
            simTime = _telemetry.SimClock?.Time,
            outdoorLux = _telemetry.SimClock?.OutdoorLux,
            zones,
            power = power?.Value,
            powerAlarm = _alarms.IsActive(Topics.TotalPower),
            powerLimit = _settings.FindLimit(Topics.TotalPower)?.High,
            settings = new { s.LuxOnBelow, s.LuxOffAbove, s.OffDelaySeconds },
            alarms = _alarms.GetActive().Select(a => new
            {
                a.Title,
                a.Text,
                since = a.SinceUtc.ToLocalTime().ToString("HH:mm:ss")
            })
        });
    }

    /// <summary>Ручна команда світильнику зони: on / off / auto.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Policies.CanControl)]
    public async Task<IActionResult> Command(string zoneId, string action)
    {
        string user = User.Identity?.Name ?? "unknown";
        ControlResult result = await _control.SendLampCommandAsync(zoneId, action, user);
        return Json(new { success = result.Success, message = result.Message });
    }

    /// <summary>Ручне збереження зрізу поточних показань з підписом оператора.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Policies.CanControl)]
    public async Task<IActionResult> Save()
    {
        string user = User.Identity?.Name ?? "unknown";
        List<SensorSample> samples = _snapshots.Build(user);

        if (samples.Count == 0)
        {
            TempData["Message"] = "Немає актуальних даних від симулятора — нічого не збережено.";
            return RedirectToAction(nameof(Index));
        }

        _db.SensorSamples.AddRange(samples);
        await _db.SaveChangesAsync();
        await _control.LogAsync(user, ActionCategories.Snapshot, $"Збережено зріз: {samples.Count} значень");

        TempData["Message"] = $"Збережено {samples.Count} значень.";
        return RedirectToAction("Index", "History");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
