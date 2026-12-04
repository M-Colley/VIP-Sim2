# VIP-Sim 2.2.1

Experience your own design through impaired vision. VIP-Sim overlays a live simulation of
vision impairments on any application already running on your desktop, while you keep
using that application normally.

This release fixes three symptoms that drew the wrong thing in 2.2.0. Nystagmus ran at the
wrong timing by default. Teichopsia and scintillating floaters flickered at the display's
frame rate. Floaters and the teichopsia aura were stretched on wide screens. All three
look different from 2.2.0. If you compare screenshots or study material made with 2.2.0
against 2.2.1, read *What looks different* first.

## Downloads

| File | Platform |
|---|---|
| `VIP-Sim-Windows-x64.zip` | Windows 10 / 11, 64-bit |
| `VIP-Sim-macOS-universal.zip` | macOS 12+, Apple silicon and Intel |
| `VIP-Sim-Linux-x64.tar.gz` | Linux, Wayland with layer-shell (not GNOME) |

`SHA256SUMS.txt` lists the checksums. Each archive has an SPDX software bill of materials
next to it (`*.spdx.json`). Each archive contains the application, a `READ-ME-FIRST.md`
with the first-launch steps for that platform, the licence, third-party notices and the
changelog.

These builds were made with **Unity 6000.6.7f1**, as were 2.1.0 and 2.2.0. The project is
pinned to 6000.5.8f1, which is not installed on the build machine.

## What looks different

**Nystagmus runs at the cited timing by default.** The foveation, rise and exponent
settings run as `1 - x`, `1 - x` and `4 - x`. In 2.2.0 their defaults were the cited values
themselves (0.12, 0.13 and 1.75), which ran as a 0.88 s foveation period and a 0.87 s rise
with exponent 2.25: a 1.75 s cycle. The defaults are now 0.88, 0.87 and 2.25. They run as
a 0.12 s foveation period and a 0.13 s rise with exponent 1.75: a 0.25 s cycle, seven
times faster than in 2.2.0.

**Teichopsia and scintillating floaters flicker at a fixed rate.** In 2.2.0 their noise was
redrawn on every rendered frame: 60 times a second on a 60 Hz display and 144 times on a
144 Hz display, where it fused into a grey veil. The teichopsia aura now changes 17.8
times a second on every display. That is the mean scintillation rate of migraine aura
measured by Crotogino, Feindel and Wilkinson (2001,
[doi:10.1046/j.1526-4610.2001.111006040.x](https://doi.org/10.1046/j.1526-4610.2001.111006040.x)).
Scintillating floaters change 10 times a second at Speed 1. Speed scales that rate, and
Speed 0 holds the sparkle still. No measured rate exists for the floater sparkle, so
10 Hz is a design value.

**Floaters and the teichopsia aura keep their shape on wide screens.** Both were drawn
from square textures stretched over the frame. On a 16:9 screen each floater, the region
the floaters gather in, and the aura's ring were 1.78 times wider than tall. They are now
round. Floater size stays a fraction of the frame height, so each floater covers less of
a wide frame than in 2.2.0. The aura's ring keeps its height and loses the extra width.

## Upgrading from 2.2.0

Settings files and profiles store slider positions, and 2.2.1 reads them unchanged. A
nystagmus setting saved at the 2.2.0 defaults (`foveat_d` 0.12, `rise_d` 0.13, `rise_exp`
1.75) still runs the 1.75 s cycle. Set these three to 0.88, 0.87 and 2.25 for the cited
timing. Screenshots, review reports and recordings of nystagmus, teichopsia or floaters
made with 2.2.0 differ from what 2.2.1 draws.

## Known issues

From the 2.2.0 list, the floater stretch, the nystagmus defaults and the frame-rate
flicker are fixed. These remain:

- **Windows and macOS render in different colour spaces** (Linear and Gamma). Every effect
  that does arithmetic on colour, except field loss, gives numerically different output
  for the same setting on the two platforms.
- **Most settings have no physical unit.** logMAR, `radius_deg`, `amp_deg` and prism
  dioptres have one. Every other setting, and every preset severity, is a position on the
  effect's own scale. Reports mark these values as uncalibrated.
- **The field-loss edge is soft.** The blur weight rises from 10% at 0.52 of the radius to
  90% at 1.46 of it. A large central loss (20°) reaches the edges of a window, and the blur
  mixes the transparent surroundings into the window's edge.
- **The macOS and Linux players of this release were checked for their scripts but not
  started.** The changed files are byte-identical in the Windows and macOS projects, and
  the Linux player is built from the Windows project.
- macOS: on a second display the cursor is mapped against the main display, and a captured
  window is drawn at 16:9 whatever its shape.
- Linux: the hosted player receives no keyboard input, HiDPI outputs are upscaled, and the
  screen-capture picker blocks the interface while it is open.

## Platform notes

- **Windows:** unblock the zip (right-click → Properties → Unblock) before extracting.
- **macOS:** the app is unsigned. Follow `READ-ME-FIRST.md`, then grant Screen Recording
  and restart the app.
- **Linux:** run `VIP-Sim.sh`. It needs a compositor implementing `zwlr_layer_shell_v1`
  (Sway, KWin, Hyprland, labwc, niri), not GNOME.

The full list of changes is in `CHANGELOG.md`.
