namespace LightingSimulator.Model;

/// <summary>
/// Модель доби: прискорений модельний час і зовнішня (денна) освітленість.
/// За замовчуванням 1 реальна секунда = 4 модельні хвилини, тобто доба триває 6 хвилин —
/// на захисті видно і день (світло не вмикається), і вечір (світло вмикається).
/// </summary>
public class DaylightModel
{
    private const double SunriseHour = 6.0;
    private const double SunsetHour = 20.0;
    private const double NoonOutdoorLux = 10000;

    public DaylightModel(double startHour = 7.0, double simMinutesPerSecond = 4.0)
    {
        HourOfDay = startHour;
        SimMinutesPerSecond = simMinutesPerSecond;
    }

    /// <summary>Модельна година доби, 0–24.</summary>
    public double HourOfDay { get; private set; }

    public double SimMinutesPerSecond { get; set; }

    public string TimeText
    {
        get
        {
            int totalMinutes = (int)(HourOfDay * 60);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }

    /// <summary>Зовнішня освітленість (денне світло), лк. Вночі — 0.</summary>
    public double OutdoorLux
    {
        get
        {
            if (HourOfDay <= SunriseHour || HourOfDay >= SunsetHour)
            {
                return 0;
            }

            double phase = (HourOfDay - SunriseHour) / (SunsetHour - SunriseHour); // 0..1
            return NoonOutdoorLux * Math.Sin(Math.PI * phase);
        }
    }

    public void Advance(TimeSpan realElapsed)
    {
        HourOfDay += realElapsed.TotalSeconds * SimMinutesPerSecond / 60.0;
        HourOfDay %= 24.0;
    }

    public void JumpTo(double hour)
    {
        HourOfDay = hour % 24.0;
    }
}
