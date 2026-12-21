namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbGrid
{
    [Parameter] public string? Columns { get; set; }
    [Parameter] public string? MinItemWidth { get; set; }
    [Parameter] public string Gap { get; set; } = "var(--ec-spacing-4)";
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected string ComputedStyle
    {
        get
        {
            var template = !string.IsNullOrWhiteSpace(MinItemWidth)
                ? $"repeat(auto-fill, minmax({MinItemWidth}, 1fr))"
                : !string.IsNullOrWhiteSpace(Columns)
                    ? (int.TryParse(Columns, out var n) ? $"repeat({n}, minmax(0, 1fr))" : Columns)
                    : "repeat(auto-fit, minmax(220px, 1fr))";

            return $"grid-template-columns: {template}; gap: {Gap}; {Style}";
        }
    }
}
