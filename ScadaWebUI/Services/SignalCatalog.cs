using LightingScada.Core;

namespace ScadaWebUI.Services;

public enum SignalKind
{
    /// <summary>Аналоговий параметр (число з одиницею).</summary>
    Analog,
    /// <summary>Дискретний сигнал (так/ні).</summary>
    Discrete
}

/// <summary>Опис сигналу для інтерфейсу: назва, одиниця, зона, тип.</summary>
public record SignalInfo(string Topic, string Name, string Unit, string? ZoneId, SignalKind Kind, string OnText = "", string OffText = "")
{
    public string FormatValue(double value) => Kind == SignalKind.Discrete
        ? (value >= 0.5 ? OnText : OffText)
        : $"{value:F0} {UnitText}";

    /// <summary>Одиниця українською для відображення.</summary>
    public string UnitText => Unit switch
    {
        "lx" => "лк",
        "W" => "Вт",
        _ => Unit
    };
}

/// <summary>
/// Перелік усіх сигналів системи освітлення (будується з BuildingLayout, спільного з симулятором).
/// Використовується в історії, трендах, експорті CSV та налаштуваннях.
/// </summary>
public static class SignalCatalog
{
    public static readonly IReadOnlyList<SignalInfo> All = Build();

    public static SignalInfo? Find(string topic) => All.FirstOrDefault(s => s.Topic == topic);

    public static string NameOf(string topic) => Find(topic)?.Name ?? topic;

    private static List<SignalInfo> Build()
    {
        var list = new List<SignalInfo>();

        foreach (ZoneInfo zone in BuildingLayout.Zones)
        {
            list.Add(new SignalInfo(Topics.Illuminance(zone.Id), $"Освітленість — {zone.Name}", "lx", zone.Id, SignalKind.Analog));
            list.Add(new SignalInfo(Topics.Presence(zone.Id), $"Присутність — {zone.Name}", "", zone.Id, SignalKind.Discrete, "є люди", "немає"));
            list.Add(new SignalInfo(Topics.LampState(zone.Id), $"Світильник — {zone.Name}", "", zone.Id, SignalKind.Discrete, "УВІМК", "ВИМК"));
        }

        list.Add(new SignalInfo(Topics.TotalPower, "Споживана потужність освітлення", "W", null, SignalKind.Analog));
        return list;
    }
}
