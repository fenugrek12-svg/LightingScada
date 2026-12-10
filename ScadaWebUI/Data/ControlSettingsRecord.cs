using LightingScada.Core;

namespace ScadaWebUI.Data;

/// <summary>
/// Уставки автоматики, збережені в БД (один рядок), щоб не губилися після перезапуску.
/// </summary>
public class ControlSettingsRecord
{
    public int Id { get; set; }
    public double LuxOnBelow { get; set; }
    public double LuxOffAbove { get; set; }
    public int OffDelaySeconds { get; set; }
    public string UpdatedBy { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ControlSettings ToSettings() => new()
    {
        LuxOnBelow = LuxOnBelow,
        LuxOffAbove = LuxOffAbove,
        OffDelaySeconds = OffDelaySeconds
    };
}
