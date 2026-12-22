using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public partial class HalfCourt : CbComponentBase
{
    [Parameter] public CourtTheme Theme { get; set; } = CourtTheme.Chalkboard;
    [Parameter] public string AriaLabel { get; set; } = "NBA half-court diagram";
    [Parameter] public string MarkerPrefix { get; set; } = "cb";
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected string CutMarkerId => $"{MarkerPrefix}-arrow-cut";
    protected string PassMarkerId => $"{MarkerPrefix}-arrow-pass";
    protected string DribbleMarkerId => $"{MarkerPrefix}-arrow-dribble";
    protected string ShotMarkerId => $"{MarkerPrefix}-arrow-shot";

    protected string ThemeClass => Theme == CourtTheme.Hardwood
        ? "cb-court-hardwood"
        : "cb-court-chalkboard";
}
