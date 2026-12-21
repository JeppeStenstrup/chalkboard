namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbToastContainer
{
    [Inject] public CbToastService Toasts { get; set; } = default!;

    protected override void OnInitialized()
    {
        Toasts.OnChanged += HandleChanged;
    }

    private void HandleChanged() => InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        Toasts.OnChanged -= HandleChanged;
    }
}
