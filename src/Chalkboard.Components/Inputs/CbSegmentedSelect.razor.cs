namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public partial class CbSegmentedSelect
{
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public IReadOnlyList<CbSelectOption> Options { get; set; } = [];

    protected Task SelectAsync(string optionValue)
        => ValueChanged.InvokeAsync(optionValue);
}
