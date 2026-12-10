namespace LightingScada.Core;

/// <summary>
/// Опис однієї зони освітлення будівлі.
/// </summary>
/// <param name="Id">Ідентифікатор зони, використовується в MQTT-темах (латиниця).</param>
/// <param name="Name">Назва зони для оператора.</param>
/// <param name="LampPowerW">Номінальна потужність LED-світильника зони, Вт.</param>
/// <param name="LampLux">Освітленість, яку створює світильник у зоні, лк.</param>
/// <param name="WindowFactor">Частка зовнішнього денного світла, що потрапляє в зону через вікна (0 — вікон немає).</param>
public record ZoneInfo(string Id, string Name, double LampPowerW, double LampLux, double WindowFactor);

/// <summary>
/// Склад об'єкта керування: будівля з трьома зонами освітлення.
/// Спільний для симулятора та вебзастосунку, щоб назви й теми не розходилися.
/// </summary>
public static class BuildingLayout
{
    public const string BuildingId = "1";

    public static readonly IReadOnlyList<ZoneInfo> Zones = new List<ZoneInfo>
    {
        new("corridor", "Коридор",      LampPowerW: 40, LampLux: 250, WindowFactor: 0.05),
        new("office",   "Кабінет",      LampPowerW: 40, LampLux: 400, WindowFactor: 0.07),
        new("meeting",  "Переговорна",  LampPowerW: 40, LampLux: 400, WindowFactor: 0.06)
    };

    /// <summary>Сумарна номінальна потужність усіх світильників, Вт.</summary>
    public static double TotalLampPowerW => Zones.Sum(z => z.LampPowerW);

    public static ZoneInfo? FindZone(string zoneId) =>
        Zones.FirstOrDefault(z => z.Id == zoneId);
}
