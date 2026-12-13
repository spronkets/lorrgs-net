namespace Lorrgs.WarcraftLogs.Models;

/// <summary>A ranked Mythic+ run: keystone level, affix ids, timer medal (gold, silver, bronze or none) and score.</summary>
public sealed record MythicPlusRun(int KeystoneLevel, IReadOnlyList<int> Affixes, string? Medal, double? Score);
