# Experimental results

**Sections 1–2 cover Windows x64 v0.115.0 on 27 December 2026. Section 3 compares two Windows builds. Section 4 covers Linux compatibility.**

[Fault evidence](technical-report.md) · [Inputs for cases A, B and C](reproduction.md) · [Implementation](../src/ReleaseQueue.cs)

## 1. Animation playback

The earlier isolated host could run multiple comparisons. For the three observations below it used the standard animation callbacks, no gameplay mods and no runtime patches. The reduced source example removes the alternate execution paths. It tests the same input schedule in another host. Separate instruments were used to examine counts or change release timing.

| Case | Earlier isolated observation | Reduced example, without the intervention |
| --- | --- | --- |
| A · Ironclad | Finalizer-side access violation. The result was incomplete. | 36,000 ticks, 1,200 triggers and 61 Gen 0 collections. No new engine error. |
| B · Ironclad, extended | The host detected a missing-connection error after 116,672 ticks and stopped. | An already-connected error during animation advance and a missing-connection error during finalization. The host deliberately stopped with code 7. No completed tick count. |
| C · AxeBot, event names | After 9,376 ticks and 538 events, an error triggered early shutdown. A main-thread access violation followed. | Only the short check ran for this case. The long series stopped at the first error in B. |

Each reduced scenario also completed a 240-tick, eight-trigger smoke check. Only C read event names (14 in that short run). Neither Ironclad case added a listener. In the earlier host, three additional regular Ironclad runs with the 21,680-byte allocation and no extra listener completed 36,000, 120,000 and 36,000 ticks respectively. A different 120,000-tick run included additional event subscriptions and is excluded from that group. An absence of errors in a particular run does not exclude a timing-sensitive fault.

### Main-thread release controls

The earlier test host drained a queue before each pair of updates and after collection passes. Each row is a separate control run with the same model, schedule and allocation as its corresponding observation. The release policy can change GC timing and code paths.

| Case | Ticks completed | Gen 0 collections | Deferred requests delivered | Stale / failed / pending |
| --- | ---: | ---: | ---: | ---: |
| A | 36,000 | 61 | 3,600 / 3,600 | 0 / 0 / 0 |
| B | 120,000 | 219 | 11,998 / 11,998 | 0 / 0 / 0 |
| C | 120,000 | 221 | 32,466 / 32,466 | 0 / 0 / 0 |

All three had empty stderr. The implementation recognized `SpineTrackEntry`, `SpineEvent`, `SpineEventData` and `SpineAnimation`. It deferred automatic off-thread cleanup of those objects and called public `Dispose()` later. It left explicit calls alone.

### Independent checks

- A separate control skipped typed argument conversion on start, interrupt and completion. It finished 36,000 ticks for A. With another event consumer, a disconnect error still occurred on shared data in another run. This conversion change is not part of the intervention.
- In a separate instrumented single-Ironclad run, after activity stopped the stored count was 3 while the index and both list directions each showed 2. The [technical report](technical-report.md) describes the accounting.
- Across five instrumented four-type conditions of 24,000 ticks each, 17,573 automatic releases moved to the main thread. The change in registrations matched the expected change in all 223 comparable intervals. No inference is made about inaccessible tables, the first invalid write or overall crash rates.

## 2. Independent source candidate 0.1.0

The candidate uses build and conflict checks with no private diagnostic hooks. It has not been tested in a complete game session or in multiplayer. The following tests used isolated copies of the shipped engine, a private host and local licensed dependencies.

### Compatibility and lifetime

