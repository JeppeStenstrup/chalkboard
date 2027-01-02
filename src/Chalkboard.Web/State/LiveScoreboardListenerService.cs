using Chalkboard.Data.Dna;
using Npgsql;

namespace Chalkboard.Web.State;

/// <summary>
/// Single web-process background listener holding one dedicated PostgreSQL connection
/// subscribed to <c>LISTEN chalkboard_live_scores</c>. Whenever the backend worker
/// pushes live score changes, this service reloads <c>LiveGameStates</c> once and
/// fans out <see cref="LiveScoreboardState.OnUpdated"/> to all connected Blazor circuits.
/// </summary>
public sealed class LiveScoreboardListenerService(
    LiveGamePulseService pulseService,
    LiveScoreboardState liveState,
    IConfiguration configuration,
    ILogger<LiveScoreboardListenerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ReloadStateSafeAsync(stoppingToken);

        var connString =
            configuration.GetConnectionString("chalkboard")
            ?? configuration.GetConnectionString("Chalkboard")
            ?? "Host=localhost;Port=5432;Database=chalkboard;Username=postgres;Password=postgres";

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var conn = new NpgsqlConnection(connString);
                var notified = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                conn.Notification += (_, _) => notified.TrySetResult();

                await conn.OpenAsync(stoppingToken);
                await using (var cmd = new NpgsqlCommand($"LISTEN {LiveGamePulseService.NotifyChannel};", conn))
                {
                    await cmd.ExecuteNonQueryAsync(stoppingToken);
                }

                // Refresh once immediately upon (re)connecting so nothing pushed during reconnect is missed.
                await ReloadStateSafeAsync(stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    await conn.WaitAsync(stoppingToken);
                    if (notified.Task.IsCompleted)
                    {
                        notified = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        await ReloadStateSafeAsync(stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "LiveScoreboardListenerService reconnecting to PostgreSQL in 5s...");
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task ReloadStateSafeAsync(CancellationToken ct)
    {
        try
        {
            var rows = await pulseService.GetCurrentLiveGamesAsync(ct);
            liveState.ReplaceAll(rows);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "LiveScoreboardListenerService reload failed (non-fatal).");
        }
    }
}
