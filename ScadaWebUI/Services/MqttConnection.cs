using MQTTnet;

namespace ScadaWebUI.Services;

/// <summary>
/// Єдине MQTT-з'єднання вебзастосунку. Фонова служба відповідає за підключення та підписку,
/// а контролери через PublishAsync надсилають команди й уставки симулятору.
/// </summary>
public class MqttConnection : IDisposable
{
    public MqttConnection(IConfiguration config)
    {
        Factory = new MqttClientFactory();
        Client = Factory.CreateMqttClient();

        string host = config["Mqtt:Host"] ?? "127.0.0.1";
        int port = int.TryParse(config["Mqtt:Port"], out int p) ? p : 1883;

        Options = new MqttClientOptionsBuilder()
            .WithTcpServer(host, port)
            .WithClientId("ScadaWebUI_" + Guid.NewGuid().ToString("N")[..6])
            .Build();
    }

    public MqttClientFactory Factory { get; }
    public IMqttClient Client { get; }
    public MqttClientOptions Options { get; }

    public bool IsConnected => Client.IsConnected;

    /// <summary>
    /// Публікує повідомлення. Повертає false, якщо брокер недоступний або сталася помилка.
    /// </summary>
    public async Task<bool> PublishAsync(string topic, string payload, bool retain = false)
    {
        if (!Client.IsConnected)
        {
            return false;
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithRetainFlag(retain)
            .Build();

        try
        {
            await Client.PublishAsync(message);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Dispose() => Client.Dispose();
}
