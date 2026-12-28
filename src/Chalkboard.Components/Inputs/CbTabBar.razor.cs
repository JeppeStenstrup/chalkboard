namespace Chalkboard.Components;

using Microsoft.AspNetCore.Components;

public sealed record CbTabItem(string Key, string Label, string? Meta = null);

public partial class CbTabBar
{
    [Parameter, EditorRequired] public IReadOnlyList<CbTabItem> Items { get; set; } = [];
    [Parameter] public string ActiveKey { get; set; } = string.Empty;
    [Parameter] public EventCallback<string> ActiveKeyChanged { get; set; }
    [Parameter] public string AriaLabel { get; set; } = "Sections";

    private Task SelectAsync(string key) =>
        string.Equals(ActiveKey, key, StringComparison.OrdinalIgnoreCase)
            ? Task.CompletedTask
            : ActiveKeyChanged.InvokeAsync(key);
}
