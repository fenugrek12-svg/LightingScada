namespace LightingScada.Core;

/// <summary>
/// Уставки автоматичного керування освітленням.
/// Задаються технічним спеціалістом у вебінтерфейсі та передаються симулятору через MQTT.
/// </summary>
public class ControlSettings
{
    /// <summary>Увімкнути світло, якщо в зоні є люди і освітленість нижче цього значення, лк.</summary>
    public double LuxOnBelow { get; set; } = 300;

    /// <summary>
    /// Вимкнути світло, якщо денного світла (без урахування самої лампи) стало більше за це значення, лк.
    /// Різниця між LuxOffAbove і LuxOnBelow — це гістерезис («мертва зона»).
    /// </summary>
    public double LuxOffAbove { get; set; } = 450;

    /// <summary>Через скільки секунд після того, як люди пішли, вимкнути світло.</summary>
    public int OffDelaySeconds { get; set; } = 15;

    public const double MinLux = 0;
    public const double MaxLux = 2000;
    public const double MinHysteresis = 50;

    /// <summary>
    /// Перевіряє коректність уставок. Повертає перелік помилок (порожній, якщо все гаразд).
    /// </summary>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (LuxOnBelow < MinLux || LuxOnBelow > MaxLux)
            errors.Add($"Поріг увімкнення має бути в межах {MinLux}–{MaxLux} лк.");

        if (LuxOffAbove < MinLux || LuxOffAbove > MaxLux)
            errors.Add($"Поріг вимкнення має бути в межах {MinLux}–{MaxLux} лк.");

        if (LuxOffAbove - LuxOnBelow < MinHysteresis)
            errors.Add($"Поріг вимкнення має бути більшим за поріг увімкнення щонайменше на {MinHysteresis} лк (гістерезис).");

        if (OffDelaySeconds < 0 || OffDelaySeconds > 600)
            errors.Add("Затримка вимкнення має бути в межах 0–600 с.");

        return errors;
    }
}
