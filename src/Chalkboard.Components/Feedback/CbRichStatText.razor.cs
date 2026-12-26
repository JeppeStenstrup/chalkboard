namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbRichStatText
{
    [Parameter] public string? Text { get; set; }
    [Parameter] public bool Hockey { get; set; }
}
