namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbFormGroup
{
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? ForId { get; set; }
    [Parameter] public bool Required { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public string? ErrorMessage { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
