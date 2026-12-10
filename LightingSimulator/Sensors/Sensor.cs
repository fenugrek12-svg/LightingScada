namespace LightingSimulator.Sensors;

/// <summary>
/// Базовий клас датчика: назва, MQTT-тема, одиниця вимірювання та останнє значення.
/// </summary>
public abstract class Sensor
{
    protected Sensor(string name, string topic, string unit)
    {
        Name = name;
        Topic = topic;
        Unit = unit;
    }

    public string Name { get; }
    public string Topic { get; }
    public string Unit { get; }
    public double Value { get; protected set; }

    /// <summary>Виконати вимірювання (оновити Value).</summary>
    public abstract void Measure();
}
