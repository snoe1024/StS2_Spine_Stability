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
    // Both builds ship byte-identical GodotSharp, Harmony, engine and Spine binaries.
    private static readonly Guid Bindings = new("1c378f45-9c05-4fec-af44-84a0fa6d44c0");
    private static readonly Guid Harmony = new("6b813929-656e-4f25-9e34-f25e7084505d");

    internal static string? Identify(bool windows, Architecture cpu, int dotnet,
        Guid game, Guid bindings, Guid harmony)
    {
        if (!windows || cpu != Architecture.X64 || dotnet != 9 ||
            bindings != Bindings || harmony != Harmony) return null;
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
