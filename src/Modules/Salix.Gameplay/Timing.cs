namespace Salix.Gameplay;

internal static class Timing
{
    private static readonly double FloatPrecision = float.BitIncrement(1f) - 1d;

    internal static void ValidateDuration(float duration, string name)
    {
        if (duration is not (> 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(name);
    }

    internal static void ValidateStep(float dt)
    {
        if (dt is not (>= 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(dt));
    }

    internal static double Advance(double elapsed, double dt, double duration)
    {
        if (dt == 0) return elapsed;
        double next = elapsed + dt;
        // Accumulated float inputs can straddle a boundary even with a double accumulator.
        return elapsed > 0 && Math.Abs(next - duration) <= duration * FloatPrecision ? duration : next;
    }

    internal static double Wrap(double elapsed, float dt, double period, out double cycles)
    {
        cycles = 0;
        double step = dt;
        if (step >= period)
        {
            // Reduce large steps before adding the existing phase so it isn't lost to rounding.
            double quotient = step / period;
            double nearest = Math.Round(quotient);
            if ((float)(nearest * period) == dt && step - float.BitDecrement(dt) < period)
            {
                // A whole number of periods (e.g. 0.7f / 0.1f) rounded to a single float.
                cycles = nearest;
                return elapsed;
            }
            cycles = Math.Floor(quotient);
            step %= period;
        }

        double next = Advance(elapsed, step, period);
        if (next < period) return next;
        cycles++;
        return next - period;
    }
}
