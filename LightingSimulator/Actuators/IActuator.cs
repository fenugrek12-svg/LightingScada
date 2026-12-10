namespace LightingSimulator.Actuators;

/// <summary>
/// Спільний інтерфейс виконавчого механізму (як у ЛР12).
/// </summary>
public interface IActuator
{
    string Name { get; }
    bool IsOn { get; }
    void TurnOn();
    void TurnOff();
}
