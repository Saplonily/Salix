using System.Diagnostics;

namespace Salix;

/// <summary>Provides deadline-based software pacing for a desktop frame driver.</summary>
public sealed class DesktopFramePacer : IDisposable
{
    private readonly IDisposable? _timerResolution;
    private bool _disposed;

    public DesktopFramePacer()
    {
        _timerResolution = TimerResolution.Acquire();
    }

    /// <summary>Waits until the deadline measured from the start of the current frame. A zero limit does not wait.</summary>
    /// <param name="frameStartTimestamp">The frame start from <see cref="Stopwatch.GetTimestamp"/>.</param>
    /// <param name="frameRateLimit">A finite, nonnegative software limit in frames per second.</param>
    public void WaitForNextFrame(long frameStartTimestamp, double frameRateLimit)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!double.IsFinite(frameRateLimit) || frameRateLimit < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameRateLimit));
        }

        if (frameRateLimit == 0.0)
        {
            return;
        }

        double deadlineMilliseconds = 1000.0 / frameRateLimit;
        while (true)
        {
            double elapsedMilliseconds = (Stopwatch.GetTimestamp() - frameStartTimestamp) * 1000.0 / Stopwatch.Frequency;
            double remainingMilliseconds = deadlineMilliseconds - elapsedMilliseconds;
            if (remainingMilliseconds <= 0.0)
            {
                return;
            }

            if (remainingMilliseconds > 2.0)
            {
                Thread.Sleep((int)Math.Min(remainingMilliseconds - 1.5, int.MaxValue));
            }
            else
            {
                Thread.SpinWait(1);
            }
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _timerResolution?.Dispose();
        }
    }
}
