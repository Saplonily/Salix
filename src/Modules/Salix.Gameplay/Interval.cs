namespace Salix.Gameplay;

/// <summary>A repeating timer in seconds. The default value is disabled.</summary>
public struct Interval
{
    private double _elapsed;

    public Interval(float period)
    {
        Timing.ValidateDuration(period, nameof(period));
        Period = period;
    }

    public float Period { get; }
    public readonly float Elapsed => (float)_elapsed;
    public readonly float Remaining => (float)(Period - _elapsed);
    public readonly float Progress => Period == 0 ? 0 : (float)(_elapsed / Period);

    public void Reset() => _elapsed = 0;

    /// <summary>Returns the number of periods crossed, retaining fractional time for the next step.</summary>
    public int Update(float dt)
    {
        Timing.ValidateStep(dt);
        if (Period == 0 || dt == 0) return 0;

        double next = Timing.Wrap(_elapsed, dt, Period, out double cycles);
        int count = checked((int)cycles);
        _elapsed = next;
        return count;
    }
}
