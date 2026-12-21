using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public partial class CbCallout : CbComponentBase
{
    [Parameter] public CbVariant Variant { get; set; } = CbVariant.Info;
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Icon { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
}
