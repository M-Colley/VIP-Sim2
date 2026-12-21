# VIP-Sim: A User-Centered Approach to Vision Impairment Simulation for Accessible Design
<!-- GitHub Topics: accessibility, visual-impairment, unity, simulation, hci, user-centered-design -->
> A gaze-contingent vision impairment simulator to support accessible design.

![License](https://img.shields.io/github/license/M-Colley/VIP-Sim2)
![Release](https://img.shields.io/github/v/release/M-Colley/VIP-Sim2)
![Made with Unity](https://img.shields.io/badge/made%20with-Unity-000?logo=unity)

[Max Rädler](https://scholar.google.de/citations?user=HmSPxPsAAAAJ&hl=de&oi=ao), [Mark Colley](https://scholar.google.de/citations?user=Kt5I7wYAAAAJ&hl=de&oi=ao), and [Enrico Rukzio](https://scholar.google.de/citations?user=LEu4D5gAAAAJ&hl=de&oi=ao)

<p align="center">
  <img src="images/teaserfig.png" alt="Teaser Figure" width="600"/>
</p>

---

## Overview

VIP-Sim is a desktop overlay that simulates 18 symptoms of vision impairment on top of any application on Windows, macOS and Linux (Wayland compositors with layer-shell). The symptoms follow the mouse or, with a webcam, the gaze. Clicks pass through the overlay, so the application underneath stays usable. Product teams record review findings with images, settings and requirements from EN 301 549 and WCAG 2.2.

VIP-Sim was developed in a participatory design process with seven people with vision impairments, and most of them felt that it could replicate their symptoms. They were also concerned that a simulation could replace them in design processes and that it may misrepresent the experiences of others. The method and the results are in the [UIST'25 paper](https://doi.org/10.1145/3746059.3747704). Use VIP-Sim alongside testing with people with vision impairments.

[CHANGELOG.md](CHANGELOG.md) lists what changed since the version in the paper.

---

## Installation

The [Releases page](https://github.com/M-Colley/VIP-Sim2/releases) has the current version. [docs/INSTALL.md](docs/INSTALL.md) has the steps for each platform.

### Prerequisites

If you want to use our shaders for your own project or use/contribute to VIP-Sim these are the Prerequisites

- Unity **6000.7.0f1** (Unity 6.7). The projects no longer open in older Unity versions.
- .NET Framework ≥ 4.x
- Windows 10/11 or macOS
- A webcam (optional; without one VIP-Sim follows the mouse instead of your gaze)

Building macOS from Windows additionally needs the **Mac Build Support (Mono)** module
installed in Unity Hub.

### Quick Start

Download our release to install VIP-Sim on your system.

**Windows** — run `VIP-Sim.exe`. Pick the window you want to simulate from the list, then
switch on the impairments you want.

**macOS** — the build is produced on Windows, which cannot store the Unix execute bit, and
the app is not code-signed, so it will not start until both are corrected. Unzip, then:

```bash
bash setup.sh
```

That restores the execute bit and clears the quarantine flag. Doing it by hand is
`chmod +x "VIP-Sim.app/Contents/MacOS/VIP-Sim"` followed by
`xattr -dr com.apple.quarantine "VIP-Sim.app"`. Transfer the archive rather than the
`.app` itself — Finder shows the bundle as a single file and some copies flatten it.

macOS then needs **Screen Recording** (required — the capture is blank without it, and the
app must be **quit and reopened** after granting) and **Camera** (optional, for eye
tracking). Both live in System Settings → Privacy & Security.

Full instructions and troubleshooting: [docs/MACOS_README.md](docs/MACOS_README.md).

**Ctrl+Alt+Q always quits.** VIP-Sim is a borderless, always-on-top, click-through overlay
with no title bar, so this is the guaranteed way out if the toolbar is ever unreachable.

**Enter your viewing distance.** Blur and eye tremor are set in degrees of visual angle, so their size
on screen depends on how far you sit from the screen and how wide it is. Press **F1**, open
**Display & text**, and enter the distance in centimetres. VIP-Sim reads the screen's width from the
monitor; enter it there as well if the monitor does not report one.

**Record a review.** Each press of the camera button in the toolbar adds a finding: the window
with the symptoms, the same window without them, and the settings that reproduce it. In **F1 →
Review**, describe each finding, rate its impact and link it to EN 301 549 or WCAG 2.2
requirements. VIP-Sim writes `report.html`, `findings.csv` (for Jira or Azure DevOps) and
`findings.json` to `Pictures/VIP-Sim/Review <date and time>`. The report states the viewing
conditions and the method's limitations: use it alongside testing with people with vision
impairments.

### Photosensitivity

The visual aura flickers 17.8 times per second. Leave it switched off if flickering images can trigger seizures in you or in anyone who watches the screen.

### Tutorial

<p align="center">
  <img src="images/UI.png" alt="Teaser Figure" width="600"/>
</p>
VIP-Sim shows a short walkthrough on its first start. The **(i)** button or **F1** opens it again, together with a description of every symptom.

### Shader Examples

| Shader Name                 | Eye Tracking Required | Parameters |
|----------------------------|-----------------------|---------------------------------------------------------------------------|
| Central Vision Loss        | Yes                | Radius in degrees of visual angle |
| Hyperopia                  | No                 | Acuity loss in logMAR (0 = 20/20, 1 = 20/200, 2 = 20/2000) |
| Color Vision Deficiency    | No                 | Type (Protanomaly, Deuteranomaly, Tritanomaly, Monochrome), Severity (0–100%) |
| Contrast Sensitivity       | No                 | Brightness (-100 to 100%), Contrast (-100 to 100%), Gamma |
| Metamorphopsia Pointwise   | Yes                | – |
| Nystagmus                  | No                 | Speed (0–1 s), Amplitude (0.1–20 degrees of visual angle) |
| Retinopathy / Floaters     | Yes                | Color, Opacity, Density, Speed, Centering, Radius |
| Teichopsia                 | Yes                | Strength (0–1) |
| Metamorphopsia Overlay     | No                 | Speed, Frequency, Amplitude (each 0–1) |
| Glare / Photophobia        | No                 | Intensity, Blur, Threshold (each 0–1) |
| Peripheral Vision Loss     | Yes                | Radius of the remaining field in degrees of visual angle |
| Cataracts                  | No                 | Severity (0–1), Frosting |
| In-Filling                 | Yes                | Size (0 to ¼ of screen size) |
| Double Vision              | No                 | Displacement (0 to ¼ of screen size) |
| Distortion                 | Yes                | Radius, Suction Strength, Inner Radius, Noise Amount |
| Foveal Darkness            | Yes                | Size, Fade, Opacity (each 0–1) |
| Flickering Stars           | No                 | Radius, Fade |
| Detail Loss                | No                 | Severity via number of clusters (10 to 1000) |

Example shader settings of our participants:

<p align="center">
  <img src="images/participants.png" alt="Teaser Figure" width="600"/>
</p>

### Building and diagnostics

Both projects build headlessly:

```bash
Unity -quit -batchmode -nographics -projectPath windows -executeMethod VipSim.EditorTools.VipSimBuild.BuildWindows -buildOutput <dir>
```

`BuildMacOS` and `BuildLinux` exist alongside it. The macOS build sets the camera usage
description and the product name itself, so a clean checkout produces a correct bundle
without anyone remembering to fix them in the inspector.

**Alpha is load-bearing.** VIP-Sim composites onto the desktop from the framebuffer's
per-pixel alpha, so an effect shader with perfect colour and wrong alpha is invisible —
a failure that looks exactly like "the effect does nothing". Every effect must carry alpha
through untouched. To check all of them:

```bash
Unity -batchmode -projectPath windows -executeMethod VipSim.EditorTools.VipSimAlphaTest.Run -logFile alpha.log
```

(No `-nographics`; it needs a device.) It pushes a constant-alpha ramp through each real
material and reports PASS/FAIL per shader. Constant alpha rather than a gradient is
deliberate — a gradient cannot tell an effect that *relocates* pixels from one that
*corrupts* alpha.

Runtime diagnostics are written to the player log. A release build logs the capture placement
and the running effects when they change. With `-vipsim-dev` it logs them every five seconds,
together with frame timing and the framebuffer's alpha. **F6** (screenshot of the overlay's own framebuffer, the only way
to capture a layered window), **F7** (force the effect list visible) and **F8** (framebuffer
alpha distribution and the cursor→gaze chain) are hotkeys — but note they only fire while
VIP-Sim holds focus, which as a click-through overlay it usually does not.

Unity batchmode on some machines fails intermittently — shader-compiler crashes, access
violations in the build program, or an error count with no error text. **Retry a failed
build once before investigating it.**

### Changelog
View all updates in CHANGELOG.md

### Contributing
Bug reports, shader fixes and new symptoms are welcome. Most scripts and shaders exist in both Unity projects: edit the copy in `windows/`, then run `python tools/sync-shared.py`. CI fails when the copies differ.

# Citation
If you use VIP-Sim in academic work, please cite:

```
@inproceedings{Raedler2025VIPSIM,
  title     = {{VIP-Sim: A User-Centered Approach to Vision Impairment Simulation for Accessible Design}},
  author    = {Max Rädler and Mark Colley and Enrico Rukzio},
  booktitle = {Proceedings of the 38th ACM Symposium on User Interface Software and Technology (UIST ’25)},
  year      = {2025},
  publisher = {ACM},
  doi       = {10.1145/3746059.3747704},
  url       = {https://doi.org/10.1145/3746059.3747704}
}
```

# Support and documentation

| | |
|---|---|
| Report a problem | https://github.com/M-Colley/VIP-Sim2/issues, also a button in the app under **F1** |
| Diagnostics to attach | **F1 → Copy diagnostics path**, then attach `Player.log` and `vipsim-errors.log` |
| Emergency exit | **Ctrl+Alt+Q** always quits |
| Installation | [docs/INSTALL.md](docs/INSTALL.md), [docs/MACOS_README.md](docs/MACOS_README.md) |
| What each symptom is | [docs/EFFECTS.md](docs/EFFECTS.md), or press **F1** in the app |
| Privacy | [docs/PRIVACY.md](docs/PRIVACY.md) |
| Accessibility | [docs/ACCESSIBILITY.md](docs/ACCESSIBILITY.md): what works, and what does not |
| Changes | [CHANGELOG.md](CHANGELOG.md) |
| For organisations | [docs/ORGANISATIONS.md](docs/ORGANISATIONS.md): review reports, deployment with `policy.json`, data flows, services |
| Conformance of VIP-Sim itself | [docs/ACR.md](docs/ACR.md), a self-assessment, VPAT 2.5 INT |
| Security | [SECURITY.md](SECURITY.md) |
| Linux status | [docs/LINUX_PORT.md](docs/LINUX_PORT.md) |

Developer hotkeys (F6/F7/F8/F10/F11) are disabled in release builds. Launch with
`-vipsim-dev` to enable them.

# License

VIP-Sim is released under the **MIT Licence** — see [LICENSE](LICENSE).
Copyright (c) 2025 Mark Colley and Max Rädler.

The vendored [UnitEye](packages/uniteye) component is MIT as well.
Third-party components and their licences are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

# Contact
Max Rädler – max.raedler@uni-ulm.de
Mark Colley - m.colley@ucl.ac.uk

Project repository: https://github.com/M-Colley/VIP-Sim2