- Release builds of the mod, the separate playback library and the policy tests completed without warnings or errors. The [policy suite](../tests/PolicyChecks.cs) passed 33 checks covering platform, version, module identities, legacy detection and class selection.
- A private fixture used the game's manifest parser and initializer on the candidate with no legacy or diagnostic DLL present. The fixture used a substitute menu scene. It registered no hooks until the menu was shown, then exactly two, including after duplicate initialization and reopening the menu. The real `ProcessFrame` processed 19 items. Root exit drained the remaining 13. A simulated loaded legacy ID prevented activation. An inactive legacy entry did not.
- In separate fixtures the legacy installer and the candidate refused to patch over one another in either order. An existing Harmony owner on either method was left intact. An unrecognized release label and a missing visible menu each left zero active hooks. This does not cover late patches, every Harmony version or all other mods.
- Twelve explicit disposals and nine unrelated references produced no deferrals. A held animation kept its identity and value across three batches of seven. With 12 further requests queued, the owner nodes were freed before the final drain. All 33 were handled without a duplicate or recorded failure.

### Animation workloads

| Candidate workload | Ticks | Triggers | Gen 0 during loop | Delivered / issued after settling |
| --- | ---: | ---: | ---: | ---: |
| Synchronous two-sprite playback | 36,000 | 1,200 | 61 | 3,612 / 3,612 |
| Same, plus typed event reads | 36,000 | 1,200 | 62 | 10,546 / 10,546 |
| One tick per engine frame | 12,000 | 400 | 21 | 1,701 / 1,701 |
| One tick per engine frame, plus typed event reads | 12,000 | 400 | 21 | 4,046 / 4,046 |

The first two runs used a development loop with an extra queue drain before each pair and after each collection pass. The separate [reproduction example](../experiments/TwinPlayback.cs) omits that intervention. The additional listener read the names of 2,315 events. The next two runs used the actual frame subscription, a substitute menu, two sprites and an extra pair of automatic and explicit animation lookups every 24 frames. A held animation remained usable. The additional listener read 780 events. These were headless frames at a fixed simulated step, not rendered frames or live Steam play.

The four runs recorded no stale items, disposal failures or pending work on clean shutdown. The playback-only checks in section 1 have different instrumentation and no intervention. The runs are not a controlled estimate of change in crash frequency.

### Cost of classification and deferred work

Separate headless processes ran the unpatched path, an earlier version and the candidate in varying order. Each condition used three processes, two warm-up rounds per process and nine measured rounds per process. Cells show medians over 27 rounds, with current-thread managed allocations per operation. Each round reused a reference 50,000 times or performed 5,000 fresh lookups. The lookup benchmark issued no deferred releases.

| Operation | No hooks | Earlier version | Candidate |
| --- | ---: | ---: | ---: |
| Reuse a `RefCounted` | 40.59 ns / 0 B | 41.88 ns / 0 B | 42.06 ns / 0 B |
| Reuse `SpineAnimationState` | 41.31 ns / 0 B | 41.63 ns / 0 B | 42.44 ns / 0 B |
| Fresh `HasAnimation("idle_loop")` | 3.791 µs / 856 B | 4.655 µs / 1,056 B | 5.338 µs / 1,056 B |

Fresh lookups incurred a median **200 additional managed bytes**. Timing ranges overlapped. The unpatched and candidate lookup rounds ranged from 3.31–8.09 and 3.64–7.07 µs per operation respectively. Each condition observed nine Gen 0 collections in measured lookup rounds. These figures do not predict game FPS or GC pause duration.

In a separate synthetic queue test with forced settling, 30 measured batches per size were pooled across three processes after two warm-ups per size and process. The memory values are approximate managed heap differences from `GC.GetTotalMemory(false)` sampled after settling. They include the surrounding workload.

| Pending items | Median heap change while queued | Median drain | 95th percentile drain | Median delta after drain and GC |
| ---: | ---: | ---: | ---: | ---: |
| 188 | +11,328 B | 105.9 µs | 127.3 µs | 0 B |
| 512 | +45,024 B | 269.9 µs | 401.7 µs | 0 B |

The queue retains strong references until a frame runs. There is no hard bound on a stalled frame. A median return to the previous managed heap level does not rule out leaks or pauses. Native allocations, peak working set, graphics costs, long-session trends and real-time frame percentiles remain unmeasured.

