namespace LightingSimulator.Model;

/// <summary>
/// Імітація людей у зоні: люди то приходять, то йдуть на випадкові проміжки часу.
/// Оператор симулятора може також зафіксувати присутність вручну (клавіші Q/W/E).
/// </summary>
public class OccupancyModel
{
    private readonly Random _random;
    private readonly (int Min, int Max) _presentSeconds;
    private readonly (int Min, int Max) _absentSeconds;
    private DateTime _nextChangeUtc;

    public OccupancyModel(Random random, (int, int) presentSeconds, (int, int) absentSeconds)
    {
        _random = random;
        _presentSeconds = presentSeconds;
        _absentSeconds = absentSeconds;
        IsOccupied = random.Next(2) == 0;
        ScheduleNext(DateTime.UtcNow);
    }

    public bool IsOccupied { get; private set; }

    /// <summary>Якщо true — люди «завжди є» (ручна фіксація для демонстрації).</summary>
    public bool ForcedPresent { get; set; }

    public void Update(DateTime nowUtc)
    {
        if (ForcedPresent)
        {
            IsOccupied = true;
            return;
        }

        if (nowUtc >= _nextChangeUtc)
        {
            IsOccupied = !IsOccupied;
            ScheduleNext(nowUtc);
        }
    }

    private void ScheduleNext(DateTime nowUtc)
    {
        var range = IsOccupied ? _presentSeconds : _absentSeconds;
        _nextChangeUtc = nowUtc.AddSeconds(_random.Next(range.Min, range.Max + 1));
    }
}
