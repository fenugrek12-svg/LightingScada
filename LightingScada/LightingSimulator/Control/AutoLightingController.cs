using LightingScada.Core;
using LightingSimulator.Model;

namespace LightingSimulator.Control;

/// <summary>Рішення автоматики: що зробити зі світильником і чому.</summary>
public record ControlDecision(bool TurnOn, string Reason);

/// <summary>
/// Алгоритм автоматичного керування освітленням зони з гістерезисом.
///
/// Увімкнення: у зоні є люди І освітленість нижче уставки LuxOnBelow.
/// Вимкнення:  людей немає довше, ніж OffDelaySeconds,
///             АБО денного світла стало більше за LuxOffAbove.
///
/// Коли лампа горить, датчик бачить «сонце + лампу», тому для рішення про вимкнення
/// від показу віднімається паспортний внесок лампи (ZoneInfo.LampLux) — так оцінюється
/// саме денне світло. Різниця LuxOffAbove − LuxOnBelow утворює «мертву зону» (гістерезис),
/// що не дає світлу блимати на межі спрацювання.
/// </summary>
public class AutoLightingController
{
    public ControlDecision? Decide(LightingZone zone, ControlSettings settings, DateTime nowUtc)
    {
        if (zone.Mode != LampMode.Auto)
        {
            return null; // у ручному режимі автоматика не втручається
        }

        double measuredLux = zone.Illuminance.Value;
        bool occupied = zone.Presence.IsOccupied;

        if (!zone.Lamp.IsOn)
        {
            if (occupied && measuredLux < settings.LuxOnBelow)
            {
                return new ControlDecision(true,
                    $"Є люди, освітленість {measuredLux:F0} лк < уставки {settings.LuxOnBelow:F0} лк");
            }
            return null;
        }

        double secondsWithoutPeople = (nowUtc - zone.LastPresenceUtc).TotalSeconds;
        if (!occupied && secondsWithoutPeople >= settings.OffDelaySeconds)
        {
            return new ControlDecision(false,
                $"Людей немає понад {settings.OffDelaySeconds} с");
        }

        double daylightEstimate = Math.Max(0, measuredLux - zone.Info.LampLux);
        if (daylightEstimate > settings.LuxOffAbove)
        {
            return new ControlDecision(false,
                $"Достатньо денного світла: ≈{daylightEstimate:F0} лк > уставки {settings.LuxOffAbove:F0} лк");
        }

        return null;
    }
}
