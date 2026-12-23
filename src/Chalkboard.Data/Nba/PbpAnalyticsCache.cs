using System.Collections.Concurrent;
using Chalkboard.Core.Nba;

namespace Chalkboard.Data.Nba;

public sealed class PbpAnalyticsCache
{
    private readonly ConcurrentDictionary<string, (int PbpCount, LeagueSpatialSummaryDto Data)> _spatial =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, (int PbpCount, IReadOnlyDictionary<string, TeamQuarterDnaDto> Data)> _quarterDna =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, (int PbpCount, IReadOnlyDictionary<string, AssistWebDto> Data)> _assistWebs =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryGetSpatial(string season, int pbpCount, out LeagueSpatialSummaryDto? data)
    {
        if (_spatial.TryGetValue(season, out var entry) && entry.PbpCount == pbpCount)
        {
            data = entry.Data;
            return true;
        }

        data = null;
        return false;
    }

    public void SetSpatial(string season, int pbpCount, LeagueSpatialSummaryDto data)
    {
        _spatial[season] = (pbpCount, data);
    }

    public bool TryGetQuarterDna(
        string season,
        int pbpCount,
        out IReadOnlyDictionary<string, TeamQuarterDnaDto>? data)
    {
        if (_quarterDna.TryGetValue(season, out var entry) && entry.PbpCount == pbpCount)
        {
            data = entry.Data;
            return true;
        }

        data = null;
        return false;
    }

    public void SetQuarterDna(
        string season,
        int pbpCount,
        IReadOnlyDictionary<string, TeamQuarterDnaDto> data)
    {
        _quarterDna[season] = (pbpCount, data);
    }

    public bool TryGetSeasonAssistWebs(
        string season,
        int pbpCount,
        out IReadOnlyDictionary<string, AssistWebDto>? data)
    {
        if (_assistWebs.TryGetValue(season, out var entry) && entry.PbpCount == pbpCount)
        {
            data = entry.Data;
            return true;
        }

        data = null;
        return false;
    }

    public void SetSeasonAssistWebs(
        string season,
        int pbpCount,
        IReadOnlyDictionary<string, AssistWebDto> data)
    {
        _assistWebs[season] = (pbpCount, data);
    }
}
