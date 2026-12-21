using Microsoft.AspNetCore.Components;

namespace Chalkboard.Components;

public sealed record CbTopicPreset(string Label, string Pattern);

public sealed record CbTopicHookOption(
    string Topic,
    string SourceModuleId,
    string Description,
    string SamplePayloadJson);

public partial class CbTopicFilterHelper : CbComponentBase
{
    [Parameter] public string Value { get; set; } = "*";
    [Parameter] public EventCallback<string> ValueChanged { get; set; }
    [Parameter] public IReadOnlyList<CbTopicPreset> Presets { get; set; } = [];
    [Parameter] public IReadOnlyList<CbTopicHookOption> Hooks { get; set; } = [];
    [Parameter] public string? InspectedTopic { get; set; }
    [Parameter] public EventCallback<string> InspectedTopicChanged { get; set; }
    [Parameter] public Func<string, string, bool>? PatternMatcher { get; set; }

    private List<string> CurrentPatterns => ParsePatterns(Value);

    private int MatchedCount => Hooks.Count(h => IsHookMatched(h.Topic));

    private bool IsHookMatched(string topic)
    {
        var patterns = CurrentPatterns;
        return patterns.Any(p => Matches(p, topic));
    }

    private bool Matches(string pattern, string topic)
    {
        if (PatternMatcher is not null)
        {
            return PatternMatcher(pattern, topic);
        }

        var p = pattern.Trim();
        var t = topic.Trim();
        if (string.IsNullOrEmpty(p) || string.IsNullOrEmpty(t))
        {
            return false;
        }

        if (p == "*" || string.Equals(p, t, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (p.EndsWith(".*", StringComparison.Ordinal) && p.IndexOf('*') == p.Length - 1)
        {
            var prefix = p[..^1];
            return t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && t.Length > prefix.Length;
        }

        if (p.StartsWith("*.", StringComparison.Ordinal) && p.LastIndexOf('*') == 0)
        {
            var suffix = p[1..];
            return t.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && t.Length > suffix.Length;
        }

        var pSegs = p.Split('.');
        var tSegs = t.Split('.');
        if (pSegs.Length != tSegs.Length)
        {
            return false;
        }

        for (var i = 0; i < pSegs.Length; i++)
        {
            if (pSegs[i] != "*" && !string.Equals(pSegs[i], tSegs[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private Task TogglePresetAsync(string preset)
    {
        var patterns = CurrentPatterns;
        if (preset == "*")
        {
            patterns = ["*"];
        }
        else
        {
            patterns.RemoveAll(p => p == "*");
            if (patterns.Any(p => string.Equals(p, preset, StringComparison.OrdinalIgnoreCase)))
            {
                patterns.RemoveAll(p => string.Equals(p, preset, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                patterns.Add(preset);
            }
        }

        return ValueChanged.InvokeAsync(string.Join(", ", patterns));
    }

    private async Task ToggleHookAsync(string topic, bool include)
    {
        var patterns = CurrentPatterns;
        if (include)
        {
            if (!patterns.Any(p => Matches(p, topic)))
            {
                patterns.Add(topic);
            }
        }
        else
        {
            var expanded = new List<string>();
            foreach (var p in patterns)
            {
                if (Matches(p, topic) && p.Contains('*'))
                {
                    foreach (var hook in Hooks.Where(h => Matches(p, h.Topic) && !string.Equals(h.Topic, topic, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (!expanded.Contains(hook.Topic, StringComparer.OrdinalIgnoreCase))
                        {
                            expanded.Add(hook.Topic);
                        }
                    }
                }
                else if (!string.Equals(p, topic, StringComparison.OrdinalIgnoreCase))
                {
                    expanded.Add(p);
                }
            }

            patterns = expanded;
        }

        await ValueChanged.InvokeAsync(string.Join(", ", patterns));
        await InspectAsync(topic);
    }

    private Task InspectAsync(string topic) => InspectedTopicChanged.InvokeAsync(topic);

    private static List<string> ParsePatterns(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw.Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
