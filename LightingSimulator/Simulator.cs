using LightingScada.Core;
using LightingSimulator.Control;
using LightingSimulator.Model;
using MQTTnet;

namespace LightingSimulator;

/// <summary>
/// Імітатор системи освітлення будівлі:
///  • кожні 2 с вимірює датчики й публікує телеметрію (JSON: value, unit, measuredAtUtc);
///  • у зонах з режимом «Авто» керує світильниками за уставками з гістерезисом;
///  • приймає команди ручного керування та нові уставки від SCADA через MQTT;
///  • публікує стан світильників тільки при зміні, з прапорцем retain.
/// </summary>
public class Simulator
{
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(2);

    private readonly Building _building;
    private readonly AutoLightingController _controller = new();
    private readonly IMqttClient _mqtt;
    private readonly MqttClientFactory _factory = new();
    private readonly MqttClientOptions _options;

    // Доступ до моделі будівлі відбувається з двох потоків: основного циклу і обробника MQTT.
    private readonly object _sync = new();
    private ControlSettings _settings = new();

    public Simulator(string brokerHost, int brokerPort)
    {
        _building = new Building(new Random());
        _mqtt = _factory.CreateMqttClient();
        _options = new MqttClientOptionsBuilder()
            .WithTcpServer(brokerHost, brokerPort)
            .WithClientId("LightingSimulator_" + Guid.NewGuid().ToString("N")[..6])
            .Build();

        _mqtt.ApplicationMessageReceivedAsync += OnMessageAsync;
    }

    public async Task RunAsync(CancellationToken token)
    {
        await ConnectAsync(token);
        await PublishAllLampStatesAsync("Запуск симулятора");

        DateTime lastTick = DateTime.UtcNow;

        while (!token.IsCancellationRequested)
        {
            HandleKeyboard();

            DateTime now = DateTime.UtcNow;
            var changed = new List<LightingZone>();

            lock (_sync)
            {
                _building.Daylight.Advance(now - lastTick);
                lastTick = now;

                foreach (LightingZone zone in _building.Zones)
                {
                    zone.Occupancy.Update(now);
                    zone.Presence.Measure();
                    zone.Illuminance.Measure();

                    if (zone.Presence.IsOccupied)
                    {
                        zone.LastPresenceUtc = now;
                    }

                    ControlDecision? decision = _controller.Decide(zone, _settings, now);
                    if (decision != null && ApplyDecision(zone, decision.TurnOn, decision.Reason))
                    {
                        zone.Illuminance.Measure(); // після перемикання світло в зоні змінилося
                        changed.Add(zone);
                    }
                }

                _building.PowerMeter.Measure();
            }

            try
            {
                await EnsureConnectedAsync(token);
                foreach (LightingZone zone in changed)
                {
                    await PublishLampStateAsync(zone);
                }
                await PublishTelemetryAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.WriteLine($"[MQTT] Помилка публікації: {ex.Message}");
            }

            try
            {
                await Task.Delay(Period, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        if (_mqtt.IsConnected)
        {
            await _mqtt.DisconnectAsync();
        }
    }

    // ───────────────────────────── MQTT: підключення ─────────────────────────────

    private async Task ConnectAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                Console.WriteLine("Підключення до MQTT-брокера...");
                await _mqtt.ConnectAsync(_options, token);

                var subscribe = _factory.CreateSubscribeOptionsBuilder()
                    .WithTopicFilter(Topics.CommandsFilter)
                    .WithTopicFilter(Topics.ControlSettings)
                    .Build();
                await _mqtt.SubscribeAsync(subscribe, token);

                Console.WriteLine($"Підключено. Підписка: {Topics.CommandsFilter}, {Topics.ControlSettings}\n");
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.WriteLine($"Брокер недоступний ({ex.Message}). Повтор через 5 с. Чи запущено Mosquitto?");
                await Task.Delay(TimeSpan.FromSeconds(5), token);
            }
        }
    }

    private async Task EnsureConnectedAsync(CancellationToken token)
    {
        if (!_mqtt.IsConnected)
        {
            await ConnectAsync(token);
            await PublishAllLampStatesAsync("Відновлення зв'язку з брокером");
        }
    }

    // ───────────────────────────── MQTT: приймання ─────────────────────────────

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        string topic = e.ApplicationMessage.Topic;
        string payload = e.ApplicationMessage.ConvertPayloadToString();

        try
        {
            if (topic == Topics.ControlSettings)
            {
                HandleSettings(payload);
            }
            else if (topic.EndsWith("/lamp/command"))
            {
                LightingZone? zone = HandleCommand(topic, payload);
                if (zone != null)
                {
                    await PublishLampStateAsync(zone);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[MQTT RX] Некоректне повідомлення в {topic}: {ex.Message}");
        }
    }

    private void HandleSettings(string payload)
    {
        ControlSettings? incoming = MqttJson.Deserialize<ControlSettings>(payload);
        if (incoming == null)
        {
            Console.WriteLine("[УСТАВКИ] Порожнє повідомлення — ігнорується.");
            return;
        }

        List<string> errors = incoming.Validate();
        if (errors.Count > 0)
        {
            Console.WriteLine("[УСТАВКИ] Відхилено: " + string.Join(" ", errors));
            return;
        }

        lock (_sync)
        {
            _settings = incoming;
        }

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"[УСТАВКИ] Нові: увімкнення < {incoming.LuxOnBelow} лк, " +
                          $"вимкнення > {incoming.LuxOffAbove} лк, затримка {incoming.OffDelaySeconds} с");
        Console.ResetColor();
    }

