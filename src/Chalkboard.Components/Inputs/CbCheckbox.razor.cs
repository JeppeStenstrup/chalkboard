using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public partial class CbCheckbox : CbComponentBase
{
    [Parameter] public bool Checked { get; set; }
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }
    [Parameter] public string? Label { get; set; }
    [Parameter] public bool Disabled { get; set; }

    private Task HandleChangedAsync(ChangeEventArgs args)
    {
        var value = args.Value is bool b && b;
        return CheckedChanged.InvokeAsync(value);
    }
}
