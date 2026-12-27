# StS2 Spine Stability

**Unofficial experiment for Slay the Spire 2 on Windows and Linux x64, v0.111.1 and v0.115.0 only.** Linux testing was limited to headless runs under WSL2. This is a reference implementation for engine and binding maintainers. It changes when a small set of managed wrappers release their native references. It cannot prevent every crash. There is no recommendation to install it for routine play.

[Technical report](docs/technical-report.md) · [Reproduction protocol](docs/reproduction.md) · [Measurements and limits](docs/experiment-results.md) · [Changes](CHANGELOG.md)

## What happened

In a headless test, two Ironclad sprites shared one skeleton resource. The shipped `CreatureAnimator` ran under synthetic allocation pressure. An access violation occurred during .NET finalization. A separate, reduced C# example reported a duplicate signal connection during playback and a missing connection during finalization. Neither test installed runtime patches or loaded gameplay mods.

In separate instrumented tests, the stored number of signal connections sometimes disagreed with the entries that could still be traversed after activity stopped. Concurrent updates are a plausible explanation. We have not located the first bad write or measured the frequency in an ordinary unmodded run.

The most relevant upstream report is [spine-runtimes #3230](https://github.com/EsotericSoftware/spine-runtimes/issues/3230). The [technical report](docs/technical-report.md) explains what the game-specific evidence adds and what we would like the engine team to check.

## What this mod does

1. It waits for a visible main menu and verifies the build and patch owners. It uses the copies of GodotSharp and Harmony supplied by the game. No additional mod, launcher or network connection is required.
2. A Harmony postfix on `Godot.NativeInterop.InteropUtils.UnmanagedGetManaged(nint)` classifies live, exact `Godot.RefCounted` wrappers on the game thread. A weak-key table remembers both matches and non-matches. The four native classes are `SpineTrackEntry`, `SpineEvent`, `SpineEventData` and `SpineAnimation`.
3. A prefix on `GodotObject.Dispose(bool)` intercepts only the `false` path off the game thread for recognized objects. A managed queue keeps each accepted wrapper alive. The producer makes no Godot calls. Explicit `Dispose()` and releases already on the main thread follow their original paths.
4. The main thread drains the queue during `ProcessFrame` and calls public `Dispose()`. On root exit it drains outstanding work and closes admission under the producer lock. The hooks remain inactive until process exit. There is no live unload.

The change moves a release and also changes its semantics from finalizer cleanup to public disposal. A delivered item means the wrapper's native handle cleared. Native destruction can occur later if other references exist.

## Compatibility and risks

On Windows and Linux x64, the supported releases are v0.111.1 (Steam build 26655341) and v0.115.0 (Steam build 27301894). Both use MegaDot `4.5.1-m.14 (custom_build)`, .NET 9 and the bundled Harmony 2.4.2.0. [Compatibility.cs](src/Compatibility.cs) pairs each game module ID with its own release string and checks the two shared library IDs, engine version, OS, architecture and runtime major version. The minimum version in the manifest does not enable intermediate builds. MVIDs identify managed builds and cannot establish native code integrity. An unexpected configuration leaves the hooks inactive. A game update could also change the loader before initialization runs.

- **Do not combine with `GravityEmoteStabilityTrial`.** This mod declines activation when the legacy ID is loaded, even if its own patch is dormant. An existing Harmony owner on either method also blocks installation. Another mod can still patch those methods later.
- **The methods are shared across the process.** Other mods using the same four wrapper types may see different lifetimes. Off-thread explicit disposal, other classes, unrecognized wrappers, startup before activation and releases after shutdown remain outside the intervention.
- **Deferral costs memory and main-thread time.** The queue has no fixed cap. A delayed frame can retain references and a backlog can stall the next frame. New wrappers cost more to classify than cached ones. The effects of reacquiring a queued wrapper, abnormal shutdown, long sessions and all possible mod combinations remain open.
- **Testing covers isolated processes, a short Windows single-player check and scripted Linux headless battles under WSL2.** Linux graphics and Steam integration remain untested. The playback example has no dependency on the mitigation. The mod's behavior in complete game sessions, multiplayer and overall crash-rate impact remain unverified. See [the results](docs/experiment-results.md).

## Build and check

Use the .NET 9 SDK and your own Windows or Linux installation of the supported game. Run these commands from the project root in PowerShell. Set `$game` to the directory containing the game executable and release_info.json.

```powershell
$game = Read-Host 'Game installation directory'
dotnet run --project tests/PolicyChecks.csproj -c Release
dotnet build StS2SpineStability.csproj -c Release "-p:GameDir=$game"
```

PowerShell 7 users can run `./tools/Inspect-Build.ps1 -GameDir $game` to read local build identifiers and native file hashes. This command does not add support for an untested build. The policy tests need only the SDK. The mod build reads `sts2.dll`, `GodotSharp.dll` and `0Harmony.dll` from `data_sts2_windows_x86_64` or `data_sts2_linuxbsd_x86_64`. No game DLL is copied to the output. Building does not install anything. The [separate playback library](experiments/TwinPlayback.cs) has no mod entry point and is excluded from the mod build.

## Trying a local build

Use a disposable test installation. Keep your usual mod setup separate.

1. Close the game. Make sure neither the old trial nor another copy of this mod is enabled.
2. Under the test installation's `mods` folder, create `StS2SpineStability`. Copy only `StS2SpineStability.dll` and `StS2SpineStability.json` from `bin/Release/net9.0/`. No PCK is needed.
3. Enable the mod in the game's mod manager, restart as required and let the main menu appear. Check the game log for `[StS2SpineStability] active (four Spine types, v0.115.0)`. On v0.111.1, the same line must end with `v0.111.1)`. A `disabled` message gives the reason for a refusal. If the active line is missing, do not count the session as protected.
4. After a clean exit check the `stopped` line. Expect `issued` to equal `delivered`, `stale=0`, `failed=0` and `idle=True`. A missing shutdown line is inconclusive. If counts disagree or gameplay changes, stop using the build and record the game version and sanitized summary.

To disable it, turn it off in the mod manager and restart the game. To remove it, close the game and remove only the two files you installed and their now-empty folder. The mod writes no save data or configuration.

## Upstream resolution and licensing

The goal is a fix in the game, bindings or engine. New builds stay disabled until explicitly reviewed. Once a verified upstream solution ships, keep that build and successors out of the allowlist, mark this experiment obsolete and archive the source and measurements.

The original mod source, example workload, policy tests and accompanying documentation are available under the [MIT License](LICENSE). Preserve the copyright and permission notices when reusing the code. This license covers only the contributors’ own work. The game, engine, assets and third-party dependencies are not distributed here.

This is an independent project with no affiliation with or endorsement by Mega Crit or Esoteric Software.
