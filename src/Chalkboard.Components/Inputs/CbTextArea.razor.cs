namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbTextArea
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public int Rows { get; set; } = 3;

    protected Task HandleInputAsync(ChangeEventArgs e)
        => ValueChanged.InvokeAsync(e.Value?.ToString());
}
