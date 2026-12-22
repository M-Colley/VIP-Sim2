# Installing VIP-Sim

VIP-Sim draws simulated vision-impairment symptoms over the applications on your screen. It needs permission to capture the screen. It needs the camera only if you switch on webcam eye tracking. Each archive also contains a `READ-ME-FIRST.md` with the steps for its platform.

All downloads are on the [Releases page](https://github.com/M-Colley/VIP-Sim2/releases). `SHA256SUMS.txt` lists their checksums.

| File | Platform |
|---|---|
| `VIP-Sim-Windows-x64.zip` | Windows 10 (version 2004 or later) and Windows 11, 64-bit |
| `VIP-Sim-Windows-x64.msi` | The same application as an installer for managed deployment, in releases after 2.2.2 |
| `VIP-Sim-macOS-universal.zip` | macOS 12.3 or later, Apple silicon and Intel |
| `VIP-Sim-Linux-x64.tar.gz` | Linux with a Wayland compositor that supports layer-shell (not GNOME) |

## Windows

1. Download `VIP-Sim-Windows-x64.zip`.
2. Right-click the archive, choose Properties, tick **Unblock** and press OK. Windows marks downloaded archives, and every extracted file inherits the mark.
3. Extract the archive and run `VIP-Sim.exe` from the extracted folder. The file needs the `VIP-Sim_Data` folder beside it.

VIP-Sim is not code-signed yet. If SmartScreen appears, choose **More info** and then **Run anyway**.

The camera permission is under Settings, Privacy & security, Camera, "Let desktop apps access your camera".

### Installer

Releases after 2.2.2 contain `VIP-Sim-Windows-x64.msi`. It installs VIP-Sim for all users in `C:\Program Files\VIP-Sim` and adds a Start menu entry. It replaces an earlier version that was installed the same way. It needs administrator rights.

```powershell
msiexec /i VIP-Sim-Windows-x64.msi /qn
```

[ORGANISATIONS.md](ORGANISATIONS.md) describes managed deployment and the policy file.

### The overlay is black or empty

VIP-Sim captures windows with Windows.Graphics.Capture, which requires Windows 10 version 2004. Run `winver` to see your version. Older versions fall back to PrintWindow and BitBlt, which cannot capture windows drawn by the graphics card, such as most browsers and the Figma desktop application.

## macOS

1. Download `VIP-Sim-macOS-universal.zip` and extract it.
2. Follow `READ-ME-FIRST.md` in the extracted folder. VIP-Sim is not notarised yet, so macOS blocks the first start. The included `setup.sh` removes the block.
3. Open System Settings, Privacy & Security, **Screen & System Audio Recording**, and enable VIP-Sim.
4. Quit VIP-Sim and open it again. macOS applies a new screen recording permission only after a restart of the application.
5. Enable VIP-Sim under Privacy & Security, Camera, if you want webcam eye tracking.

### The overlay stays black

Restart VIP-Sim after granting the permission (step 4). If the overlay is still black, remove VIP-Sim from the Screen Recording list with the minus button, add it again and restart it.

## Linux

```bash
tar xzf VIP-Sim-Linux-x64.tar.gz
cd VIP-Sim
./VIP-Sim.sh
```

Run `VIP-Sim.sh`. It starts the overlay program and the simulator in the right order. VIP-Sim needs a Wayland compositor that implements `zwlr_layer_shell_v1`, such as Sway, KWin, Hyprland, labwc or niri. GNOME does not implement it. Screen capture needs `xdg-desktop-portal` with the backend for your compositor. [LINUX_README.md](LINUX_README.md) lists the known limits.

## Checking the installation

1. Start VIP-Sim. A panel appears at the edge of the screen.
2. Choose a window from the list.
3. Switch on **Contrast Sensitivity** and move a slider. The content of the window changes at once.
4. For eye tracking, press the eye icon in the toolbar and run the calibration with **F9**.

**Ctrl+Alt+Q** quits VIP-Sim at any time.

Recalibrate eye tracking after upgrading from VIP-Sim 1.x. Calibration files from 1.x do not fit the current eye tracker, which then uses uncalibrated gaze.

## Building from source

The projects need Unity 6000.7.0f1. The [README](../README.md) shows the build commands.
