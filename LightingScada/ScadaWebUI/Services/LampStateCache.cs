using System.Collections.Concurrent;
using LightingScada.Core;

namespace ScadaWebUI.Services;

/// <summary>
/// Кеш станів світильників (як ActuatorStateCache у ЛР12): ключ — ідентифікатор зони.
/// </summary>
public class LampStateCache
{
    private readonly ConcurrentDictionary<string, LampState> _states = new();

    public void Update(LampState state) => _states[state.ZoneId] = state;

    public LampState? Get(string zoneId) => _states.TryGetValue(zoneId, out var s) ? s : null;

    public bool IsOn(string zoneId) => Get(zoneId)?.IsOn ?? false;

    public IReadOnlyList<LampState> GetAll() => _states.Values.ToList();
}
