using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Chalkboard.Components;

public partial class CbCodePreview : CbComponentBase
{
    private bool _copied;

    [Parameter] public string? Method { get; set; }
    [Parameter] public string? Endpoint { get; set; }
    [Parameter] public string? Title { get; set; }
    [Parameter] public IReadOnlyList<string>? Headers { get; set; }
    [Parameter] public string Code { get; set; } = string.Empty;
    [Parameter] public bool ShowCopyButton { get; set; } = true;

    private async Task CopyAsync()
    {
        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", Code);
            _copied = true;
            StateHasChanged();
            await Task.Delay(1600);
            _copied = false;
        }
        catch (JSException)
        {
            // Clipboard access may be blocked in non-HTTPS contexts.
        }
    }
}