    /// <summary>Виконує команду; повертає зону, якщо її стан змінився і його треба опублікувати.</summary>
    private LightingZone? HandleCommand(string topic, string payload)
    {
        string? zoneId = Topics.ZoneFromTopic(topic);
        LampCommand? command = MqttJson.Deserialize<LampCommand>(payload);

        if (zoneId == null || command == null || !LampCommand.IsValidAction(command.Action))
        {
            Console.WriteLine($"[КОМАНДА] Відхилено некоректну команду: {payload}");
            return null;
        }

        lock (_sync)
        {
            LightingZone? zone = _building.FindZone(zoneId);
            if (zone == null)
            {
                Console.WriteLine($"[КОМАНДА] Невідома зона «{zoneId}»");
                return null;
            }

            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine($"[КОМАНДА] {zone.Info.Name}: {LampCommand.Describe(command.Action)} (від {command.IssuedBy})");
            Console.ResetColor();

            switch (command.Action)
            {
                case LampCommand.On:
                    zone.Mode = LampMode.Manual;
                    ApplyDecision(zone, true, $"Ручна команда: {command.IssuedBy}", force: true);
                    break;
                case LampCommand.Off:
                    zone.Mode = LampMode.Manual;
                    ApplyDecision(zone, false, $"Ручна команда: {command.IssuedBy}", force: true);
                    break;
                case LampCommand.Auto:
                    zone.Mode = LampMode.Auto;
                    zone.LastReason = $"Автоматичний режим (увімкнув {command.IssuedBy})";
                    zone.LastChangedAtUtc = DateTimeOffset.UtcNow;
                    break;
            }

            zone.Illuminance.Measure();
            _building.PowerMeter.Measure();
            return zone;
        }
    }

    /// <summary>Перемикає світильник. Повертає true, якщо стан реально змінився (або force).</summary>
    private static bool ApplyDecision(LightingZone zone, bool turnOn, string reason, bool force = false)
    {
        if (zone.Lamp.IsOn == turnOn && !force)
        {
            return false;
        }

        if (turnOn) zone.Lamp.TurnOn(); else zone.Lamp.TurnOff();

        zone.LastReason = reason;
        zone.LastChangedAtUtc = DateTimeOffset.UtcNow;
        Console.WriteLine($"             причина: {reason}");
        return true;
    }

    // ───────────────────────────── MQTT: публікація ─────────────────────────────

    private async Task PublishTelemetryAsync()
    {
        List<(string Topic, string Payload)> messages;
        string clockPayload;

        lock (_sync)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            messages = _building.AllSensors
                .Select(s => (s.Topic, MqttJson.Serialize(new SensorMessage
                {
                    Value = Math.Round(s.Value, 1),
                    Unit = s.Unit,
                    MeasuredAtUtc = now
                })))
                .ToList();

            clockPayload = MqttJson.Serialize(new SimClockMessage
            {
                Time = _building.Daylight.TimeText,
                OutdoorLux = Math.Round(_building.Daylight.OutdoorLux)
            });

            PrintStatusLine();
        }

