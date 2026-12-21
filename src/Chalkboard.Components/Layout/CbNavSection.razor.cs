namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbNavSection
{
    [Parameter] public string? Title { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
