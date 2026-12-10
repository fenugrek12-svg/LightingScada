using System.Text.Json;
using System.Text.Json.Serialization;

namespace LightingScada.Core;

/// <summary>
/// Спільні налаштування JSON для всіх MQTT-повідомлень (camelCase, enum як рядок),
/// щоб симулятор і вебзастосунок однаково серіалізували та розбирали дані.
/// </summary>
public static class MqttJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}
