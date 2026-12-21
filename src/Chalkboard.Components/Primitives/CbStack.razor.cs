namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbStack
{
    [Parameter] public CbDirection Direction { get; set; } = CbDirection.Column;
    [Parameter] public string Gap { get; set; } = "var(--ec-spacing-3)";
    [Parameter] public string? Align { get; set; }
    [Parameter] public string? Justify { get; set; }
    [Parameter] public bool Wrap { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected string ComputedStyle
    {
        get
        {
            var align = !string.IsNullOrWhiteSpace(Align) ? $"align-items: {Align};" : string.Empty;
            var justify = !string.IsNullOrWhiteSpace(Justify) ? $"justify-content: {Justify};" : string.Empty;
            return $"gap: {Gap}; {align} {justify} {Style}";
        }
    }
}
