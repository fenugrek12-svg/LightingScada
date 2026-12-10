namespace ScadaWebUI.Models;

/// <summary>Стан однієї зони для мнемосхеми (JSON).</summary>
public class ZoneStateDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double? Lux { get; set; }
    public bool LuxAlarm { get; set; }
    public bool? Presence { get; set; }
    public bool? LampOn { get; set; }
    public string? Mode { get; set; }
    public string? Reason { get; set; }
    public string? ChangedAt { get; set; }
}
