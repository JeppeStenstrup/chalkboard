using Chalkboard.Core.Court;
using Chalkboard.Core.Playbook;
using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public partial class PlayAnimator : CbComponentBase, IAsyncDisposable
{
    private static readonly double[] SpeedOptions = [0.75, 1.0, 1.5];

    private readonly string _markerPrefix = $"cb-{Guid.NewGuid():N}"[..11];
    private CancellationTokenSource? _playbackCts;
    private Task? _playbackTask;
    private int _currentStep;
    private bool _isPlaying;
    private double _playbackSpeed = 1.0;
    private IReadOnlyList<PlayKeyframe>? _lastKeyframes;

    [Parameter] public IReadOnlyList<PlayKeyframe> Keyframes { get; set; } = [];
    [Parameter] public CourtTheme Theme { get; set; } = CourtTheme.Chalkboard;
    [Parameter] public string AriaLabel { get; set; } = "Animated NBA play diagram";
    [Parameter] public bool ShowDefense { get; set; } = true;
    [Parameter] public bool ShowActions { get; set; } = true;
    [Parameter] public bool ShowShotIndicator { get; set; }
    [Parameter] public bool ShowControls { get; set; } = true;
    [Parameter] public bool HideCaptions { get; set; }
    [Parameter] public bool AutoPlay { get; set; }
    [Parameter] public bool Loop { get; set; } = true;
    [Parameter] public string? HighlightedPlayerId { get; set; }
    [Parameter] public string? WrongPlayerId { get; set; }
    [Parameter] public EventCallback<int> OnStepChanged { get; set; }
    [Parameter] public EventCallback<string> OnPlayerClick { get; set; }

    protected bool IsLastStep => Keyframes.Count > 0 && _currentStep == Keyframes.Count - 1;

    protected PlayKeyframe? CurrentFrame =>
        Keyframes.Count > 0 && _currentStep >= 0 && _currentStep < Keyframes.Count
            ? Keyframes[_currentStep]
            : null;

    protected int TransitionMs
    {
        get
        {
            var baseMs = CurrentFrame?.DurationMs ?? 1000;
            var scaled = (int)Math.Round((baseMs * 0.78) / _playbackSpeed);
            return Math.Clamp(scaled, 250, 1600);
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (!ReferenceEquals(_lastKeyframes, Keyframes))
        {
            _lastKeyframes = Keyframes;
            await StopPlaybackAsync();
            _currentStep = 0;

            if (AutoPlay && Keyframes.Count > 1)
            {
                StartPlayback();
            }
        }
        else if (_currentStep >= Keyframes.Count && Keyframes.Count > 0)
        {
            _currentStep = Keyframes.Count - 1;
        }
    }

    protected string PlayerTransformStyle(double svgX, double svgY) =>
        $"transform: translate({NbaCourtGeometry.Fmt(svgX)}px, {NbaCourtGeometry.Fmt(svgY)}px); transition-duration: {TransitionMs}ms;";

    protected static (double X, double Y)? ResolveBallPosition(PlayKeyframe frame)
    {
        var holder = frame.Offense.FirstOrDefault(p =>
            string.Equals(p.Id, frame.BallHolderId, StringComparison.OrdinalIgnoreCase));
        if (holder is null)
        {
            return null;
        }

        var (sx, sy) = NbaCourtGeometry.ToSvg(holder.X, holder.Y);
        // Offset slightly to the player's top-right hip so the number remains readable.
        return (sx + 15.0, sy - 11.0);
    }

    protected static (double X1, double Y1, double X2, double Y2)? ResolveActionCoordinates(
        PlayKeyframe frame,
        CourtAction action)
    {
        var from = FindPlayer(frame, action.FromPlayerId);
        if (from is null)
        {
            return null;
        }

        var (x1, y1) = NbaCourtGeometry.ToSvg(from.X, from.Y);

        if (action.TargetX.HasValue && action.TargetY.HasValue)
        {
            var (x2, y2) = NbaCourtGeometry.ToSvg(action.TargetX.Value, action.TargetY.Value);
            return (x1, y1, x2, y2);
        }

        if (!string.IsNullOrWhiteSpace(action.ToPlayerId))
        {
            var to = FindPlayer(frame, action.ToPlayerId);
            if (to is not null)
            {
                var (x2, y2) = NbaCourtGeometry.ToSvg(to.X, to.Y);
                return (x1, y1, x2, y2);
            }
        }

        return null;
    }

    private static PlayerPlacement? FindPlayer(PlayKeyframe frame, string playerId) =>
        frame.Offense.FirstOrDefault(p => string.Equals(p.Id, playerId, StringComparison.OrdinalIgnoreCase))
        ?? frame.Defense.FirstOrDefault(p => string.Equals(p.Id, playerId, StringComparison.OrdinalIgnoreCase));

    protected async Task TogglePlayAsync()
    {
        if (_isPlaying)
        {
            await StopPlaybackAsync();
            return;
        }

        if (Keyframes.Count <= 1)
        {
            return;
        }

        if (_currentStep >= Keyframes.Count - 1)
        {
            _currentStep = 0;
            await NotifyStepChangedAsync();
        }

        StartPlayback();
    }

    protected async Task PreviousStepAsync()
    {
        await StopPlaybackAsync();
        if (_currentStep > 0)
        {
            _currentStep--;
            await NotifyStepChangedAsync();
        }
    }

    protected async Task NextStepAsync()
    {
        await StopPlaybackAsync();
        if (_currentStep < Keyframes.Count - 1)
        {
            _currentStep++;
            await NotifyStepChangedAsync();
        }
    }

    protected async Task RestartAsync()
    {
        await StopPlaybackAsync();
        _currentStep = 0;
        await NotifyStepChangedAsync();
    }

    protected async Task GoToStepAsync(int index)
    {
        await StopPlaybackAsync();
        if (index >= 0 && index < Keyframes.Count)
        {
            _currentStep = index;
            await NotifyStepChangedAsync();
        }
    }

    protected void SetSpeed(double speed)
    {
        _playbackSpeed = speed;
    }

    protected Task HandlePlayerClickAsync(string playerId) =>
        OnPlayerClick.HasDelegate ? OnPlayerClick.InvokeAsync(playerId) : Task.CompletedTask;

    private void StartPlayback()
    {
        _playbackCts = new CancellationTokenSource();
        _isPlaying = true;
        _playbackTask = RunPlaybackLoopAsync(_playbackCts.Token);
    }

    private async Task RunPlaybackLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && Keyframes.Count > 1)
            {
                var durationMs = CurrentFrame?.DurationMs ?? 1100;
                var delayMs = Math.Clamp((int)Math.Round(durationMs / _playbackSpeed), 400, 3000);
                await Task.Delay(delayMs, ct);

                await InvokeAsync(async () =>
                {
                    if (_currentStep < Keyframes.Count - 1)
                    {
                        _currentStep++;
                        await NotifyStepChangedAsync();
                        StateHasChanged();
                    }
                    else if (Loop)
                    {
                        _currentStep = 0;
                        await NotifyStepChangedAsync();
                        StateHasChanged();
                    }
                    else
                    {
                        _isPlaying = false;
                        StateHasChanged();
                    }
                });

                if (!_isPlaying)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on pause, navigation, or component disposal.
        }
    }

    private async Task StopPlaybackAsync()
    {
        _isPlaying = false;
        if (_playbackCts is not null)
        {
            await _playbackCts.CancelAsync();
            if (_playbackTask is not null)
            {
                try
                {
                    await _playbackTask;
                }
                catch (OperationCanceledException)
                {
                    // Ignore cancellation.
                }
            }

            _playbackCts.Dispose();
            _playbackCts = null;
            _playbackTask = null;
        }
    }

    private Task NotifyStepChangedAsync() =>
        OnStepChanged.HasDelegate ? OnStepChanged.InvokeAsync(_currentStep) : Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await StopPlaybackAsync();
    }
}
