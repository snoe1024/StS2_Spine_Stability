# Changelog

## 0.1.2 — 2026-12-28

- Added Linux x64 support for the default v0.111.1 and public beta v0.115.0 builds. Linux testing was limited to headless runs under WSL2.
- Extended build inspection and compatibility checks to distinguish Windows and Linux assemblies. The release queue and its four target types are unchanged.

## 0.1.1 — 2026-12-28

- Added the Windows x64 v0.111.1 build and retained v0.115.0. The game ID must match its own release string.
- Read the version and loaded mod IDs through APIs available in both builds. The release queue and its four target types are unchanged.
- Added build inspection and cross-version refusal tests. See [the compatibility checks](docs/experiment-results.md#3-windows-compatibility-in-011).

## 0.1.0

- Extracted the four-type main-thread disposal experiment into a standalone C# mod. It uses the game's managed assemblies and has no dependency on other mods.
- Restricted activation to an identified Windows x64 build. Decline activation when the private trial is loaded or either Harmony target already has an owner.
- Kept explicit disposal unchanged, cached classifications with weak keys and drained queued references at frame boundaries and root exit.
- Separated the headless playback example and policy tests from the mod. Omitted the private observers, automatic player, data capture and alternate experimental paths.
- Documented the [failure evidence](docs/technical-report.md), [reproduction](docs/reproduction.md) and [scope of validation](docs/experiment-results.md).
