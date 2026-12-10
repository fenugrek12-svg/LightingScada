namespace LightingScada.Core;

/// <summary>
/// Єдине місце, де формуються MQTT-теми системи освітлення.
///
/// building/1/sensors/{zone}/illuminance   — освітленість у зоні, лк (симулятор → SCADA)
/// building/1/sensors/{zone}/presence      — присутність людей, 1/0 (симулятор → SCADA)
/// building/1/sensors/power/total          — споживана потужність освітлення, Вт (симулятор → SCADA)
/// building/1/actuators/{zone}/lamp/state  — стан світильника, retain (симулятор → SCADA)
/// building/1/actuators/{zone}/lamp/command — команда керування (SCADA → симулятор)
/// building/1/settings/control             — уставки автоматики, retain (SCADA → симулятор)
/// building/1/sim/clock                    — модельний час доби в симуляторі (симулятор → SCADA)
/// </summary>
public static class Topics
{
    private const string Root = "building/" + BuildingLayout.BuildingId;

    public const string SensorsFilter = Root + "/sensors/#";
    public const string ActuatorStatesFilter = Root + "/actuators/+/lamp/state";
    public const string CommandsFilter = Root + "/actuators/+/lamp/command";
    public const string ControlSettings = Root + "/settings/control";
    public const string SimClock = Root + "/sim/clock";
    public const string TotalPower = Root + "/sensors/power/total";

    public static string Illuminance(string zoneId) => $"{Root}/sensors/{zoneId}/illuminance";
    public static string Presence(string zoneId) => $"{Root}/sensors/{zoneId}/presence";
    public static string LampState(string zoneId) => $"{Root}/actuators/{zoneId}/lamp/state";
    public static string LampCommand(string zoneId) => $"{Root}/actuators/{zoneId}/lamp/command";

    /// <summary>
    /// Дістає ідентифікатор зони з теми виду building/1/actuators/{zone}/lamp/...
    /// або building/1/sensors/{zone}/... . Повертає null, якщо тема іншого формату.
    /// </summary>
    public static string? ZoneFromTopic(string topic)
    {
        string[] parts = topic.Split('/');
        if (parts.Length >= 4 && (parts[2] == "actuators" || parts[2] == "sensors"))
        {
            return parts[3];
        }
        return null;
    }
}
