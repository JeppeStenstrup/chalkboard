namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbBadge
{
    [Parameter] public CbVariant Variant { get; set; } = CbVariant.Neutral;
    [Parameter] public CbSize Size { get; set; } = CbSize.Md;
    [Parameter] public string? Icon { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
