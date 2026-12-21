namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbTextField
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public string InputType { get; set; } = "text";

    protected Task HandleInputAsync(ChangeEventArgs e)
        => ValueChanged.InvokeAsync(e.Value?.ToString());
}
