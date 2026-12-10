using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScadaWebUI.Data;
using ScadaWebUI.Models;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

namespace ScadaWebUI.Controllers;

/// <summary>
/// Історія показань з БД: фільтр за параметром і періодом, посторінковий перегляд, експорт у CSV.
/// </summary>
[Authorize(Policy = Policies.CanMonitor)]
public class HistoryController : Controller
{
    private const int PageSize = 50;
    private const int MaxExportRows = 100_000;

    private readonly ApplicationDbContext _db;

    public HistoryController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? topic, DateTime? from, DateTime? to, int page = 1)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            TempData["Message"] = "Початок періоду не може бути пізніше за кінець.";
            (from, to) = (to, from);
        }

        IQueryable<SensorSample> query = Filter(topic, from, to);

        int total = await query.CountAsync();
        int pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pages);

        List<SensorSample> samples = await query
            .OrderByDescending(s => s.MeasuredAtUtc)
            .ThenByDescending(s => s.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new HistoryViewModel
        {
            Topic = topic,
            From = from,
            To = to,
            Page = page,
            TotalPages = pages,
            TotalCount = total,
            Samples = samples
        });
    }

    /// <summary>
    /// Експорт відфільтрованої історії у CSV (роздільник «;» і UTF-8 з BOM — коректно відкривається в Excel).
    /// </summary>
    public async Task<IActionResult> ExportCsv(string? topic, DateTime? from, DateTime? to)
    {
        List<SensorSample> samples = await Filter(topic, from, to)
            .OrderBy(s => s.MeasuredAtUtc)
            .ThenBy(s => s.Id)
            .Take(MaxExportRows)
            .AsNoTracking()
            .ToListAsync();

        var csv = new StringBuilder();
        csv.AppendLine("Дата і час;Параметр;Тема MQTT;Значення;Одиниця;Стан;Хто зберіг");

        foreach (SensorSample s in samples)
        {
            SignalInfo? info = SignalCatalog.Find(s.Topic);
            string state = info?.Kind == SignalKind.Discrete ? info.FormatValue(s.Value) : "";

            csv.Append(s.MeasuredAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")).Append(';')
               .Append(Escape(info?.Name ?? s.Topic)).Append(';')
               .Append(s.Topic).Append(';')
               .Append(s.Value.ToString("0.##", CultureInfo.GetCultureInfo("uk-UA"))).Append(';')
               .Append(info?.UnitText ?? s.Unit).Append(';')
               .Append(state).Append(';')
               .Append(Escape(s.SavedBy))
               .AppendLine();
        }

        byte[] body = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        string fileName = $"lighting-history-{DateTime.Now:yyyyMMdd-HHmm}.csv";
        return File(body, "text/csv; charset=utf-8", fileName);
    }

    private IQueryable<SensorSample> Filter(string? topic, DateTime? from, DateTime? to)
    {
        IQueryable<SensorSample> query = _db.SensorSamples.AsQueryable();

        if (!string.IsNullOrEmpty(topic))
        {
            query = query.Where(s => s.Topic == topic);
        }

        DateTimeOffset? fromUtc = TimeRange.ToUtc(from);
        DateTimeOffset? toUtc = TimeRange.ToUtc(to);

        if (fromUtc.HasValue) query = query.Where(s => s.MeasuredAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(s => s.MeasuredAtUtc <= toUtc.Value);

        return query;
    }

    private static string Escape(string value) =>
        value.Contains(';') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
}
