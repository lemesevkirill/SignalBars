# SignalBars repository guidance

SignalBars is a small, deterministic .NET library for turning mono floating-point PCM into normalized, time-indexed bar activity. Keep the core independent of FFmpeg, files, graphics, playback, TLDR Radio, and external runtime dependencies.

## Working rules

- Inspect the repository and existing files before changing anything.
- Every production change must be planned in an iteration document under `docs/iterations/`.
- Use separate `PLAN` and `IMPLEMENT` task types. A PLAN records scope, decisions, exclusions, acceptance criteria, and verification. An IMPLEMENT changes files according to the approved plan and records implementation and verification results in that same document.
- Before choosing an iteration filename, inspect `docs/iterations/`, identify the current calendar date, and select the next available same-day sequence number according to its naming rule. Do not guess identifiers.
- Keep unrelated documentation synchronization out of behavioral work.
- The repository owner reviews the result; do not perform Git write operations.

The current bootstrap plan is `docs/iterations/SB_2026-08-06_01.md`.

