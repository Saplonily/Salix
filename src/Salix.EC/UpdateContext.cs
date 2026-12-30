namespace Salix.EC;

/// <summary>The time step and borrowed input window for one update.</summary>
public readonly struct UpdateContext
{
    public UpdateContext(double deltaTime, InputContext input = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(deltaTime);
        if (!double.IsFinite(deltaTime))
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        }

        DeltaTime = deltaTime;
        Input = input;
    }

    public double DeltaTime { get; }
    public float DeltaTimeF => (float)DeltaTime;
    public InputContext Input { get; }

    public UpdateContext Scaled(double factor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(factor);
        return new(DeltaTime * factor, Input);
    }

    public UpdateContext WithInput(InputContext input) => new(DeltaTime, input);
}
