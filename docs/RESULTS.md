# Results table (spec 4E)

Status key: **Proven** = verified by automated tests in this repository (Linux container and Windows CI).
**Simulated** = demonstrated only through the silent simulation adapter. **Untested** = needs a person on the
Windows PC or a qualified bench run; not claimed.

| Spec | Item | Status | Evidence |
| --- | --- | --- | --- |
| 4A | Silent startup at right / 1 kHz / 50, no marks | Proven (logic) / Untested (UI) | `DomainTests`, `WorkflowTests.Startup_and_navigation...`; manual check 1 |
| 4A | Ear chart orientation, log frequency, level downwards, axis labels | Untested (UI) | Headless render `docs/images/fixture-charts.png`; manual check 2 |
| 4A | Exact 11 presets, 5-step levels 0 to 120, no wrap | Proven | `DomainTests` |
| 4A | Chart click snaps to nearest preset and level | Proven (logic) / Untested (mouse) | `DomainTests.Chart_click...`; manual check 4 |
| 4B | One point per ear, correct marks | Simulated | `WorkflowTests.One_point_per_ear...` |
| 4B | Moving the target prevents stale saves | Simulated | `WorkflowTests.Moving_the_target...` |
| 4B | N draws unconnected arrow at simulated presented ceiling | Simulated | `WorkflowTests.N_draws...` |
| 4B | Blocked / untested are not no response | Simulated | `WorkflowTests.Blocked_or_untested...`, `Output_fault_is_not...` |
| 4B | Replace, undo, save and reopen | Simulated | `WorkflowTests.Replace_then_undo...`, `Save_and_reopen...` |
| 4B | Chart and structured export agree | Proven | `ChartAndExportTests.Synthetic_fixture_loads...` |
| 4C | Exact frequency (11 presets, 44.1 and 48 kHz) | Proven (digital) | `ToneGenerationTests.Frequency_is_exact_preset` |
| 4C | Relative 5 dB steps | Proven (digital) | `ToneGenerationTests.Relative_5_dB_steps...` |
| 4C | L/R routing and channel isolation | Proven (digital) | `ToneGenerationTests.Only_the_routed_channel...` |
| 4C | Repeatability, buffer-size independence | Proven (digital) | `ToneGenerationTests.Output_is_repeatable...` |
| 4C | No clipping, headroom guard | Proven (digital) | `ToneGenerationTests.No_sample_exceeds...`, `Generator_refuses...` |
| 4C | Click-free start/stop envelopes | Proven (digital) | `ToneGenerationTests.Start_and_stop...` |
| 4C | Press/hold/release, auto-repeat suppression | Proven (logic) / Untested (real keyboard) | `PresentationStateMachineTests`; manual checks 5, 6 |
| 4C | Fail-muted on lost focus | Proven (logic) / Untested (real window) | `Focus_loss_stops_immediately`; manual check 12 |
| 4C | Fail-muted on unsupported format, output loss, route change, restart/re-arm | Simulated | `Fault_mutes...`, `Unsupported_format...`, `Route_change...` |
| 4C | No "played" record if the adapter did not complete | Proven (logic) | `Above_ceiling_is_blocked...`, `Release_when_adapter...` |
| 3 | Bench mode off by default, cannot be armed, never emits sound | Proven (logic) | `Bench_stub_cannot_arm...` |
| 3 | Real audio route handling (WASAPI, device change, jack swap) | Untested | Not implemented in Phase 1 by decision |
| 4D | Off-ear bench electrical verification 125 to 8000 Hz | Untested | Requires qualified operator and instruments; not part of this delivery |
| 4E | Runnable Windows build | Untested on hardware | Built by CI on `windows-latest`; not yet run on the target PC |

No patient or volunteer testing is part of this delivery.
