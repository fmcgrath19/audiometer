# Design notes and interpretations

Where the specification left room for interpretation, these choices were made. Each is easy to change.

1. **Line joining.** Thresholds in the same ear are joined in frequency order with straight solid lines,
   including across frequencies that were simply not tested (conventional audiogram practice).
   The line is broken at any no-response, incomplete or unavailable point. Confirmed by Frank on 11 December 2026.
2. **Stale-target guard (S and N, and also incomplete/unavailable).** Any successful target move after a
   presentation invalidates it, even if the operator moves back. Each presentation supports one commit.
3. **Target lock while presenting.** Navigation is refused while Space is held, rather than accepted silently.
4. **No response.** Accepted only when the last valid presentation was exactly at the simulated ceiling for that
   frequency; the record keeps the presented level and ceiling. Below the ceiling the operator uses *Mark incomplete*.
5. **Simulated ceilings** (synthetic, not device data): 125 Hz 70, 250 Hz 90, 500 Hz 110, 750 Hz 115,
   1 to 3 kHz 120, 4 kHz 115, 6 kHz 100, 8 kHz 90.
6. **Unavailable.** Requires the last attempt at the current target to have been blocked or failed by the output.
   Escape and loss of focus are operator stops, not output failures, so they do not qualify.
7. **Focus loss.** Windows may not deliver the Space key-up after focus is lost, so the next non-repeat key-down
   counts as a fresh press; a still-held key arrives as auto-repeat and is ignored.
8. **Faults.** Route change, gain change, output loss, audio failure and unsupported format all require explicit
   re-arming. Escape, focus loss and the safety timeout only require a fresh press.
9. **Digital gain.** Shown as "n/a" in simulation. No mapping between the provisional level and dBFS is defined;
   a future bench profile will hold per-frequency electrical limits only.
10. **Tone generator.** 25 ms raised-cosine rise and fall, a hard ceiling of -1 dBFS peak, exact zero on the
    unrouted channel. It is tested digitally but not connected to any audio device in this build.
11. **NAudio/WASAPI.** Deliberately not referenced in Phase 1, so the shipped binary contains no audio output path.
    The `IOutputAdapter` seam and `BenchProfile`/`FormatNegotiation` checks are where the later bench adapter fits.
12. **No-response symbol.** Downward arrow, pointing down-left for the right ear and down-right for the left ear.
13. **Target pointer.** Dark grey open square with faint dashed crosshair lines on the active chart only, drawn
    underneath committed marks so it never tints them; the active chart also has a dark border and "ACTIVE" in its title.
14. **Chart orientation.** Levels are plotted negated on a normal axis (not an inverted axis), so -10 and 0 are at the
    top and 120 at the bottom on every renderer. Tested by `ChartOrientationTests`.
15. **Symbol key.** Shown under the charts in BSA style: O right and X left air conduction ("masked if required"),
    no-response arrow, unmasked bone conduction triangle, masked bone conduction [ right and ] left, bone conduction
    joined with broken lines. Bone conduction and masking symbols are a key only; those pathways are not active in
    Phase 1. *To confirm:* the BSA 2018 Figure 5 symbol shapes, which could not be read from the PDF text.
16. **N key feedback.** N is refused unless the presentation was at the simulated maximum for that frequency; the
    refusal is shown in bold red in the status bar and the readout states the maximum for the current frequency.
