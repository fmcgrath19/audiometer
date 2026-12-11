# Run and test guide (Phase 1, simulation only)

Engineering prototype, not for patient use. No sound is produced by this build.
Do not connect a headset to a person.

## 1. Get the build

1. Open the repository on GitHub, go to **Actions**, open the latest successful **build** run.
2. Download the **AudiometerPrototype-win-x64** artefact and unzip it anywhere.
3. Run `AudiometerPrototype.exe`. No installation or .NET install is needed (self-contained).
   Windows SmartScreen may warn because the file is unsigned; choose *More info*, then *Run anyway*.

Sessions and CSV exports default to `Documents\AudiometerPrototype`.

## 2. Controls

| Action | Control |
| --- | --- |
| Activate an ear and pick the nearest preset/level | Click either chart |
| Frequency down / up (no wrap) | Left / Right arrow |
| Lower level by 5 (moves up the chart) | Up arrow |
| Raise level by 5 (moves down the chart) | Down arrow |
| Present (simulated, silent) | Hold Space; release to stop |
| Stop | Escape (also on loss of focus) |
| Commit threshold at the last valid presentation | S or *Threshold (S)* |
| No response at the presented ceiling | N or *No response (N)* |
| Testing stopped below the ceiling | *Mark incomplete* |
| Output blocked/unavailable at this target | *Mark unavailable* |
| Undo last commit | Ctrl+Z or *Undo* |
| Reserved, no function | M |
| Re-arm after a fault | *Re-arm output* |
| Rehearse faults | *Simulate fault...* menu |

Rules enforced by the software:

* Navigation never presents or commits anything.
* While Space is held the target is locked; auto-repeat never retriggers.
* S, N, *Mark incomplete* need a completed presentation at the current target. Any target move after
  the presentation (even moving back) means a new presentation is needed. One presentation supports one commit.
* N is accepted only if the presentation was at the simulated ceiling for that frequency.
  The simulated ceilings are synthetic and shown in the readout.
* Presenting above the simulated ceiling is blocked and recorded as never played.
* After a fault or route change nothing plays until *Re-arm output* is pressed and Space is pressed afresh.

## 3. Automated tests

On any machine with the .NET 8 SDK:

```
dotnet test tests/Audiometer.Tests
```

These cover spec 4A to 4C headlessly: presets and boundaries, the state machine (hold, release,
auto-repeat, Escape, focus loss, faults, route change, unsupported format, timeout, re-arm), the workflow
(stale guard, S/N/incomplete/unavailable, replace and undo, save and reopen) and the digital tone checks
(exact frequency at all 11 presets at 44.1 and 48 kHz, 5 dB steps, channel isolation, repeatability,
no clipping, click-free envelopes). They also check that the chart and CSV agree for the synthetic fixture.

To regenerate the fixture: set `AUDIOMETER_REGENERATE_FIXTURE` to the full path of the `fixtures` folder and run the tests.

## 4. Manual checks on the Windows PC (spec 4A and 4B)

Tick each item and note the Windows build and screen resolution. Record results in `docs/RESULTS.md`.

1. Start the app. Readout shows RIGHT EAR, 1000 Hz, level 50; indicator says SILENT; no marks on either chart.
2. RIGHT EAR chart is on the viewer's left, LEFT EAR on the right. Frequency is logarithmic, level increases downwards,
   axis reads "Prototype level (unverified)", -10 and -5 appear above 0, major lines every 10 to 120.
3. Arrow keys at 125 Hz / 8 kHz and at level 0 / 120 do not wrap.
4. Clicking each chart moves the target to the nearest preset and 5-step level, without creating a mark.
5. Hold Space: indicator shows PRESENTING (simulated, no audio). Arrow keys and chart clicks do nothing while held.
   Release: indicator returns to SILENT.
6. Hold Space for several seconds: keyboard auto-repeat must not create extra presentations (status shows one completion).
7. Present, then press S: a red open circle (right) or blue cross (left) appears. Repeat for the other ear.
8. Present, move the target, press S: refused with a "target has moved" message.
9. At 8 kHz go to the simulated ceiling shown in the readout, present, press N: an arrow appears at that level and is not joined.
10. At 125 Hz go above the ceiling (e.g. 75), present: status shows blocked. N is refused; *Mark unavailable* is accepted and draws nothing.
11. Commit a threshold, commit a different level at the same point (status says "replaced"), press Ctrl+Z: the previous mark returns.
12. While holding Space, Alt+Tab to another window: presentation stops (status AbortedFocusLost). Return and press Space afresh.
13. While holding Space, press Escape: stops; releasing and pressing again presents.
14. *Simulate fault... > Output lost* while holding Space: stops, indicator shows fault. Space does nothing until *Re-arm output*.
15. Save, *New session*, Open the saved file: the same marks return. Export CSV and compare it with the charts.
16. Open `fixtures/synthetic-session-001.audsession.json`: charts match `docs/images/fixture-charts.png`.
