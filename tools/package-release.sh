#!/bin/bash
# Assemble the release archives, exactly as the download buttons expect to find them.
#
# Run from WSL or any Linux shell with zip installed. Producing the archives here rather
# than on Windows is deliberate: zip preserves the Unix execute bit, so the macOS app can be
# opened without repairing it first. setup.sh still ships, because the quarantine flag has
# to be cleared on the user's machine either way and because an archive re-rolled on Windows
# would lose the bit again.
#
# Asset names carry no version number. The website links to
# releases/latest/download/<name>, which GitHub resolves only for an exact name, so a
# version in the file name silently breaks every download button on every release. The
# version travels in the tag, in the CHANGELOG inside each archive, and in the F1 panel.
set -eu

ROOT=$(cd "$(dirname "$0")/.." && pwd)
WIN_BUILD="$ROOT/windows/Build/StandaloneWindows64"
MAC_BUILD="$ROOT/macos/Build/StandaloneOSX"
OUT=${1:-"$ROOT/../VIP-Sim-release"}

[ -f "$WIN_BUILD/VIP-Sim.exe" ]            || { echo "no Windows build at $WIN_BUILD"; exit 1; }
[ -d "$MAC_BUILD/VIP-Sim.app" ]            || { echo "no macOS build at $MAC_BUILD"; exit 1; }
command -v zip >/dev/null                  || { echo "zip is not installed"; exit 1; }

VERSION=$(grep -E "^  bundleVersion:" "$ROOT/windows/ProjectSettings/ProjectSettings.asset" | awk '{print $2}')
echo "packaging VIP-Sim $VERSION"

# A player whose scenes lost their script bindings starts, logs "The referenced script on
# this Behaviour is missing!" for each lost component, and simulates or captures nothing.
# The build still reports success. Unity built such players from a project opened through
# its 8.3 short path (C:\Users\LOCALA~1\...): no script was bound. Opened through its full
# path again, the Library kept the scripts that had not changed unbound, uWindowCapture's
# among them, so the player captured no window. Each lost script is a MonoScript record
# missing from globalgamemanagers.assets. A working player holds over a hundred from
# Assembly-CSharp and, on Windows and Linux, twelve from uWindowCapture.Runtime.
check_scripts() {
    local n
    n=$(grep -a -o "Assembly-CSharp" "$1/globalgamemanagers.assets" | wc -l)
    [ "$n" -ge 50 ] || { echo "$1: $n script records, the scenes lost their scripts"; exit 1; }
    if [ -n "${2:-}" ]; then
        n=$(grep -a -o "$2" "$1/globalgamemanagers.assets" | wc -l)
        [ "$n" -ge 1 ] || { echo "$1: no $2 script records, the scenes lost them"; exit 1; }
    fi
}
check_scripts "$WIN_BUILD/VIP-Sim_Data" uWindowCapture.Runtime
check_scripts "$MAC_BUILD/VIP-Sim.app/Contents/Resources/Data"

# Emptied, so an archive of an earlier version cannot end up in this release. Only a folder
# this script has filled before: a mistyped argument deleted whatever it named.
if [ -d "$OUT" ] && [ -n "$(ls -A "$OUT")" ] && [ ! -f "$OUT/SHA256SUMS.txt" ]; then
    echo "$OUT is not empty and holds no earlier release; choose another folder"; exit 1
fi
rm -rf "$OUT"; mkdir -p "$OUT"
# Absolute from here on: the archives are written from inside the staging folders.
OUT=$(cd "$OUT" && pwd)
STAGE=$(mktemp -d)
trap 'rm -rf "$STAGE"' EXIT

# ---- Windows: the player at the root of the archive, with the documents beside it.
mkdir -p "$STAGE/win"
cp -r "$WIN_BUILD/." "$STAGE/win/"
# Debug data Unity writes next to the player, not for users: the Burst folder is named
# *_BurstDebugInformation_DoNotShip before Unity 6.6 and *_BackUpThisFolder_ButDontShipItWithYourGame
# from 6.6 on. The .vipsim-backend marker is VipSimBuild's own bookkeeping.
rm -rf "$STAGE/win/"*_BurstDebugInformation_DoNotShip "$STAGE/win/"*_BackUpThisFolder_ButDontShipItWithYourGame "$STAGE/win/.vipsim-backend"
cp "$ROOT/docs/WINDOWS_README.md"   "$STAGE/win/READ-ME-FIRST.md"
cp "$ROOT/docs/ACCESSIBILITY.md" "$ROOT/CHANGELOG.md" "$ROOT/LICENSE" \
   "$ROOT/THIRD-PARTY-NOTICES.md" "$STAGE/win/"
