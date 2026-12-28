namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

/// <summary>
/// Inline "i" source attribution icon with a pure-CSS hover/focus tooltip
/// that links directly to the Data &amp; Methodology (/sources) page.
/// </summary>
public partial class CbSourceInfo
{
    /// <summary>Short provider list shown in the tooltip (e.g. "NBA.com Stats · ESPN").</summary>
    [Parameter, EditorRequired]
    public string Source { get; set; } = string.Empty;

    /// <summary>Optional brief context (e.g. refresh cadence or derived-metric note).</summary>
    [Parameter]
    public string? Note { get; set; }

    /// <summary>Optional visible label next to the "i" icon; omit for icon-only trigger.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>Optional heading inside the tooltip (defaults to "Data Source").</summary>
    [Parameter]
    public string Title { get; set; } = "Data Source";

    /// <summary>Optional anchor ID on /sources (e.g. "nba-injuries", "methodology-dna").</summary>
    [Parameter]
    public string? SectionId { get; set; }

    /// <summary>Tooltip placement: "bottom" (default), "bottom-right", or "top".</summary>
    [Parameter]
    public string Placement { get; set; } = "bottom";

    protected string Href => string.IsNullOrWhiteSpace(SectionId)
        ? "/sources"
        : $"/sources#{SectionId.Trim().TrimStart('#')}";

    protected string AriaLabel => string.IsNullOrWhiteSpace(Note)
        ? $"{Title}: {Source}. View data sources and methodology."
        : $"{Title}: {Source}. {Note}. View data sources and methodology.";
}
