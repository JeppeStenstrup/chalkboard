using Chalkboard.Core.Admin;
using Chalkboard.Data.Admin;

namespace Chalkboard.Web.State;

/// <summary>
/// Drains <see cref="UsageEventQueue"/> in bounded batches and writes to PostgreSQL
/// off the request path so telemetry adds zero latency to page loads.
/// </summary>
public sealed class UsageEventWriterService(
    UsageEventQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<UsageEventWriterService> logger) : BackgroundService
{
    private const int MaxBatchSize = 50;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<UsageEventInput>(MaxBatchSize);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var flushCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                flushCts.CancelAfter(FlushInterval);

                try
                {
                    while (batch.Count < MaxBatchSize && await queue.Reader.WaitToReadAsync(flushCts.Token))
                    {
                        while (batch.Count < MaxBatchSize && queue.Reader.TryRead(out var item))
                        {
                            batch.Add(item);
                        }
                    }
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    // Flush interval elapsed.
                }

                if (batch.Count > 0)
                {
                    await FlushAsync(batch, stoppingToken);
                    batch.Clear();
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "UsageEventWriterService flush failed; dropping {Count} event(s).", batch.Count);
                batch.Clear();
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        if (batch.Count > 0)
        {
            try { await FlushAsync(batch, CancellationToken.None); }
            catch { /* Best-effort shutdown flush */ }
        }
    }

    private async Task FlushAsync(List<UsageEventInput> batch, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var analytics = scope.ServiceProvider.GetRequiredService<UsageAnalyticsService>();
        await analytics.WriteBatchAsync(batch, ct);
    }
}
