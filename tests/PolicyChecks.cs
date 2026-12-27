using System.Runtime.InteropServices;
using StS2SpineStability;

int checks = 0;
void Check(bool value, string scenario)
{
    if (!value) throw new InvalidOperationException(scenario);
    checks++;
}

var beta = new Guid("6672e056-6803-48b0-bd60-8036a84e7fbd");
var bindings = new Guid("1c378f45-9c05-4fec-af44-84a0fa6d44c0");
var harmony = new Guid("6b813929-656e-4f25-9e34-f25e7084505d");
var main = new Guid("a5742661-f95f-4ba1-8b21-18dedf86422b");
const string engine = "4.5.1-m.14 (custom_build)";

var linuxMain = new Guid("63a41e98-0a81-4966-bbe9-1b12a5075de5");
var linuxBeta = new Guid("9f2b9c3e-ec54-4f55-9fe6-67693360b7b3");
foreach (var (windows, game, version, wrong) in new[] {
    (true, main, "v0.111.1", "v0.115.0"), (true, beta, "v0.115.0", "v0.111.1"),
    (false, linuxMain, "v0.111.1", "v0.115.0"), (false, linuxBeta, "v0.115.0", "v0.111.1") })
{
    var expected = Compatibility.Identify(windows, !windows, Architecture.X64, 9, game, bindings, harmony);
    Check(expected == version, "tested build " + version);
    Check(Compatibility.Identify(!windows, windows, Architecture.X64, 9, game, bindings, harmony) is null, "other OS");
    Check(Compatibility.Identify(false, false, Architecture.X64, 9, game, bindings, harmony) is null, "unknown OS");
    Check(Compatibility.Identify(true, true, Architecture.X64, 9, game, bindings, harmony) is null, "ambiguous OS");
    Check(Compatibility.Identify(windows, !windows, Architecture.Arm64, 9, game, bindings, harmony) is null, "other CPU");
    Check(Compatibility.Identify(windows, !windows, Architecture.X64, 10, game, bindings, harmony) is null, "other runtime");
    Check(Compatibility.Identify(windows, !windows, Architecture.X64, 9, Guid.Empty, bindings, harmony) is null, "other game");
    Check(Compatibility.Identify(windows, !windows, Architecture.X64, 9, game, Guid.Empty, harmony) is null, "other bindings");
    Check(Compatibility.Identify(windows, !windows, Architecture.X64, 9, game, bindings, Guid.Empty) is null, "other patcher");
    Check(Compatibility.MatchesRelease(expected!, version, engine), "tested release");
    foreach (var release in new[] { null, wrong, version[1..], "v0.114.0", "v0.115.1", version + "-beta" })
        Check(!Compatibility.MatchesRelease(expected!, release, engine), "other version " + release);
    foreach (var label in new[] { null, "", "4.5.1-m.14", "4.5.1-m.140 (custom_build)", "4.5.1-m.15 (custom_build)" })
        Check(!Compatibility.MatchesRelease(expected!, version, label), "other engine " + label);
}
Check(!Compatibility.LegacyPresent([]), "alone");
Check(!Compatibility.LegacyPresent(["AnotherMod", "Unrelated"]), "unrelated mod");
Check(Compatibility.LegacyPresent(["Unrelated", "gravityemotestabilitytrial"]), "trial after other mod");
Check(Compatibility.LegacyPresent(["GravityEmoteStabilityTrial", "Unrelated"]), "trial first");
foreach (var name in new[] { "SpineAnimation", "SpineEvent", "SpineEventData", "SpineTrackEntry" })
    Check(Compatibility.Target(name), "expected " + name);
foreach (var name in new[] { null, "SpineSlot", "SpineBone", "SpineSkin", "SpineAnimationState", "RefCounted", "SpineEventData2" })
    Check(!Compatibility.Target(name), "unexpected " + name);
Console.WriteLine($"Passed {checks} build, coexistence and type policy checks.");
