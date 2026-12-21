namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

public partial class CbFileButton : CbComponentBase
{
    private int _inputKey;

    [Parameter] public CbVariant Variant { get; set; } = CbVariant.Default;
    [Parameter] public CbSize Size { get; set; } = CbSize.Md;
    [Parameter] public bool Block { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public bool Loading { get; set; }
    [Parameter] public string? Icon { get; set; }
    [Parameter] public string? Accept { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public EventCallback<InputFileChangeEventArgs> OnFileSelected { get; set; }

    protected int IconSize => Size switch
    {
        CbSize.Sm => 14,
        CbSize.Lg => 18,
        _ => 15
    };

    protected string ButtonClass
    {
        get
        {
            var variant = $"ec-btn-{Variant.ToString().ToLowerInvariant()}";
            var size = $"ec-btn-{Size.ToString().ToLowerInvariant()}";
            var block = Block ? "ec-btn-block" : string.Empty;
            var disabled = Disabled || Loading ? "ec-btn-disabled" : string.Empty;
            return $"ec-file-btn ec-btn {variant} {size} {block} {disabled} {Class}".Trim();
        }
    }

    protected async Task HandleChangeAsync(InputFileChangeEventArgs args)
    {
        try
        {
            await OnFileSelected.InvokeAsync(args);
        }
        finally
        {
            _inputKey++;
        }
    }
}
