namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbStatusDot
{
    [Parameter] public bool Online { get; set; }
    [Parameter] public CbVariant? Variant { get; set; }
    [Parameter] public string? Title { get; set; }

    protected string StatusClass => Variant switch
    {
        CbVariant.Success => "online",
        CbVariant.Warning => "warning",
        CbVariant.Danger => "danger",
        not null => "offline",
        null => Online ? "online" : "offline"
    };
}
