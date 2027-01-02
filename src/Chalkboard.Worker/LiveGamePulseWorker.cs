using Chalkboard.Core.Admin;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Worker;

/// <summary>
/// Single backend poller for Active-Window Live Game Pulse (#244).
/// Runs strictly on the Scheduler (or All) worker role, ticks every 75 seconds,
/// makes 0 HTTP requests during dormant off-hours, and pushes changed live scores
/// to <c>Chalkboard.Web</c> via PostgreSQL <c>LISTEN/NOTIFY</c>.
/// </summary>
public sealed class LiveGamePulseWorker(
    IServiceScopeFactory scopeFactory,
    LiveGamePulseService pulseService,
    IngestionOptions options,
    ILogger<LiveGamePulseWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(75);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var role = (options.WorkerRole ?? "All").Trim();
        if (!string.Equals(role, "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(role, "Scheduler", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("LiveGamePulseWorker disabled on worker role '{Role}'.", role);
            return;
        }

        // Allow BackgroundJobProcessorWorker to finish startup migrations.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(12), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        logger.LogInformation("LiveGamePulseWorker started (75s active-window cadence, 0 calls off-hours).");

        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.EnableAutoScheduler)
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var jobConfigs = scope.ServiceProvider.GetRequiredService<ScheduledJobConfigService>();
                    if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.LiveGamePulse, stoppingToken))
                    {
                        var res = await pulseService.PollOnceAsync(forceEvenIfDormant: false, stoppingToken);
                        if (res.TryGetValue(out var summary) && !summary.StartsWith("Dormant", StringComparison.Ordinal))
                        {
                            logger.LogInformation("LiveGamePulse: {Summary}", summary);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "LiveGamePulseWorker cycle failed (non-fatal).");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
