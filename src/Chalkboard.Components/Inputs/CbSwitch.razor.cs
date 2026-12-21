namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbSwitch
{
    [Parameter] public bool Checked { get; set; }
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }
    [Parameter] public string OnLabel { get; set; } = "Enabled";
    [Parameter] public string OffLabel { get; set; } = "Disabled";
    [Parameter] public bool Inline { get; set; }

    protected string? DisplayLabel => Inline ? Label : (Checked ? OnLabel : OffLabel);

    protected Task HandleChangeAsync(ChangeEventArgs e)
    {
        var next = bool.TryParse(e.Value?.ToString(), out var parsed) && parsed;
        return CheckedChanged.InvokeAsync(next);
    }
}