## 3. Windows compatibility in 0.1.1

28 December 2026. The Windows x64 builds of v0.111.1 and v0.115.0 had different game assemblies and byte-identical engine executables, Spine libraries, GodotSharp and Harmony assemblies. Compiling the candidate separately against each set of game references produced identical DLLs. Both use .NET 9 and MegaDot 4.5.1-m.14. The candidate checks the game release label against the specific assembly ID before installing any patches.

Each row used two Ironclad sprites, a substitute menu, actual frame and tree-exit callbacks, 12,000 frames and 400 animation triggers in an isolated headless process. Each run also checked a retained animation and explicit disposals. The event variant read names from additional typed callbacks.

| Game | Extra event reads | Deferred requests | Delivered | Stale / failed / pending |
| --- | ---: | ---: | ---: | --- |
| v0.111.1 | 0 | 2,405 | 2,405 | 0 / 0 / 0 |
| v0.111.1 | 781 | 4,739 | 4,739 | 0 / 0 / 0 |
| v0.115.0 | 0 | 1,703 | 1,703 | 0 / 0 / 0 |
| v0.115.0 | 781 | 4,049 | 4,049 | 0 / 0 / 0 |

These four runs used the final local binary (SHA-256 43D3D3134C62A52D30FB9FE304270B2F45589FCFAAD508EA6BD99190F7D9B1AD). There were no Godot errors or stderr output. Collection timing affects request counts. These counts do not measure failure frequency. The 53 policy assertions also cover unsupported environments. Separate process checks covered switched version labels, activation before the menu, registration conflicts, a legacy ID, explicit disposal and draining 31 requests during frames plus 11 at shutdown on each build. The private predecessor itself declined v0.111.1, so the case with a fully active predecessor ran only on v0.115.0.

An early fixture omitted the mod from its test host dependency list and failed to load it. That run provided no mitigation evidence. The table uses the corrected fixture only. The test does not establish that the original fault occurs on v0.111.1, or that full gameplay, multiplayer, other operating systems or future builds are safe.

### Windows single-player smoke test

On v0.111.1, the candidate ran alongside a client-side physics mod in a modded Steam client. A test driver played 35 cards, including 11 powers, across four encounters. It ended three fights early to exercise reward and map transitions. All 1,117 deferred requests were delivered with no stale, failed or pending requests at shutdown.

A separate copy repeated the same actions without both mods. Both sessions logged resource cleanup errors at exit (408 resources still in use in each) and errors from other mods. The engine reported four invalid task IDs in the first session and one in the second. No error stack named either mod. One comparison with two mods removed together cannot isolate either mod's effect on error frequency.

## 4. Linux x64 compatibility in 0.1.2

Linux validation was limited to headless runs under WSL2 (Ubuntu 24.04). The Linux game assemblies have different module IDs from their Windows counterparts. The same mod DLL built against all four sets of references. The release queue and its four target types are unchanged.

The [source for the release DLL](https://github.com/snoe1024/StS2_Spine_Stability/commit/ef0b87e1b3404b2d51000a51e4f4217e16e78b11) (SHA-256 530166256FC5B910C7AE855CFD714CEC2D0BC3AB55CD806D856ECE91E20DB799) processed all queued items in the following 12,000-frame playback checks. Each process ran two sprites and additional animation callbacks. The last column adds a separate pose reader. Counts are workload observations, not performance benchmarks.

| Game build | Windows x64 | Linux x64 | Linux with pose reader |
| --- | ---: | ---: | ---: |
| v0.111.1 | 4,720 | 4,746 | 4,766 |
| v0.115.0 | 4,077 | 3,986 | 4,049 |

Earlier Linux candidates also ran scripted single-player battles with Steam disabled. Some battles were shortened to exercise rewards and room changes. Headless startup logs included intermittent rendering and task errors, some of which also occurred without mods. The tests do not establish native desktop rendering compatibility, Steam integration, multiplayer stability or a reduction in crash rates.
