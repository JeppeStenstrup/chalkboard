namespace Chalkboard.Components;

using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Microsoft.AspNetCore.Components;

public partial class CbAbbr
{
    [Parameter, EditorRequired] public string Term { get; set; } = string.Empty;
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public string Placement { get; set; } = "top";
    [Parameter] public string? Class { get; set; }
    [Parameter] public bool Hockey { get; set; }

    private string? ResolvedDescription =>
        !string.IsNullOrWhiteSpace(Description)
            ? Description
            : Hockey
                ? (HockeyGlossary.Describe(Term) ?? BasketballGlossary.Describe(Term))
                : (BasketballGlossary.Describe(Term) ?? HockeyGlossary.Describe(Term));
}
