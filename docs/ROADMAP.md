# Roadmap

[CHANGELOG.md](../CHANGELOG.md) lists what is done. This file lists what is open.

## Needs a purchase or a decision by the owners

| Item | What is ready | What is missing |
|---|---|---|
| Signed Windows builds | `tools/sign-windows.ps1`, `tools/windows-msi.sh` | A code-signing certificate ([RELEASE.md](RELEASE.md), section 3) |
| Signed and notarised macOS builds | `tools/sign-macos.sh`, entitlements | An Apple Developer Program membership (section 2) |
| Unity tests and builds in CI | The jobs in `.github/workflows/ci.yml` | A Unity licence as a repository secret (section 1). Until then CI checks the repository and the Linux C code, and nobody but a developer's machine compiles the Unity projects. |
| Paid services | [ORGANISATIONS.md](ORGANISATIONS.md) | Prices, a contact address and the contracting entity |

## Engineering

- **Screen readers.** The interface has no accessibility tree ([ACCESSIBILITY.md](ACCESSIBILITY.md)).
- **Calibrated severities.** Blur, field loss and nystagmus have physical units. The other effects need a study before their values mean the same on two machines.
- **Zero-copy frames on Linux.** Capture and overlay copy each frame through the CPU. `linux/presenter/README.md` describes the DMA-BUF path.
- **GNOME.** Mutter does not implement layer-shell, so the overlay cannot run there.

## Rules that past faults have taught

- Run `VipSimAlphaTest.Run` after a change to an effect shader. The desktop composites VIP-Sim from its framebuffer's alpha, so an effect with the right colour and the wrong alpha is invisible.
- Keep transparent pixels black. The desktop adds their colour to what is underneath.
- Guard platform code with the build target (`UNITY_STANDALONE_WIN`, `_OSX`, `_LINUX`). `UNITY_EDITOR_WIN` is also true for the macOS project, which is edited on Windows.
- Edit shared files in `windows/` and run `tools/sync-shared.py`.
- Drive the player before declaring an interface change done. Clicks sent with `SendInput` reach it.
