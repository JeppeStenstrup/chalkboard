namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbConfirmModal
{
    [Parameter] public bool IsVisible { get; set; }
    [Parameter] public string Title { get; set; } = "Confirm action";
    [Parameter] public string Message { get; set; } = "Are you sure?";
    [Parameter] public string ConfirmLabel { get; set; } = "Confirm";
    [Parameter] public CbVariant ConfirmVariant { get; set; } = CbVariant.Danger;
    [Parameter] public EventCallback OnConfirm { get; set; }
    [Parameter] public EventCallback OnCancel { get; set; }

    protected Task ConfirmAsync() => OnConfirm.InvokeAsync();
    protected Task CancelAsync() => OnCancel.InvokeAsync();
}
