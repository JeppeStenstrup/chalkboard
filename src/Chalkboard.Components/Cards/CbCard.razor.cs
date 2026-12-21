namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbCard
{
    [Parameter] public CbVariant Accent { get; set; } = CbVariant.Default;
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
