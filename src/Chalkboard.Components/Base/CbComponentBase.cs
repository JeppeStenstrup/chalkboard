namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public abstract class CbComponentBase : ComponentBase
{
    [Parameter] public string? Class { get; set; }
    [Parameter] public string? Style { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public Dictionary<string, object> AdditionalAttributes { get; set; } = [];
}
