namespace Orbit.Engine;

// Keep a deadline on the original timeline. A late callback produces one update,
// never a burst of catch-up draws. Zero requests every distinct display timestamp.
internal sealed class FramePacer(double rate)
{
    private readonly double period = rate == 0 ? 0 : 1000 / rate;
    private double last = double.NaN;
    private double next;

    public bool TryAdvance(double timestamp, out double elapsed)
    {
        elapsed = 0;
        if (!double.IsFinite(timestamp) || timestamp <= last)
        {
            return false;
        }

        if (!double.IsNaN(last))
        {
            // Allow sub-millisecond timestamp rounding at refresh boundaries.
            if (timestamp + Math.Min(0.5, period / 10) < next)
            {
                return false;
            }

            elapsed = Math.Min(timestamp - last, Math.Max(100, period));
        }
        else
        {
            next = timestamp;
        }

        last = timestamp;
        if (period > 0)
        {
            next += period * Math.Max(1, Math.Floor((timestamp - next + Math.Min(0.5, period / 10)) / period) + 1);
        }
        else
        {
            next = timestamp;
        }
        return true;
    }
}
