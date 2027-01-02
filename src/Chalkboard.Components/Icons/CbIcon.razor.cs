namespace Chalkboard.Components;

using System.Collections.Frozen;
using Microsoft.AspNetCore.Components;

public partial class CbIcon
{
    private static readonly FrozenSet<string> KnownIcons = new[]
    {
        "camera", "cloud", "bell", "dashboard", "calendar", "plug", "globe", "clock",
        "image", "layers", "check", "x", "trash", "send", "refresh", "external-link",
        "qr-code", "upload", "download", "edit", "sliders", "server", "menu", "sun", "moon",
        "logout", "plus", "alert", "info", "sparkles", "activity", "message-square", "hash",
        "shield-off", "box", "zap", "user", "settings", "chevron-down", "chevron-right"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    [Parameter] public string? Name { get; set; }
    [Parameter] public int Size { get; set; } = 16;

    protected string NormalizedName => Name?.Trim().ToLowerInvariant() ?? string.Empty;
    protected bool IsKnownIcon => !string.IsNullOrWhiteSpace(Name) && KnownIcons.Contains(Name.Trim());
}
