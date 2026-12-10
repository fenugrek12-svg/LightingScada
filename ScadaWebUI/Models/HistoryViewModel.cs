using ScadaWebUI.Data;

namespace ScadaWebUI.Models;

public class HistoryViewModel
{
    public string? Topic { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalCount { get; set; }
    public List<SensorSample> Samples { get; set; } = new();
}
