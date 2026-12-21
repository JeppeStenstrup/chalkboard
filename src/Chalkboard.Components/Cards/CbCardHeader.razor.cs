namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbCardHeader
{
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Icon { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
