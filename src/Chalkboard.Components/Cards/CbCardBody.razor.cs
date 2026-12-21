namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbCardBody
{
    [Parameter] public bool NoPadding { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
