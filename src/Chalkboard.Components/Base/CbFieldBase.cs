namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public abstract class CbFieldBase : CbComponentBase
{
    private static int s_counter;

    [Parameter] public string Id { get; set; } = $"ec-field-{Interlocked.Increment(ref s_counter)}";
    [Parameter] public string? Label { get; set; }
    [Parameter] public string? Description { get; set; }
    [Parameter] public string? ErrorMessage { get; set; }
    [Parameter] public bool Required { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public string? Placeholder { get; set; }

    protected bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
}