cp -r "$ROOT/licenses" "$STAGE/win/"
( cd "$STAGE/win" && zip -q -r -y "$OUT/VIP-Sim-Windows-x64.zip" . )
# The same files as an installer, for software deployment.
if [[ ! "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "no MSI: Windows Installer cannot tell $VERSION from its release"
elif command -v wixl >/dev/null && command -v msiinfo >/dev/null; then
    bash "$ROOT/tools/windows-msi.sh" "$STAGE/win" "$VERSION" "$OUT/VIP-Sim-Windows-x64.msi"
else
    echo "no MSI: install wixl and msitools"
fi

# ---- macOS: the bundle, the documents, and the script that repairs what a copy cannot carry.
mkdir -p "$STAGE/mac"
cp -r "$MAC_BUILD/VIP-Sim.app" "$STAGE/mac/"
cp "$ROOT/docs/MACOS_README.md"     "$STAGE/mac/READ-ME-FIRST.md"
cp "$ROOT/tools/macos-setup.sh"     "$STAGE/mac/setup.sh"
cp "$ROOT/docs/ACCESSIBILITY.md" "$ROOT/CHANGELOG.md" "$ROOT/LICENSE" \
   "$ROOT/THIRD-PARTY-NOTICES.md" "$STAGE/mac/"
cp -r "$ROOT/licenses" "$STAGE/mac/"
chmod +x "$STAGE/mac/VIP-Sim.app/Contents/MacOS/VIP-Sim" "$STAGE/mac/setup.sh"
( cd "$STAGE/mac" && zip -q -r -y "$OUT/VIP-Sim-macOS-universal.zip" . )

# ---- Linux: a tarball, and only if both halves are built.
#
# Two binaries, not one. The overlay has to own a layer surface and Unity's window cannot be
# one, so the presenter is a separate program that hosts the player -- and it is the thing
# the launcher starts. A tarball rather than a zip because the execute bit on three files is
# load-bearing and tar keeps it without ceremony.
LIN_BUILD="$ROOT/windows/Build/StandaloneLinux64"
PRESENTER="$ROOT/linux/presenter/build/vipsim-presenter"
PRESENTER_LIB="$ROOT/linux/presenter/build/libvipsim_present.so"
CAPTURE_LIB="$ROOT/linux/presenter/build/libvipsim_capture.so"
LAUNCHER="$LIN_BUILD/VIP-Sim.sh"
# Every file the tarball needs is in the gate: a missing library or launcher used to be
# swallowed by a silenced cp/chmod and the archive shipped without it.
if [ -f "$LIN_BUILD/VIP-Sim" ] && [ -f "$PRESENTER" ] && [ -f "$PRESENTER_LIB" ] && [ -f "$LAUNCHER" ]; then
    check_scripts "$LIN_BUILD/VIP-Sim_Data" uWindowCapture.Runtime
    mkdir -p "$STAGE/lin/VIP-Sim"
    cp -r "$LIN_BUILD/." "$STAGE/lin/VIP-Sim/"
    rm -rf "$STAGE/lin/VIP-Sim/"*_BurstDebugInformation_DoNotShip "$STAGE/lin/VIP-Sim/"*_BackUpThisFolder_ButDontShipItWithYourGame "$STAGE/lin/VIP-Sim/.vipsim-backend"
    cp "$PRESENTER" "$STAGE/lin/VIP-Sim/"
    mkdir -p "$STAGE/lin/VIP-Sim/VIP-Sim_Data/Plugins/x86_64"
    cp "$PRESENTER_LIB" "$STAGE/lin/VIP-Sim/VIP-Sim_Data/Plugins/x86_64/"
    # Optional: build.sh skips it when glib/pipewire headers are missing.
    if [ -f "$CAPTURE_LIB" ]; then
        cp "$CAPTURE_LIB" "$STAGE/lin/VIP-Sim/VIP-Sim_Data/Plugins/x86_64/"
    else
        echo "WARNING: no libvipsim_capture.so, so this Linux build cannot capture anything"
    fi
    cp "$ROOT/docs/LINUX_README.md" "$STAGE/lin/VIP-Sim/READ-ME-FIRST.md"
    cp "$ROOT/docs/ACCESSIBILITY.md" "$ROOT/CHANGELOG.md" "$ROOT/LICENSE" "$ROOT/THIRD-PARTY-NOTICES.md" "$STAGE/lin/VIP-Sim/"
    cp -r "$ROOT/licenses" "$STAGE/lin/VIP-Sim/"
    chmod +x "$STAGE/lin/VIP-Sim/VIP-Sim" "$STAGE/lin/VIP-Sim/vipsim-presenter" "$STAGE/lin/VIP-Sim/VIP-Sim.sh"
    ( cd "$STAGE/lin" && tar czf "$OUT/VIP-Sim-Linux-x64.tar.gz" VIP-Sim )
    echo "included a Linux tarball"
else
    echo "no Linux archive: needs both a player and linux/presenter/build.sh output"
fi

# ---- Checksums, so a truncated download can be told from a broken build.
# nullglob: with no Linux build the tar.gz pattern would stay literal and sha256sum would
# fail under set -e without saying why.
shopt -s nullglob
( cd "$OUT" && ARCHIVES=(VIP-Sim-*.zip VIP-Sim-*.msi VIP-Sim-*.tar.gz) && sha256sum "${ARCHIVES[@]}" > SHA256SUMS.txt )

echo
ls -lh "$OUT"
echo
echo "the macOS binary's execute bit, as stored in the archive:"
unzip -Z "$OUT/VIP-Sim-macOS-universal.zip" "VIP-Sim.app/Contents/MacOS/VIP-Sim" | head -2
