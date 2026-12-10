namespace ScadaWebUI.Models;

/// <summary>Перетворення дат з форми (локальний час) у UTC для запитів до БД.</summary>
public static class TimeRange
{
    public static DateTimeOffset? ToUtc(DateTime? local) =>
        local.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(local.Value, DateTimeKind.Local)).ToUniversalTime()
            : null;
}
