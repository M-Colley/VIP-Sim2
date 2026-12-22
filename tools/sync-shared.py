#!/usr/bin/env python3
"""Keep the sources that windows/ and macos/ share identical.

    python tools/sync-shared.py           copy windows/ over macos/ where they differ
    python tools/sync-shared.py --check   report differences and exit 1 (CI)

The two Unity projects hold their own copies of the same scripts and shaders. Edit the copy in
windows/ and run this. Every file is shared, new ones included, unless it is listed in
PLATFORM_SPECIFIC or WINDOWS_ONLY. Code for one platform goes behind a build target
(UNITY_STANDALONE_WIN, _OSX, _LINUX), never behind UNITY_EDITOR_WIN: the macOS project is edited
on Windows too.
"""

import difflib
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
FOLDERS = ("Scripts", "VisualEffects", "Logging", "Editor", "Tests")
SUFFIXES = {".cs", ".shader", ".compute", ".cginc"}

# Same name, different job.
PLATFORM_SPECIFIC = {
    "Scripts/AlignBoxColliderWithCamera.cs",  # uWindowCapture placement; a pinned camera on macOS
    "Editor/VipSimBuild.cs",  # Linux launcher and shaders; macOS permissions and identity
}
# Same file, other folder.
MOVED = {"VisualEffects/Profiles/SettingsManager.cs": "Scripts/SettingsManager.cs"}
# Window capture, the Linux port and its build check have no counterpart on macOS.
WINDOWS_ONLY = {
    "Editor/VipSimEffectGallery.cs",
    "Scripts/CaptureNotice.cs",
    "Scripts/HideMenu.cs",
    "Scripts/LinuxCapture.cs",
    "Scripts/LinuxCaptureSurface.cs",
    "Scripts/LinuxPresenter.cs",
    "Scripts/OverlayScreen.cs",
    "Scripts/WindowCaptureMode.cs",
    "Scripts/WindowIconLoader.cs",
}


def text(path):
    return path.read_bytes().decode("utf-8-sig", "replace").replace("\r\n", "\n")


def main():
    check = "--check" in sys.argv[1:]
    win, mac = ROOT / "windows/Assets", ROOT / "macos/Assets"
    shared = failed = 0
    for source in sorted(p for f in FOLDERS for p in (win / f).rglob("*") if p.suffix in SUFFIXES):
        rel = source.relative_to(win).as_posix()
        target = mac / MOVED.get(rel, rel)
        if rel in PLATFORM_SPECIFIC or rel in WINDOWS_ONLY:
            continue
        if not target.exists():
            if check:
                failed += 1
                print(f"::error file=windows/Assets/{rel}::missing in macos/; run tools/sync-shared.py")
            else:
                target.parent.mkdir(parents=True, exist_ok=True)
                for suffix in ("", ".meta"):
                    target.with_name(target.name + suffix).write_bytes(
                        source.with_name(source.name + suffix).read_bytes()
                    )
                shared += 1
                print(f"added {rel}")
            continue
        shared += 1
        a, b = text(source), text(target)
        if a == b:
            continue
        if check:
            failed += 1
            print(f"::error file=windows/Assets/{rel}::differs from macos/; run tools/sync-shared.py")
            print("".join(list(difflib.unified_diff(b.splitlines(True), a.splitlines(True), "macos", "windows"))[:30]))
        else:
            target.write_bytes(source.read_bytes())
            print(f"copied {rel}")
    print(f"{shared} shared files, {failed} problem(s)")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
