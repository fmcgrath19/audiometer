# Audiometer: Phase 1 engineering prototype

**Engineering prototype, not for patient use.** This build implements Phase 1 of
*Audiometer AI Build Specification v0.1* (10 December 2026) and nothing more.

* Windows 11 x64, WPF, .NET 8 LTS, ScottPlot 5.
* **Simulation only.** The app starts and stays in the "Simulation, no audio" mode. It contains no
  audio output code: the bench-mode adapter is a stub that cannot be armed and never produces sound.
* Synthetic data only. Levels use a provisional scale labelled "Prototype level (unverified)";
  this is not dB HL or dB SPL, and no conversion to dBFS, SPL or HL is defined.

![Charts rendered from the synthetic fixture](docs/images/fixture-charts.png)

## Documents

| Document | Purpose |
| --- | --- |
| [docs/RUN_AND_TEST.md](docs/RUN_AND_TEST.md) | How to run the app, run the tests and do the manual Windows checks |
| [docs/RESULTS.md](docs/RESULTS.md) | Acceptance results table: proven, simulated and untested items |
| [docs/DESIGN_NOTES.md](docs/DESIGN_NOTES.md) | Interpretations of the spec and open questions |
| [fixtures/](fixtures) | Synthetic session (JSON) and its structured CSV export |

## Layout

Each concern from spec section 3 is a separate project:

| Project | Responsibility |
| --- | --- |
| `Audiometer.Domain` | Exact frequency presets, provisional level scale, target navigation, result and presentation records |
| `Audiometer.ToneGeneration` | Deterministic phase-accumulator sine, raised-cosine start/stop envelopes, single-channel routing, headroom guard |
| `Audiometer.Presentation` | Hold-to-present state machine and operator workflow (stale-target guard, S/N, incomplete, unavailable, undo) |
| `Audiometer.Output` | Isolated output seam: simulation adapter (default), bench stub (never armable), bench profile validation |
| `Audiometer.Storage` | One session per JSON file, undo history, structured CSV export |
| `Audiometer.Charting` | Audiogram chart model and ScottPlot rendering |
| `Audiometer.App` | WPF shell: keyboard/mouse mapping and redraw only |
| `tests/Audiometer.Tests` | Headless xUnit tests (no WPF, no audio device) |

## Build

```
dotnet test tests/Audiometer.Tests
dotnet publish src/Audiometer.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

GitHub Actions (`.github/workflows/build.yml`) builds and tests on `windows-latest` and uploads a
self-contained `AudiometerPrototype-win-x64` artefact.
