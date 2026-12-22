#!/bin/bash
# Build the Windows installer (MSI) from a folder that holds the finished player.
#
# Usage: bash tools/windows-msi.sh <player folder> <version> <output.msi>
#
# An MSI is what Intune, Group Policy and Configuration Manager deploy without a wrapper
# script. wixl (package "wixl", from GNOME msitools) builds it on Linux, so the release
# script needs neither Windows nor the WiX toolset.
set -eu

SRC=$(cd "$1" && pwd)
VERSION=$2
OUT=$3

command -v wixl >/dev/null      || { echo "wixl is not installed (apt install wixl)"; exit 1; }
command -v wixl-heat >/dev/null || { echo "wixl-heat is not installed (apt install wixl)"; exit 1; }
command -v msiinfo >/dev/null    || { echo "msiinfo is not installed (apt install msitools)"; exit 1; }
[ -f "$SRC/VIP-Sim.exe" ]       || { echo "no VIP-Sim.exe in $SRC"; exit 1; }
# Windows Installer compares three numeric fields and ignores the rest, so a suffix such as
# -rc1 would make a release candidate and its release the same version.
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "MSI needs a version x.y.z, got $VERSION"; exit 1; }

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

( cd "$SRC" && find . -type f | sort | sed 's|^\./||' ) |
    wixl-heat --var var.SourceDir --win64 --component-group PlayerFiles \
              --directory-ref INSTALLDIR --prefix "" > "$WORK/files.wxs"

# UpgradeCode identifies the product across versions. It must never change: a new value
# makes Windows install the next version beside this one.
cat > "$WORK/vipsim.wxs" <<XML
<?xml version="1.0" encoding="utf-8"?>
<Wix xmlns="http://schemas.microsoft.com/wix/2006/wi">
  <Product Id="*" Name="VIP-Sim" Language="1033" Version="$VERSION" Manufacturer="Zefwih"
           UpgradeCode="7C0B1D0E-5B53-4C0F-9C43-2F0D6A1E8B27">
    <Package InstallerVersion="500" Compressed="yes" InstallScope="perMachine"
             Description="VIP-Sim $VERSION" Manufacturer="Zefwih"/>
    <MajorUpgrade DowngradeErrorMessage="A newer version of VIP-Sim is already installed."/>
    <Media Id="1" Cabinet="vipsim.cab" EmbedCab="yes"/>
    <Property Id="ARPURLINFOABOUT" Value="https://github.com/M-Colley/VIP-Sim2"/>
    <Property Id="ARPNOMODIFY" Value="1"/>
    <Directory Id="TARGETDIR" Name="SourceDir">
      <Directory Id="ProgramFiles64Folder">
        <Directory Id="INSTALLDIR" Name="VIP-Sim"/>
      </Directory>
      <Directory Id="ProgramMenuFolder">
        <Component Id="StartMenuShortcut" Guid="3E5B8C52-6B0A-4D8B-8E55-0C6E1D7A9F14" Win64="yes">
          <Shortcut Id="StartMenu" Name="VIP-Sim" Target="[INSTALLDIR]VIP-Sim.exe"
                    WorkingDirectory="INSTALLDIR"/>
          <RegistryValue Root="HKLM" Key="Software\\Zefwih\\VIP-Sim" Name="InstallDir"
                         Type="string" Value="[INSTALLDIR]" KeyPath="yes"/>
        </Component>
      </Directory>
    </Directory>
    <Feature Id="Main" Level="1">
      <ComponentGroupRef Id="PlayerFiles"/>
      <ComponentRef Id="StartMenuShortcut"/>
    </Feature>
  </Product>
</Wix>
XML

rm -f "$OUT"
wixl -a x64 -D SourceDir="$SRC" -D Win64=yes -o "$OUT" "$WORK/vipsim.wxs" "$WORK/files.wxs"

# wixl reports success for a package that lost files, so compare the counts.
want=$(find "$SRC" -type f | wc -l)
got=$(msiinfo export "$OUT" File | tail -n +4 | wc -l)
[ "$want" = "$got" ] || { echo "MSI holds $got files, the player has $want"; exit 1; }
echo "built $(basename "$OUT"): VIP-Sim $VERSION, $got files"
