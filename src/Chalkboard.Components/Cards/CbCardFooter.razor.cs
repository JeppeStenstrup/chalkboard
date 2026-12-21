namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbCardFooter
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
