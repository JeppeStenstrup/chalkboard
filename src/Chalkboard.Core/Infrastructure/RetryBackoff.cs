namespace Chalkboard.Core.Infrastructure;

public static class RetryBackoff
{
    /// <summary>
    /// Computes an exponential backoff delay with symmetric +/- jitter.
    /// </summary>
    public static TimeSpan ComputeDelay(
        int attemptNumber,
        TimeSpan initialDelay,
        TimeSpan maxDelay,
        double jitterRatio = 0.2,
        int maxExponent = 10,
        TimeSpan? minDelay = null)
    {
        var effectiveInitial = initialDelay > TimeSpan.Zero ? initialDelay : TimeSpan.FromSeconds(1);
        var effectiveMax = maxDelay >= effectiveInitial ? maxDelay : effectiveInitial;

        var exponent = Math.Clamp(attemptNumber - 1, 0, Math.Max(0, maxExponent));
        var baseDelayMs = Math.Min(
            effectiveInitial.TotalMilliseconds * Math.Pow(2, exponent),
            effectiveMax.TotalMilliseconds);

        var clampedJitter = Math.Clamp(jitterRatio, 0.0, 0.99);
        var jitterFactor = clampedJitter > 0
            ? (1.0 - clampedJitter) + (Random.Shared.NextDouble() * (2.0 * clampedJitter))
            : 1.0;

        var floorMs = minDelay.HasValue
            ? Math.Min(minDelay.Value.TotalMilliseconds, effectiveMax.TotalMilliseconds)
            : 1.0;
        var jitteredMs = Math.Clamp(baseDelayMs * jitterFactor, Math.Max(1.0, floorMs), effectiveMax.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(jitteredMs);
    }
}
