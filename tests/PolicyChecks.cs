using System.Runtime.InteropServices;
using StS2SpineStability;

int checks = 0;
void Check(bool value, string scenario)
{
    if (!value) throw new InvalidOperationException(scenario);
    checks++;
}

var game = new Guid("6672e056-6803-48b0-bd60-8036a84e7fbd");
var bindings = new Guid("1c378f45-9c05-4fec-af44-84a0fa6d44c0");
var harmony = new Guid("6b813929-656e-4f25-9e34-f25e7084505d");
const string version = "v0.115.0";
const string engine = "4.5.1-m.14 (custom_build)";

Check(Compatibility.Supported(true, Architecture.X64, 9, game, bindings, harmony), "tested build");
Check(!Compatibility.Supported(false, Architecture.X64, 9, game, bindings, harmony), "other OS");
Check(!Compatibility.Supported(true, Architecture.Arm64, 9, game, bindings, harmony), "other CPU");
Check(!Compatibility.Supported(true, Architecture.X64, 10, game, bindings, harmony), "other runtime");
Check(!Compatibility.Supported(true, Architecture.X64, 9, Guid.Empty, bindings, harmony), "other game");
Check(!Compatibility.Supported(true, Architecture.X64, 9, game, Guid.Empty, harmony), "other bindings");
Check(!Compatibility.Supported(true, Architecture.X64, 9, game, bindings, Guid.Empty), "other patcher");
Check(Compatibility.MatchesRelease(version, engine), "tested release");
foreach (var release in new[] { null, "0.115.0", "v0.114.0", "v0.115.1", "v0.115.0-beta" })
    Check(!Compatibility.MatchesRelease(release, engine), "other version " + release);
foreach (var label in new[] { null, "", "4.5.1-m.14", "4.5.1-m.140 (custom_build)", "4.5.1-m.15 (custom_build)" })
    Check(!Compatibility.MatchesRelease(version, label), "other engine " + label);
Check(!Compatibility.LegacyPresent([]), "alone");
Check(!Compatibility.LegacyPresent(["AnotherMod", "Unrelated"]), "unrelated mod");
Check(Compatibility.LegacyPresent(["Unrelated", "gravityemotestabilitytrial"]), "trial after other mod");
Check(Compatibility.LegacyPresent(["GravityEmoteStabilityTrial", "Unrelated"]), "trial first");
foreach (var name in new[] { "SpineAnimation", "SpineEvent", "SpineEventData", "SpineTrackEntry" })
    Check(Compatibility.Target(name), "expected " + name);
foreach (var name in new[] { null, "SpineSlot", "SpineBone", "SpineSkin", "SpineAnimationState", "RefCounted", "SpineEventData2" })
    Check(!Compatibility.Target(name), "unexpected " + name);
Console.WriteLine($"Passed {checks} build, coexistence and type policy checks.");
