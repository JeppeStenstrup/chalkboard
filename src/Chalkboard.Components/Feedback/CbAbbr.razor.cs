namespace Chalkboard.Components;

using Chalkboard.Core.Nba;
using Microsoft.AspNetCore.Components;

public partial class CbAbbr
{
    [Parameter, EditorRequired] public string Term { get; set; } = string.Empty;
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public string Placement { get; set; } = "top";
    [Parameter] public string? Class { get; set; }

    private string? ResolvedDescription =>
        !string.IsNullOrWhiteSpace(Description)
            ? Description
            : BasketballGlossary.Describe(Term);
}
