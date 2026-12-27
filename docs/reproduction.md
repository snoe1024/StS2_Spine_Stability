# Reproduction protocol for the engine team

Start with **two Ironclad sprites**. The [C# workload](../experiments/TwinPlayback.cs) calls the game's animation API directly. It can be compiled into a private developer host without installing any mod or referencing the mitigation. It does not start the game or open a lobby. An engine exception can terminate the test, so use a disposable headless process, keep saves and online services out of it and stop at the first error.

[What was observed](technical-report.md) · [Controls](experiment-results.md)

## Host and inputs

Use the [identified Windows build](technical-report.md) and matching licensed game assemblies, Spine runtime, skeleton and atlas from your own local installation. These files are omitted. The original headless host supplied tiny placeholder textures for the atlas pages.

1. Run on the game thread with the headless display driver. Disable rendering and automatic updates. No Steam, network, mods, runtime patches or connection-table probes are needed.
2. Load the selected skeleton once. Add two distinct `SpineSprite` nodes to the scene, assign the same `skeleton_data_res` and set each `update_mode` to manual (`2` on this build). Retain the scene, both sprites, the shared data and textures until the result is recorded.
3. Compile [TwinPlayback.cs](../experiments/TwinPlayback.cs) directly into a private test project referencing `GodotSharp` and `sts2`. Alternatively, build the separate library from the root using the .NET 9 SDK and PowerShell.

```powershell
$game = Read-Host 'Game installation directory'
dotnet build experiments/TwinPlayback.csproj -c Release "-p:GameDir=$game"
```

The output is `experiments/bin/Release/net9.0/TwinPlayback.dll`. It has no mod initializer. The host supplies `HasNewEngineError`, a predicate that returns true if new engine stderr has appeared since the test began. The workload throws when that happens. Keep the first error and stop the run. A deliberate stop must be counted separately from a native exception.

## Calling the example

Use fresh nodes and one call per process. Start with the default 240-tick smoke check. It should issue eight trigger requests. The short run may not collect anything during playback.

```csharp
using SpinePlaybackExperiment;

// In the host, with the two prepared Ironclad nodes.
var result = TwinPlayback.Run(first, second, HasNewEngineError);
```

For an extended run, replace the call with **one** of the following settings. The enum selects the schedule and optional listener. The host must supply the indicated **model**.

| Case | Model, two sprites | Scenario in `TwinPlayback.Case` | `limit` | Bytes per pair | Added listener |
| --- | --- | --- | ---: | ---: | --- |
| A | Ironclad | `Ironclad` | 36,000 | 21,680 | None |
| B | Ironclad | `IroncladExtended` | 120,000 | 23,200 | None |
| C | AxeBot | `AxeBotWithEventNames` | 120,000 | 23,200 | Event names only |

Case B is the one that produced both connection errors in the reduced example.

```csharp
var result = TwinPlayback.Run(first, second, HasNewEngineError,
    limit: 120_000, scenario: TwinPlayback.Case.IroncladExtended);
```

## Exact schedule

- Each node uses a `MegaSprite` and the shipped `CreatureAnimator` with its typed start, interrupt and completion callbacks. Start with looping `idle_loop`. Any-state `Attack` selects `attack` and `Hit` selects `hurt`. Both return to idle. `Idle` selects the original looping state. Only C connects an additional event-name reader before creating each animator.
- Before and after a successful loop, run three passes of `GC.Collect()` followed by `GC.WaitForPendingFinalizers()`. At each quiet boundary call `HasConnections("_internal_spine_objects_invalidated")` on both sprites. This Boolean cannot validate a count or index.
- For zero-based tick `n`, check stderr every 32 ticks. Process the first sprite at `n`, then the second at `n - 6`. Use the C# remainder modulo 240. Apply a trigger if scheduled, then call `update_skeleton(1.0 / 60.0)` once per sprite even on ticks with no trigger.

| Remainder | 12 | 52 | 90 | 132 | Other |
| --- | --- | --- | --- | --- | --- |
| Trigger | Attack | Hit | Idle | Attack | None |

- Allocate one managed byte array of the selected payload size **after both updates**, once per pair. Use no frame pacing. Do not force GC or wait for finalizers inside the loop. Record the Gen 0 collection count difference for playback only.
- A full A run issues 1,200 triggers. Full B or C runs issue 4,000. The initial animation phase and GC timing can vary. Record output before releasing the scene. The original A exception occurred while output was being prepared. A missing result does not establish a completed loop.

## Interpreting a run

Preserve the first diagnostic, the original exception context and the thread. Keep any dump private. Separate a controlled stop, a fault during playback or finalization, and a fault during teardown. The original and reduced test hosts are different programs. Only the **earlier** A and C cases in this report produced native access violations. The reduced example produced the **B** engine errors, without a native crash.

For a separate instrumented comparison, sample registration counts and both traversal directions only after quiescence. Exclude partially cleared or unavailable tables. Run any disposal policy or argument-conversion change as a separate control. Installing a frame-driven queue around a synchronous loop is not a valid control on its own because normal frame callbacks cannot run while the loop occupies the main thread.
