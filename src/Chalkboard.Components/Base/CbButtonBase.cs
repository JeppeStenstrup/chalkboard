namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

public abstract class CbButtonBase : CbComponentBase
{
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool Loading { get; set; }
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    protected async Task OnClickHandlerAsync(MouseEventArgs ev)
    {
        if (Disabled || Loading)
        {
            return;
        }

        await OnClick.InvokeAsync(ev);
    }
}
