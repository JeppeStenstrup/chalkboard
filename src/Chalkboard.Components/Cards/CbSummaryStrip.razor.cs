using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public sealed record CbSummaryItem(
    string Label,
    string Value,
    string? Meta = null,
    CbVariant Variant = CbVariant.Default);

public partial class CbSummaryStrip : CbComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<CbSummaryItem> Items { get; set; } = [];

    private static string GetValueClass(CbVariant variant) => variant switch
    {
        CbVariant.Primary => "is-primary",
        CbVariant.Success => "is-success",
        CbVariant.Warning => "is-warning",
        CbVariant.Danger => "is-danger",
        _ => string.Empty
    };
}
