# VIP-Sim 2.2.0

Experience your own design through impaired vision. VIP-Sim overlays a live simulation of
vision impairments on any application already running on your desktop, while you keep
using that application normally.

This release turns the camera button into a review tool that writes an evidence report,
lets an organisation fix settings with a policy file, and sets blur, eye tremor and field
loss in physical units. Some of these changes alter what you see. If you compare
screenshots or study material made with 2.1.0 against 2.2.0, read *What looks different*
first.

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

These builds were made with **Unity 6000.6.7f1**, as was 2.1.0. The project is pinned to
6000.5.8f1, which was not installed on the build machine.

## New

**Review findings and reports.** Each press of the camera button records a finding: the
captured window with the symptoms applied, the same crop without them, and a profile that
reproduces the simulation. The new **Review** tab in the F1 panel takes the product, the
reviewer, and for each finding a note, an impact (observation, minor, major, blocker) and
the requirements it concerns: EN 301 549 clause 4.2.2 (usage with limited vision), clause
4.2.3 (usage without perception of colour), or the WCAG 2.2 success criteria on low
vision. VIP-Sim writes three files to `Pictures/VIP-Sim/Review <date and time>`:

- `report.html`: findings with both images side by side, the settings with their units,
  the viewing conditions, the method and its limitations. It prints to PDF from a browser.
- `findings.csv`: one row per finding (Summary, Description, Priority, Labels) for import
  into Jira or Azure DevOps.
- `findings.json`: the same data, schema `vipsim-review/1`.

Window titles stay out of reports unless you switch that on in the Review tab, since a
title can name a document or a customer.

**Settings fixed by an organisation.** A `policy.json` in `%ProgramData%\VIP-Sim`
(Windows), `/Library/Application Support/VIP-Sim` (macOS) or `/etc/vip-sim` (Linux), or
the file given with `--policy <path>`, applies to every user of the machine. It can switch
off the update check, research logging and webcam eye tracking, fix the viewing distance
and the screen width, set the report folder and load a profile at start. Fixed values show
in disabled fields. `--profile <path>` loads a profile for one run.

**Documents for organisations.** `docs/ORGANISATIONS.md` covers the review workflow, data
flows, deployment and the services offered around the MIT software. `docs/ACR.md` is a
self-assessed accessibility conformance report for VIP-Sim itself (VPAT 2.5 INT, EN 301 549
and WCAG 2.2). `SECURITY.md`, `SUPPORT.md` and `CITATION.cff` are new.

## What looks different

- **A degree follows your screen and your viewing distance.** VIP-Sim reads the screen's
  physical width from the monitor (Windows, and macOS with one display) and takes the
  viewing distance from F1 → Display, 60 cm by default. A monitor that reports no size is
  taken as 53.1 cm wide (24 inches). 2.1.0 assumed the screen spanned 80° for blur and 100°
  for nystagmus and double vision. A 24-inch screen at 60 cm spans 48°, so there a degree
  of blur is now 1.6 times as many pixels.
- **Blur is set in logMAR**, from 0 (20/20) to 2 (20/2000). A profile's severity maps
  linearly onto it, so severity 0.5 is 20/200. In 2.1.0, severities up to 0.6 drew no blur
  on a 1920 px screen.
- **Central and peripheral vision loss are round and sized in degrees.** Both take
  `radius_deg`, from the point of gaze to the middle of the patch's soft edge. For
  peripheral loss it is the residual field. On a 16:9 screen the patch was 1.8 times wider
  than tall. The defaults are 5° for central loss and a 10° residual field for peripheral
  loss, the field ICD-10 H54 counts as blindness. A higher peripheral severity now shrinks
  the clear area; in 2.1.0, severity 1 drew the mildest loss.
- **Nystagmus moves the image by its amplitude in degrees.** Severity 0.5 (8°) moves the
  image by up to 300 px on a 1920 px, 24-inch screen, about 14 times the motion of 2.1.0.
  The image no longer stays rotated after the effect is switched off.
- **Foveal darkness** is at full strength inside its radius. Its opacity now means the
  spot's strength (1 is black). A saved opacity of 0.5, the default, looks the same; other
  saved values come back reversed.
- **Floaters** are drawn at their defaults. In 2.1.0 the defaults drew nothing.
- **Pixelation** at its maximum keeps 8 cells across. In 2.1.0 the overlay went
  transparent and the real window showed through.
- **Field loss on macOS** reads its overlay texture as Windows does. It drew a weaker centre
  and a softer edge.

## Upgrading from 2.1.0

Settings files and profiles from 2.1.0 load. Blur's `maxCPD` and field loss's
`overlayScale`, `overlay_scale` and `overlayscale` are converted when they load, at the
current screen width and viewing distance. If you do not sit at 60 cm, set the viewing
distance in F1 → Display before you load them. 2.1.0 settings files stored one size for
both field-loss effects, so both get the same radius from such a file.

## Updated components

- **UnitEye** (eye tracking) matches upstream `main` (083bc07), including
  [wgnrto/uniteye#13](https://github.com/wgnrto/uniteye/pull/13): switching gaze off before
  eye tracking has started now pauses the webcam and the face-landmark inference.

## Known issues

From the 2.1.0 list, the field-loss mask now reads the same on both platforms and the
central scotoma is round. These remain:

- **Windows and macOS render in different colour spaces** (Linear and Gamma). Every effect
  that does arithmetic on colour, except field loss, gives numerically different output
  for the same setting on the two platforms.
- **Floater masks are stretched to the screen's aspect ratio.**
- **Nystagmus timing defaults** run with a 0.88 s foveation period, a 0.87 s rise and
  exponent 2.25, not the 0.12 s, 0.15 s and 1.75 of the source the code cites.
- **Teichopsia and floater flicker** change every rendered frame, so they flicker faster on
  a 144 Hz display than on a 60 Hz one.
- **Only some settings have physical units:** logMAR, `radius_deg`, `amp_deg` and prism
  dioptres. Every other setting, and every preset severity, is a position on the effect's
  own scale. Reports mark these values as uncalibrated.
- **The field-loss edge is soft.** The blur weight rises from 10% at 0.52 of the radius to
  90% at 1.46 of it. A large central loss (20°) reaches the edges of a window, and the blur
  mixes the transparent surroundings into the window's edge.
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
