using System.Globalization;
using System.Text.Json;
using LightingScada.Core;
using MQTTnet;

namespace ScadaWebUI.Services;

/// <summary>
/// Фонова служба приймання даних через MQTT (як у ЛР6–ЛР13):
/// підключається до брокера, підписується на телеметрію, стани світильників і модельний час,
/// оновлює кеші та передає кожне показання на перевірку AlarmMonitor.
/// Після (пере)підключення публікує поточні уставки, щоб симулятор їх отримав.
/// </summary>
public class MqttBackgroundService : BackgroundService
{
    private readonly MqttConnection _connection;
    private readonly TelemetryCache _telemetry;
    private readonly LampStateCache _lamps;
    private readonly AlarmMonitor _alarms;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MqttBackgroundService> _logger;

    public MqttBackgroundService(
        MqttConnection connection,
        TelemetryCache telemetry,
        LampStateCache lamps,
        AlarmMonitor alarms,
        IServiceScopeFactory scopeFactory,
        ILogger<MqttBackgroundService> logger)
    {
        _connection = connection;
        _telemetry = telemetry;
        _lamps = lamps;
        _alarms = alarms;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IMqttClient client = _connection.Client;
        client.ApplicationMessageReceivedAsync += OnMessageAsync;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!client.IsConnected)
                {
                    await client.ConnectAsync(_connection.Options, stoppingToken);

                    var subscribe = _connection.Factory.CreateSubscribeOptionsBuilder()
                        .WithTopicFilter(Topics.SensorsFilter)
                        .WithTopicFilter(Topics.ActuatorStatesFilter)
                        .WithTopicFilter(Topics.SimClock)
                        .Build();
                    await client.SubscribeAsync(subscribe, stoppingToken);

                    _logger.LogInformation("Підключено до MQTT-брокера, підписка на {Sensors}, {States}",
                        Topics.SensorsFilter, Topics.ActuatorStatesFilter);

                    using IServiceScope scope = _scopeFactory.CreateScope();
                    var control = scope.ServiceProvider.GetRequiredService<ControlService>();
                    await control.PublishCurrentSettingsAsync();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Очікування MQTT-брокера: {Message}", ex.Message);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        string topic = e.ApplicationMessage.Topic;
        string payload = e.ApplicationMessage.ConvertPayloadToString();

        try
        {
            if (topic == Topics.SimClock)
            {
                SimClockMessage? clock = MqttJson.Deserialize<SimClockMessage>(payload);
                if (clock != null) _telemetry.UpdateClock(clock);
                return;
            }

            if (topic.EndsWith("/lamp/state"))
            {
                LampState? state = MqttJson.Deserialize<LampState>(payload);
                if (state != null && BuildingLayout.FindZone(state.ZoneId) != null)
                {
                    _lamps.Update(state);
                }
                return;
            }

            SensorReading? reading = ParseSensor(topic, payload);
            if (reading == null)
            {
                _logger.LogWarning("Не вдалося розібрати показання з {Topic}: {Payload}", topic, payload);
                return;
            }

            _telemetry.Update(reading);
            await _alarms.CheckAsync(topic, reading.Value);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Помилка обробки MQTT-повідомлення з {Topic}: {Message}", topic, ex.Message);
        }
    }

    /// <summary>Розбирає JSON {value, unit, measuredAtUtc}; також приймає просто число.</summary>
    private static SensorReading? ParseSensor(string topic, string payload)
    {
        if (double.TryParse(payload, NumberStyles.Float, CultureInfo.InvariantCulture, out double plain))
        {
            return new SensorReading(topic, plain, SignalCatalog.Find(topic)?.Unit ?? "", DateTimeOffset.UtcNow);
        }

        SensorMessage? msg;
        try
        {
            msg = MqttJson.Deserialize<SensorMessage>(payload);
        }
        catch (JsonException)
        {
            return null;
        }

        if (msg == null || double.IsNaN(msg.Value) || double.IsInfinity(msg.Value))
        {
            return null;
        }

        DateTimeOffset at = msg.MeasuredAtUtc == default ? DateTimeOffset.UtcNow : msg.MeasuredAtUtc;
        return new SensorReading(topic, msg.Value, msg.Unit, at);
    }
}
