# VIP-Sim 2.2.2

Experience your own design through impaired vision. VIP-Sim overlays a live simulation of
vision impairments on any application already running on your desktop, while you keep
using that application normally.

This release is 2.2.1 built with **Unity 6000.7.0f1** (Unity 6.7). The VIP-Sim code and its
settings are the same as in 2.2.1. The engine and its built-in packages changed.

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

## What changed

**Engine.** 2.1.0 to 2.2.1 were built with Unity 6000.6.7f1 from a checkout patched for that
version, because the project was pinned to 6000.5.8f1. The project is now pinned to
6000.7.0f1, and these builds come from the tagged commit without local changes. Unity 6.7
brings its own versions of its built-in packages: uGUI 2.7.0, Input System 6.7.0,
Collections 6.7.0 and Burst 2.0.0.

**For contributors.** Opening the projects needs Unity 6000.7.0f1. Older editors no longer
open them.

## Upgrading from 2.2.1

Settings files and profiles from 2.2.1 load unchanged.

## Known issues

These remain from 2.2.1:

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
  started.** The Windows player was started. The output of the effects was not compared
  with 2.2.1, because Unity 6000.6.7f1 is no longer installed on the build machine.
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
