namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbPasswordField
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    protected bool IsRevealed { get; private set; }

    protected Task HandleInputAsync(ChangeEventArgs e)
        => ValueChanged.InvokeAsync(e.Value?.ToString());

    protected void ToggleReveal() => IsRevealed = !IsRevealed;
}
