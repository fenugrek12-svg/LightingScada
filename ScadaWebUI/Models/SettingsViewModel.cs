using LightingScada.Core;
using ScadaWebUI.Data;

namespace ScadaWebUI.Models;

public class SettingsViewModel
{
    public ControlSettings Control { get; set; } = new();
    public IReadOnlyList<AlarmLimit> Limits { get; set; } = Array.Empty<AlarmLimit>();
}
