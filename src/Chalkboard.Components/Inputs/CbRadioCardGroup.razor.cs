using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public sealed record CbRadioCardOption(string Value, string Label, string? Description = null);

public partial class CbRadioCardGroup : CbComponentBase
{
    private readonly string _groupName = $"ec-radio-{Guid.NewGuid():N}";

    [Parameter] public IReadOnlyList<CbRadioCardOption> Options { get; set; } = [];
    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string> ValueChanged { get; set; }
    [Parameter] public bool Disabled { get; set; }

    private Task SelectAsync(string value) => ValueChanged.InvokeAsync(value);
}
