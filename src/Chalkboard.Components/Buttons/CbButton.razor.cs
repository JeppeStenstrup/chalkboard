namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbButton
{
    [Parameter] public CbVariant Variant { get; set; } = CbVariant.Default;
    [Parameter] public CbSize Size { get; set; } = CbSize.Md;
    [Parameter] public string Type { get; set; } = "button";
    [Parameter] public string? Href { get; set; }
    [Parameter] public string? Target { get; set; }
    [Parameter] public bool Block { get; set; }
    [Parameter] public bool IconOnly { get; set; }
    [Parameter] public string? Icon { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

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
            var iconOnly = IconOnly ? "ec-btn-icon" : string.Empty;
            return $"ec-btn {variant} {size} {block} {iconOnly} {Class}".Trim();
        }
    }
}
