using LightingScada.Core;
using ScadaWebUI.Data;

namespace ScadaWebUI.Services;

public record ControlResult(bool Success, string Message);

/// <summary>
/// Керування з вебінтерфейсу: команди світильникам і уставки автоматики.
/// Перевіряє введені дані, публікує їх у MQTT і записує дію в журнал.
/// </summary>
public class ControlService
{
    private readonly MqttConnection _mqtt;
    private readonly SettingsStore _settings;
    private readonly ApplicationDbContext _db;

    public ControlService(MqttConnection mqtt, SettingsStore settings, ApplicationDbContext db)
    {
        _mqtt = mqtt;
        _settings = settings;
        _db = db;
    }

    public async Task<ControlResult> SendLampCommandAsync(string zoneId, string action, string userName)
    {
        ZoneInfo? zone = BuildingLayout.FindZone(zoneId);
        if (zone == null)
        {
            return new ControlResult(false, "Невідома зона.");
        }

        if (!LampCommand.IsValidAction(action))
        {
            return new ControlResult(false, "Невідома команда.");
        }

        var command = new LampCommand
        {
            Action = action,
            IssuedBy = userName,
            IssuedAtUtc = DateTimeOffset.UtcNow
        };

        bool sent = await _mqtt.PublishAsync(Topics.LampCommand(zoneId), MqttJson.Serialize(command));
        if (!sent)
        {
            return new ControlResult(false, "MQTT-брокер недоступний — команду не надіслано.");
        }

        await LogAsync(userName, ActionCategories.Command, $"{zone.Name}: {LampCommand.Describe(action)}");
        return new ControlResult(true, $"{zone.Name}: команду «{LampCommand.Describe(action)}» надіслано.");
    }

    public async Task<ControlResult> ApplySettingsAsync(ControlSettings settings, string userName)
    {
        List<string> errors = settings.Validate();
        if (errors.Count > 0)
        {
            return new ControlResult(false, string.Join(" ", errors));
        }

        ControlSettings old = _settings.Control;
        await _settings.SaveControlAsync(settings, userName);

        bool sent = await PublishCurrentSettingsAsync();

        await LogAsync(userName, ActionCategories.Setpoints,
            $"Увімкнення < {old.LuxOnBelow}→{settings.LuxOnBelow} лк; " +
            $"вимкнення > {old.LuxOffAbove}→{settings.LuxOffAbove} лк; " +
            $"затримка {old.OffDelaySeconds}→{settings.OffDelaySeconds} с");

        return sent
            ? new ControlResult(true, "Уставки збережено та передано симулятору.")
            : new ControlResult(true, "Уставки збережено в БД. Брокер зараз недоступний — їх буде передано після підключення.");
    }

    /// <summary>Публікує поточні уставки з прапорцем retain (симулятор отримає їх навіть після перезапуску).</summary>
    public Task<bool> PublishCurrentSettingsAsync() =>
        _mqtt.PublishAsync(Topics.ControlSettings, MqttJson.Serialize(_settings.Control), retain: true);

    public async Task LogAsync(string userName, string category, string details)
    {
        _db.OperatorActions.Add(new OperatorAction
        {
            UserName = userName,
            Category = category,
            Details = details,
            TimeUtc = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}
