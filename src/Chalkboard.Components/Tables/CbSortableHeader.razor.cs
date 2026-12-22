namespace Chalkboard.Components;

using Chalkboard.Core.Nba;
using Microsoft.AspNetCore.Components;

public partial class CbSortableHeader
{
    [Parameter, EditorRequired] public string Label { get; set; } = string.Empty;
    [Parameter, EditorRequired] public string ColumnKey { get; set; } = string.Empty;
    [Parameter] public string? ActiveSortKey { get; set; }
    [Parameter] public bool SortDescending { get; set; } = true;
    [Parameter] public bool Numeric { get; set; } = true;
    [Parameter] public string? Title { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public EventCallback<string> OnSort { get; set; }

    private bool IsActive => string.Equals(ActiveSortKey, ColumnKey, StringComparison.OrdinalIgnoreCase);

    private string? ResolvedTitle =>
        !string.IsNullOrWhiteSpace(Title)
            ? Title
            : BasketballGlossary.Describe(Label) ?? BasketballGlossary.Describe(ColumnKey);

    private Task HandleClickAsync() => OnSort.InvokeAsync(ColumnKey);
}
