namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbTable<TItem>
{
    [Parameter, EditorRequired] public IEnumerable<TItem> Items { get; set; } = [];
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }
    [Parameter, EditorRequired] public RenderFragment<TItem> RowTemplate { get; set; } = default!;
    [Parameter] public RenderFragment? Toolbar { get; set; }
    [Parameter] public RenderFragment? BulkBar { get; set; }
    [Parameter] public RenderFragment? Footer { get; set; }
    [Parameter] public RenderFragment? EmptyContent { get; set; }
    [Parameter] public string EmptyText { get; set; } = "No data found.";
    [Parameter] public bool Card { get; set; }
    [Parameter] public bool Compact { get; set; }
    [Parameter] public bool StickyFirstColumn { get; set; }
    [Parameter] public Func<TItem, string?>? RowClass { get; set; }
}
