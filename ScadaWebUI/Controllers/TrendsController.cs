using LightingScada.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

namespace ScadaWebUI.Controllers;

/// <summary>
/// Тренди: графік параметра за період із БД, разом зі станом світильника,
/// присутністю людей та періодами аварій.
/// </summary>
[Authorize(Policy = Policies.CanMonitor)]
public class TrendsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly SettingsStore _settings;

    public TrendsController(ApplicationDbContext db, SettingsStore settings)
    {
        _db = db;
        _settings = settings;
    }

    public IActionResult Index() => View();

    /// <param name="signal">Ідентифікатор зони або "power".</param>
    /// <param name="minutes">Останні N хвилин (якщо from/to не задані).</param>
    [HttpGet]
    public async Task<IActionResult> Data(string signal, int? minutes, DateTime? from, DateTime? to)
    {
        DateTimeOffset toUtc = TimeRange.ToUtc(to) ?? DateTimeOffset.UtcNow;
        DateTimeOffset fromUtc = TimeRange.ToUtc(from) ?? toUtc.AddMinutes(-Math.Clamp(minutes ?? 60, 1, 60 * 24 * 31));

        if (fromUtc >= toUtc)
        {
            return BadRequest(new { error = "Початок періоду має бути раніше за кінець." });
        }

        ZoneInfo? zone = BuildingLayout.FindZone(signal);
        string analogTopic;
        string title;
        string unit;

        if (zone != null)
        {
            analogTopic = Topics.Illuminance(zone.Id);
            title = $"Освітленість — {zone.Name}";
            unit = "лк";
        }
        else if (signal == "power")
        {
            analogTopic = Topics.TotalPower;
            title = "Споживана потужність освітлення";
            unit = "Вт";
        }
        else
        {
            return BadRequest(new { error = "Невідомий параметр." });
        }

        var analog = await LoadSeries(analogTopic, fromUtc, toUtc);
        var lamp = zone != null ? await LoadSeries(Topics.LampState(zone.Id), fromUtc, toUtc) : new List<object>();
        var presence = zone != null ? await LoadSeries(Topics.Presence(zone.Id), fromUtc, toUtc) : new List<object>();

        AlarmLimit? limit = _settings.FindLimit(analogTopic);

        // Періоди аварій: події в межах періоду + остання подія до його початку
        // (якщо аварія почалася раніше і ще тривала на початок періоду).
        List<AlarmEvent> events = await _db.AlarmEvents
            .Where(a => a.AlarmKey == analogTopic && a.TimeUtc >= fromUtc && a.TimeUtc <= toUtc)
            .OrderBy(a => a.TimeUtc)
            .AsNoTracking()
            .ToListAsync();

        AlarmEvent? before = await _db.AlarmEvents
            .Where(a => a.AlarmKey == analogTopic && a.TimeUtc < fromUtc)
            .OrderByDescending(a => a.TimeUtc)
            .AsNoTracking()
            .FirstOrDefaultAsync();

        if (before is { IsRaised: true })
        {
            events.Insert(0, before);
        }

        var alarms = BuildAlarmIntervals(events, fromUtc, toUtc);

        return Json(new
        {
            title,
            unit,
            from = fromUtc.ToUnixTimeMilliseconds(),
            to = toUtc.ToUnixTimeMilliseconds(),
            analog,
            lamp,
            presence,
            limitLow = limit?.Low,
            limitHigh = limit?.High,
            limitOnlyWhenLampOn = limit?.OnlyWhenLampOn ?? false,
            alarms
        });
    }

    private async Task<List<object>> LoadSeries(string topic, DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        var rows = await _db.SensorSamples
            .Where(s => s.Topic == topic && s.MeasuredAtUtc >= fromUtc && s.MeasuredAtUtc <= toUtc)
            .OrderBy(s => s.MeasuredAtUtc)
            .Select(s => new { s.MeasuredAtUtc, s.Value })
            .AsNoTracking()
            .ToListAsync();

        return rows
            .Select(r => (object)new { x = r.MeasuredAtUtc.ToUnixTimeMilliseconds(), y = r.Value })
            .ToList();
    }

    /// <summary>Перетворює події «аварія / норма» на інтервали [від; до] для затінення на графіку.</summary>
    private static List<object> BuildAlarmIntervals(List<AlarmEvent> events, DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        var result = new List<object>();
        DateTimeOffset? start = null;
        string title = "";

        foreach (AlarmEvent e in events)
        {
            if (e.IsRaised)
            {
                start ??= e.TimeUtc;
                title = e.Title;
            }
            else if (start.HasValue)
            {
                AddInterval(result, start.Value, e.TimeUtc, title, fromUtc, toUtc);
                start = null;
            }
        }

        if (start.HasValue)
        {
            AddInterval(result, start.Value, toUtc, title + " (триває)", fromUtc, toUtc);
        }

        return result;
    }

    private static void AddInterval(List<object> result, DateTimeOffset start, DateTimeOffset end, string title,
        DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        if (end < fromUtc) return;
        if (start < fromUtc) start = fromUtc;
        if (end > toUtc) end = toUtc;

        result.Add(new
        {
            from = start.ToUnixTimeMilliseconds(),
            to = end.ToUnixTimeMilliseconds(),
            title
        });
    }
}
