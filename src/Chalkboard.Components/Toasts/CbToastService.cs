namespace Chalkboard.Components;

public sealed record CbToastMessage(
    Guid Id,
    string Text,
    CbVariant Variant);

public sealed class CbToastService : IDisposable
{
    private readonly Lock _lock = new();
    private readonly List<CbToastMessage> _toasts = [];
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public event Action? OnChanged;

    public IReadOnlyList<CbToastMessage> GetToasts()
    {
        lock (_lock)
        {
            return [.. _toasts];
        }
    }

    public void ShowSuccess(string message) => Show(message, CbVariant.Success);
    public void ShowError(string message) => Show(message, CbVariant.Danger);
    public void ShowWarning(string message) => Show(message, CbVariant.Warning);
    public void ShowInfo(string message) => Show(message, CbVariant.Info);

    public void Show(string message, CbVariant variant = CbVariant.Info)
    {
        var item = new CbToastMessage(Guid.NewGuid(), message, variant);
        CancellationToken token;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _toasts.Add(item);
            token = _cts.Token;
        }
        OnChanged?.Invoke();
        _ = AutoDismissAsync(item.Id, token);
    }

    public void Dismiss(Guid id)
    {
        bool removed;
        lock (_lock)
        {
            removed = _toasts.RemoveAll(t => t.Id == id) > 0;
        }

        if (removed)
        {
            OnChanged?.Invoke();
        }
    }

    private async Task AutoDismissAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), cancellationToken);
            Dismiss(id);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _cts.Cancel();
        _cts.Dispose();
    }
}
