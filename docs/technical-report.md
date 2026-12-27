# Spine signal cleanup during CreatureAnimator playback

**For the Slay the Spire 2 engine and C# bindings teams · Windows x64 · v0.115.0 · 27 December 2026**

Can a temporary Spine wrapper disconnect from a live sprite on the .NET finalizer thread while animation playback changes the same owner's signal connections?

A two-sprite test using the shipped `CreatureAnimator` produced a native access violation during finalization. A smaller, separate C# example produced two errors for the same signal during playback. Both used the standard animation callbacks. Neither loaded gameplay mods or installed runtime patches. Both used a custom headless host and synthetic allocation pressure. We do not know the incidence in ordinary play.

[Reproduction protocol](reproduction.md) · [C# workload](../experiments/TwinPlayback.cs) · [Controls and limitations](experiment-results.md)

## A. Access violation on the finalizer thread

Two independent Ironclad sprites shared one skeleton resource. The host advanced both manually, six ticks apart in their trigger schedule. It allocated one 21,680-byte array per pair of updates. There was no extra event listener, no forced collection during playback and no connection-table inspection inside the loop.

An earlier test host recorded `0xC0000005` on the .NET finalizer thread. Its managed stack included `GC.RunFinalizers`, `GodotObject.Finalize` and `GodotObject.Dispose(Boolean)`. The game thread was already formatting the result. The minidump did not identify the signal owner, the first invalid write or how many ticks had completed. In particular, this stack cannot establish concurrent access at the instant of the fault.

### Locations for symbolication

Game release `5b7e59a8`, MegaDot `4.5.1-m.14 (custom_build)`, .NET 9. SHA-256 of `SlayTheSpire2.exe` is `8602c26bffd2937e3841835fd8360ef8e974624a543e05977229fd3d062be231`.

| Offset relative to SlayTheSpire2.exe | Inferred operation in A |
| --- | --- |
| `+0xA68987` | Lookup of a `Callable` in the map of `SignalData::Slot` entries, at the fault |
| `+0xA58102` | `Object::_disconnect` |
| `+0xA65631` | Object destruction |

The Windows error summary named `coreclr+0x2E9302`. The offsets above come from the exception dispatch stack. Please verify the labels against this build's symbols.

## B. What the reduced C# example actually reproduced

The [source file](../experiments/TwinPlayback.cs) has no mod initializer, runtime patches, connection-table probes or disposal intervention. The host supplies two manually updated sprites and checks stderr. For the longer Ironclad case the array size was 23,200 bytes and the limit was 120,000 ticks. There was still no additional animation listener.

Both errors concerned `_internal_spine_objects_invalidated`. The engine log grouped the following messages and managed stacks together.

| Report from the shipped engine | Managed context |
| --- | --- |
| Connection already present, `core/object/object.cpp:1538` | The main-thread animation advance routine |
| Attempt to remove a missing connection, `core/object/object.cpp:1621` | `GodotObject.Finalize` and `GC.RunFinalizers` |

The host detected stderr and deliberately stopped with exit code 7. **This was a controlled stop, not a second access violation.** The first message did not identify a sprite. These messages establish neither a common owner nor overlapping writes. The precise tick was not recorded. With the shorter A settings, the reduced example completed 36,000 ticks, 1,200 trigger requests and 61 Gen 0 collections without an error. The original fatal run and this reduced example are distinct.

## C. Additional evidence during teardown

In a separate earlier run, two AxeBot sprites used the longer schedule and a single extra listener per sprite that read animation event names. After 9,376 ticks and 538 events, the host detected a finalizer-side disconnect error and began shutdown early. During teardown, the main thread faulted at `SlayTheSpire2.exe+0xA79092` with `0xC0000005`. The full dump tied this failure and its preceding warning to the same sprite and signal. The table was already being cleared, so its counts were excluded. This is a different fault location from A. Early teardown may have influenced the outcome.

## Direct observation in a separate instrumented run

With **one** Ironclad, an observer matched finalizer-side removals to 29 temporary `SpineTrackEntry` arguments from 12 starts, 12 interruptions and 5 completions. The table previously had 29 registrations and two new registrations remained. After activity stopped and pending finalizers finished, the index and both list directions each contained **2** entries. Repeated reads of the stored count returned **3**.

That discrepancy was observable after quiescence. It was not recovered from the minidump in A. The measurement did not identify the first operation to break the invariant.

## Working explanation and checks

A short-lived managed wrapper may release the last native reference from the finalizer thread. Its destruction can disconnect a signal. If another thread changes registrations on the same owner concurrently, the index or count could become inconsistent. Earlier damage or a different lifetime error could also surface during an otherwise valid disconnect.

Separate trials moved selected automatic releases to the main thread. The expected change in registrations matched the measured change in 223 comparable intervals across five instrumented conditions. This intervention also changes timing and uses public `Dispose()` instead of finalizer cleanup. It is evidence for testing thread ownership in the bindings. It cannot demonstrate a lower crash rate or a complete fix.

### What would help upstream

1. Symbolicate A and C independently. Check which paths can drop the final native reference and which thread owns both sides of the connection.
2. In a symbolized build, trace registration, removal and owner destruction with owner identity and generation. Compare entries, index, list links and stored counts at rest. Look for the first operation that changes a consistent table into an inconsistent one.
3. Compare normal cleanup with a binding-level main-thread release policy that preserves finalization semantics, and separately with any proposed connection synchronization change. Check held references, teardown, frame cost and ordinary play.

### Related reports

[Esoteric Software, spine-runtimes #3230](https://github.com/EsotericSoftware/spine-runtimes/issues/3230) describes a similar Godot .NET failure with Spine calls and repeated forced collection. These Ironclad cases exercise the shipped animation callbacks without forcing GC inside the loop.

[Godot #106494 and its follow-up](https://github.com/godotengine/godot/issues/106494#issuecomment-5125168880) describe a related lifetime issue with ordinary signal sources and targets. The follow-up reports that in a 4.5.1 comparison, main-thread cleanup suppressed reproduction while a backport of [Godot PR #117511](https://github.com/godotengine/godot/pull/117511) alone did not. We have not established which changes MegaDot includes or whether these reports have a common cause.
