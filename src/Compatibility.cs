using System.Runtime.InteropServices;

namespace StS2SpineStability;

// An allowlist, not a minimum version check. Re-test before extending it.
// Module IDs identify builds. They are not signatures or integrity checks.
internal static class Compatibility
{
    internal const string LegacyId = "GravityEmoteStabilityTrial";
    private const string EngineVersion = "4.5.1-m.14 (custom_build)";
    private static readonly Guid Public = new("a5742661-f95f-4ba1-8b21-18dedf86422b");
    private static readonly Guid Beta = new("6672e056-6803-48b0-bd60-8036a84e7fbd");
    private static readonly Guid LinuxPublic = new("63a41e98-0a81-4966-bbe9-1b12a5075de5");
    private static readonly Guid LinuxBeta = new("9f2b9c3e-ec54-4f55-9fe6-67693360b7b3");
    private static readonly Guid Bindings = new("1c378f45-9c05-4fec-af44-84a0fa6d44c0");
    private static readonly Guid Harmony = new("6b813929-656e-4f25-9e34-f25e7084505d");

    internal static string? Identify(bool windows, bool linux, Architecture cpu, int dotnet,
        Guid game, Guid bindings, Guid harmony)
    {
        if (windows == linux || cpu != Architecture.X64 || dotnet != 9 ||
            bindings != Bindings || harmony != Harmony) return null;
        if (linux)
        {
            if (game == LinuxPublic) return "v0.111.1";
            if (game == LinuxBeta) return "v0.115.0";
            return null;
        }
        if (game == Public) return "v0.111.1";
        if (game == Beta) return "v0.115.0";
        return null;
    }

    internal static bool MatchesRelease(string expected, string? game, string? engine) =>
        game == expected && engine == EngineVersion;

    internal static bool LegacyPresent(IEnumerable<string> loadedIds) =>
        loadedIds.Contains(LegacyId, StringComparer.OrdinalIgnoreCase);

    internal static bool Target(string? name) =>
        name is "SpineTrackEntry" or "SpineEvent" or "SpineEventData" or "SpineAnimation";
}
