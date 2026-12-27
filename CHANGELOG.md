# Changelog

## 0.1.0 — Unreleased

- Extracted the four-type main-thread disposal experiment into a standalone C# mod. It uses the game's managed assemblies and has no dependency on other mods.
- Restricted activation to an identified Windows x64 build. Decline activation when the private trial is loaded or either Harmony target already has an owner.
- Kept explicit disposal unchanged, cached classifications with weak keys and drained queued references at frame boundaries and root exit.
- Separated the headless playback example and policy tests from the mod. Omitted the private observers, automatic player, data capture and alternate experimental paths.
- Documented the [failure evidence](docs/technical-report.md), [reproduction](docs/reproduction.md) and [scope of validation](docs/experiment-results.md).