        foreach (var (topic, payload) in messages)
        {
            await PublishAsync(topic, payload, retain: false);
        }
        await PublishAsync(Topics.SimClock, clockPayload, retain: true);
    }

    private async Task PublishLampStateAsync(LightingZone zone)
    {
        string payload;
        lock (_sync)
        {
            payload = MqttJson.Serialize(new LampState
            {
                ZoneId = zone.Info.Id,
                IsOn = zone.Lamp.IsOn,
                Mode = zone.Mode,
                Reason = zone.LastReason,
                ChangedAtUtc = zone.LastChangedAtUtc
            });
        }

        // retain: вебзастосунок одразу отримає актуальний стан після підключення / F5
        await PublishAsync(Topics.LampState(zone.Info.Id), payload, retain: true);
        Console.WriteLine($"[MQTT TX] {Topics.LampState(zone.Info.Id)} : {payload}");
    }

    private async Task PublishAllLampStatesAsync(string reason)
    {
        foreach (LightingZone zone in _building.Zones)
        {
            lock (_sync)
            {
                zone.LastReason = reason;
                zone.LastChangedAtUtc = DateTimeOffset.UtcNow;
            }
            await PublishLampStateAsync(zone);
        }
    }

    private async Task PublishAsync(string topic, string payload, bool retain)
    {
        if (!_mqtt.IsConnected) return;

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithRetainFlag(retain)
            .Build();

        await _mqtt.PublishAsync(message);
    }

    // ───────────────────────────── Консоль ─────────────────────────────

    private void PrintStatusLine()
    {
        var parts = _building.Zones.Select(z =>
            $"{z.Info.Name}: {z.Illuminance.Value,4:F0} лк " +
            $"{(z.Presence.IsOccupied ? "[люди]" : "[    ]")} " +
            $"{(z.Lamp.IsOn ? "ON " : "off")}/{(z.Mode == LampMode.Manual ? "Р" : "А")}" +
            $"{(z.Lamp.IsFaulty ? " НЕСПРАВНА" : "")}");

        Console.WriteLine($"[{_building.Daylight.TimeText}] надворі {_building.Daylight.OutdoorLux,5:F0} лк | " +
                          string.Join(" | ", parts) +
                          $" | P = {_building.PowerMeter.Value:F0} Вт{(_building.OverloadActive ? " ПЕРЕВАНТАЖЕННЯ" : "")}");
    }

    public static void PrintHelp()
    {
        Console.WriteLine("Клавіші керування симулятором (імітація нормальних і аварійних режимів):");
        Console.WriteLine("  1 / 2 / 3  — перегоріла / відремонтована лампа: Коридор / Кабінет / Переговорна");
        Console.WriteLine("  Q / W / E  — зафіксувати / відпустити присутність людей у зоні 1 / 2 / 3");
        Console.WriteLine("  P          — перевантаження лінії освітлення (стороннє навантаження) вкл/викл");
        Console.WriteLine("  D / N      — перейти до 12:00 (день) / 21:00 (ніч)");
        Console.WriteLine("  + / -      — прискорити / сповільнити модельний час");
        Console.WriteLine("  H          — показати цю довідку");
        Console.WriteLine("  Ctrl+C     — вихід\n");
    }

    private void HandleKeyboard()
    {
        try
        {
            while (Console.KeyAvailable)
            {
                ConsoleKey key = Console.ReadKey(intercept: true).Key;
                lock (_sync)
                {
                    HandleKey(key);
                }
            }
        }
        catch (InvalidOperationException)
        {
            // Консоль без клавіатури (вивід перенаправлено) — клавіші недоступні.
        }
    }

    private void HandleKey(ConsoleKey key)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        switch (key)
        {
            case ConsoleKey.D1: ToggleFault(0); break;
            case ConsoleKey.D2: ToggleFault(1); break;
            case ConsoleKey.D3: ToggleFault(2); break;
            case ConsoleKey.Q: TogglePresence(0); break;
            case ConsoleKey.W: TogglePresence(1); break;
            case ConsoleKey.E: TogglePresence(2); break;
            case ConsoleKey.P:
                _building.OverloadActive = !_building.OverloadActive;
                Console.WriteLine($"[ІМІТАЦІЯ] Перевантаження лінії: {(_building.OverloadActive ? $"УВІМК (+{Building.OverloadPowerW} Вт)" : "ВИМК")}");
                break;
            case ConsoleKey.D:
                _building.Daylight.JumpTo(12);
                Console.WriteLine("[ІМІТАЦІЯ] Модельний час: 12:00 (день)");
                break;
            case ConsoleKey.N:
                _building.Daylight.JumpTo(21);
                Console.WriteLine("[ІМІТАЦІЯ] Модельний час: 21:00 (ніч)");
                break;
            case ConsoleKey.OemPlus:
            case ConsoleKey.Add:
                _building.Daylight.SimMinutesPerSecond = Math.Min(60, _building.Daylight.SimMinutesPerSecond * 2);
                Console.WriteLine($"[ІМІТАЦІЯ] Швидкість: {_building.Daylight.SimMinutesPerSecond} мод. хв/с");
                break;
            case ConsoleKey.OemMinus:
            case ConsoleKey.Subtract:
                _building.Daylight.SimMinutesPerSecond = Math.Max(0.5, _building.Daylight.SimMinutesPerSecond / 2);
                Console.WriteLine($"[ІМІТАЦІЯ] Швидкість: {_building.Daylight.SimMinutesPerSecond} мод. хв/с");
                break;
            case ConsoleKey.H:
                Console.ResetColor();
                PrintHelp();
                break;
        }
        Console.ResetColor();
    }

    private void ToggleFault(int index)
    {
        LightingZone zone = _building.Zones[index];
        zone.Lamp.IsFaulty = !zone.Lamp.IsFaulty;
        Console.WriteLine($"[ІМІТАЦІЯ] {zone.Lamp.Name}: {(zone.Lamp.IsFaulty ? "ПЕРЕГОРІЛА" : "справна")}");
    }

    private void TogglePresence(int index)
    {
        LightingZone zone = _building.Zones[index];
        zone.Occupancy.ForcedPresent = !zone.Occupancy.ForcedPresent;
        Console.WriteLine($"[ІМІТАЦІЯ] {zone.Info.Name}: присутність {(zone.Occupancy.ForcedPresent ? "зафіксовано" : "відпущено (випадкова)")}");
    }
}
