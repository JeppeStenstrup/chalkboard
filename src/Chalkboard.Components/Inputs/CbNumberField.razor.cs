namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbNumberField
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public double? Min { get; set; }
    [Parameter] public double? Max { get; set; }

    protected Task HandleInputAsync(ChangeEventArgs e)
        => ValueChanged.InvokeAsync(e.Value?.ToString());
}
