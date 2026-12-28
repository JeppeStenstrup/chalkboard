namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbChip
{
    [Parameter] public bool Selected { get; set; }
    [Parameter] public bool Highlighted { get; set; }
    [Parameter] public bool Dismissible { get; set; }
    [Parameter] public string? Href { get; set; }
    [Parameter] public string? Target { get; set; }
    [Parameter] public string? DismissAriaLabel { get; set; }
    [Parameter] public EventCallback OnClick { get; set; }
    [Parameter] public EventCallback OnDismiss { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string StateClasses =>
        $"{(Selected ? "is-selected " : "")}{(Highlighted ? "is-highlighted" : "")}".Trim();
}
