namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbSelectField
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public IReadOnlyList<CbSelectOption> Options { get; set; } = [];

    protected Task HandleChangeAsync(ChangeEventArgs e)
        => ValueChanged.InvokeAsync(e.Value?.ToString());
}
