using System.Runtime.InteropServices;

namespace StS2SpineStability;

// An allowlist, not a minimum version check. Re-test before extending it.
// Module IDs identify builds. They are not signatures or integrity checks.
internal static class Compatibility
{
    internal const string LegacyId = "GravityEmoteStabilityTrial";
    internal const string GameVersion = "v0.115.0";
    internal const string EngineVersion = "4.5.1-m.14 (custom_build)";
    private static readonly Guid Game = new("6672e056-6803-48b0-bd60-8036a84e7fbd");
    private static readonly Guid Bindings = new("1c378f45-9c05-4fec-af44-84a0fa6d44c0");
    private static readonly Guid Harmony = new("6b813929-656e-4f25-9e34-f25e7084505d");

    internal static bool Supported(bool windows, Architecture cpu, int dotnet,
        Guid game, Guid bindings, Guid harmony) =>
        windows && cpu == Architecture.X64 && dotnet == 9 &&
        game == Game && bindings == Bindings && harmony == Harmony;

    internal static bool MatchesRelease(string? game, string? engine) =>
        game == GameVersion && engine == EngineVersion;

    internal static bool LegacyPresent(IEnumerable<string> loadedIds) =>
        loadedIds.Contains(LegacyId, StringComparer.OrdinalIgnoreCase);

    internal static bool Target(string? name) =>
        name is "SpineTrackEntry" or "SpineEvent" or "SpineEventData" or "SpineAnimation";
}
