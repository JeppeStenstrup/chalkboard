namespace Chalkboard.Core.Playbook;

public sealed record SynergyPlayTypeInfo(
    string Key,
    string DisplayName,
    string Description);

public static class SynergyPlayTypeCatalog
{
    private static readonly Dictionary<string, SynergyPlayTypeInfo> ByKey =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["PRBallHandler"] = new("PRBallHandler", "Pick & Roll Ball Handler", "Possessions finished by the ball handler coming off a ball screen."),
            ["PRRollMan"] = new("PRRollMan", "Pick & Roll Roll Man", "Possessions finished by the screener rolling to the rim or popping out."),
            ["Handoff"] = new("Handoff", "Hand-Offs (DHO)", "Dribble hand-offs and Zoom/Chicago actions into downhill drives or pull-ups."),
            ["OffScreen"] = new("OffScreen", "Off-Screen", "Shooters coming off pindowns, staggers, floppy, or elevator screens."),
            ["Spotup"] = new("Spotup", "Spot-Ups", "Catch-and-shoot or attack-closeout possessions created by drive-and-kick spacing."),
            ["Cut"] = new("Cut", "Cuts", "Off-ball basket cuts, backdoors, and split cuts triggered by post/elbow touches."),
            ["Isolation"] = new("Isolation", "Isolation", "One-on-one creation against a switched or isolated defender."),
            ["Postup"] = new("Postup", "Post-Ups", "Interior post touches used to score or trigger split-cut actions."),
            ["Transition"] = new("Transition", "Transition", "Early-offense possessions before the half-court defense is set.")
        };

    public static SynergyPlayTypeInfo Describe(string playTypeKey) =>
        ByKey.TryGetValue(playTypeKey, out var info)
            ? info
            : new SynergyPlayTypeInfo(playTypeKey, playTypeKey, "Synergy offensive play-type category.");
}
