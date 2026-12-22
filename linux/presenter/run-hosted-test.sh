#!/bin/bash
# Run VIP-Sim the way it ships on Linux, and check the things that decide whether it works.
#
# The presenter hosts the player: it serves a Wayland socket of its own, starts the player
# against it, composites the player's buffer onto its layer surface, and hands the user's
# pointer and keyboard back the other way. The player's window therefore never appears on
# the user's desktop -- and this script checks exactly that, by asking the compositor.
#
# Requires: sway, grim, and a build of both halves (./build.sh, and a Linux player).
# Usage: run-hosted-test.sh <player dir> [seconds]
#        VIPSIM_CLICKS="640,188 400,260" clicks there as well, five seconds apart, after the panel opened
set -u
HERE=$(cd "$(dirname "$0")" && pwd)
PLAYER_DIR=${1:-}
RUN_FOR=${2:-25}
OUT=${TMPDIR:-/tmp}/vipsim-hosted
RT=${TMPDIR:-/tmp}/vipsim-hosted-rt

[ -n "$PLAYER_DIR" ] && [ -d "$PLAYER_DIR" ] || { echo "usage: $0 <player dir> [seconds]"; exit 1; }
[ -x "$HERE/build/vipsim-presenter" ] || { echo "run ./build.sh first"; exit 1; }
rm -rf "$OUT"; mkdir -p "$OUT"

# Stage the pieces the way a release tarball would -- unless VIPSIM_NO_STAGE is set, which
# is how a release archive is tested as shipped rather than as assembled here. Copying our
# freshly built binaries over an extracted tarball would hide exactly the mistake worth
# catching: an archive missing one of them.
if [ "${VIPSIM_NO_STAGE:-0}" = "1" ]; then
    echo "not staging: testing the artifact exactly as it was packaged"
else
mkdir -p "$PLAYER_DIR/VIP-Sim_Data/Plugins/x86_64"
cp "$HERE/build/libvipsim_present.so" "$HERE/build/libvipsim_capture.so" \
   "$PLAYER_DIR/VIP-Sim_Data/Plugins/x86_64/" 2>/dev/null
cp "$HERE/build/vipsim-presenter" "$PLAYER_DIR/"
chmod +x "$PLAYER_DIR/vipsim-presenter" "$PLAYER_DIR/VIP-Sim" "$PLAYER_DIR/VIP-Sim.sh" 2>/dev/null
fi

# A private config home for the nested session, so the portal backend's settings
# (chooser_type=none) never land in the user's real ~/.config.
export XDG_CONFIG_HOME="$OUT/config"
mkdir -p "$XDG_CONFIG_HOME"

# The first-run walkthrough is modal and waits for a click nobody is here to give.
#
# Written to the private config home, which Unity is expected to honour, and also to the
# real prefs path in case this Unity version does not. The real file is backed up first and
# put back when the script exits, however it exits.
REAL_PREFS=~/.config/unity3d/Zefwih/VIP-Sim/prefs
PREFS_BAK="$OUT/prefs.real"
PREFS_HAD=0
restore_prefs() {
    if [ "$PREFS_HAD" = 1 ]; then cp -p "$PREFS_BAK" "$REAL_PREFS"; else rm -f "$REAL_PREFS"; fi
}
if [ -f "$REAL_PREFS" ]; then cp -p "$REAL_PREFS" "$PREFS_BAK"; PREFS_HAD=1; fi
trap restore_prefs EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
for PREFS in "$XDG_CONFIG_HOME/unity3d/Zefwih/VIP-Sim" "$(dirname "$REAL_PREFS")"; do
    mkdir -p "$PREFS"
    printf '<unity_prefs version_major="1" version_minor="1">\n  <pref name="vipsim.tutorial.done" type="int">1</pref>\n</unity_prefs>\n' > "$PREFS/prefs"
done

# The desktop portal, which is how VIP-Sim captures the screen on Wayland. Optional:
# without it the overlay and input still run, and capture reports honestly that no portal
# is present -- which is itself worth being able to test.
PORTAL=$(ls /usr/libexec/xdg-desktop-portal /usr/lib/xdg-desktop-portal             /usr/lib/x86_64-linux-gnu/xdg-desktop-portal 2>/dev/null | head -1)
WLR=$(ls /usr/libexec/xdg-desktop-portal-wlr /usr/lib/xdg-desktop-portal-wlr          /usr/lib/x86_64-linux-gnu/xdg-desktop-portal-wlr 2>/dev/null | head -1)
if [ -n "$PORTAL" ] && [ -n "$WLR" ]; then
    mkdir -p "$XDG_CONFIG_HOME/xdg-desktop-portal-wlr"
    printf '[screencast]\nchooser_type=none\nmax_fps=30\n' > "$XDG_CONFIG_HOME/xdg-desktop-portal-wlr/config"
    echo "portal: $PORTAL"
else
    echo "portal: not installed -- capture will report that it cannot run"
fi

HOSTSOCK="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}/${WAYLAND_DISPLAY:-wayland-0}"
[ -S "$HOSTSOCK" ] || { echo "no host wayland socket at $HOSTSOCK"; exit 1; }

INNER="$OUT/inner.sh"
cat > "$INNER" <<INNEREOF
#!/bin/bash
# The pieces a desktop session would already be running. Started here so that capture is
# exercised in the same run as the overlay and the input, rather than in a harness of its
# own -- the two halves passing separately is not evidence that they pass together.
if [ -n "$PORTAL" ]; then
    pipewire > $OUT/pipewire.log 2>&1 &
    sleep 2
    wireplumber > $OUT/wireplumber.log 2>&1 &
    sleep 2
    $WLR -l DEBUG > $OUT/wlr.log 2>&1 &
    sleep 1
    $PORTAL -v > $OUT/portal.log 2>&1 &
    sleep 3
fi

cd "$PLAYER_DIR"
sh ./VIP-Sim.sh -logFile $OUT/player.log > $OUT/presenter.log 2>&1 &
# The interface reports itself once it is up. On a busy machine that takes longer than any fixed wait.
for i in \$(seq 1 90); do
    grep -aq 'ROWS list' $OUT/player.log 2>/dev/null && break
    sleep 1
done
sleep 4

# A real click, travelling the real path: sway -> the layer surface -> the presenter ->
# the host -> the player. (1196,12) is the toolbar's info button.
swaymsg seat - cursor set 1196 12 > /dev/null 2>&1
sleep 2
swaymsg seat - cursor press button1 > /dev/null 2>&1
sleep 1
swaymsg seat - cursor release button1 > /dev/null 2>&1
sleep 5
for c in ${VIPSIM_CLICKS:-}; do
    swaymsg seat - cursor set \${c%,*} \${c#*,} > /dev/null 2>&1
    sleep 1
    swaymsg seat - cursor press button1 > /dev/null 2>&1
    sleep 1
    swaymsg seat - cursor release button1 > /dev/null 2>&1
    sleep 5
done

grim $OUT/screen.png 2>/dev/null
swaymsg -t get_tree > $OUT/tree.json 2>/dev/null
sleep 1
swaymsg exit
INNEREOF
chmod +x "$INNER"

{ echo 'output * bg #2060C0 solid_color'; echo "exec $INNER"; } > "$OUT/sway.conf"

rm -rf "$RT"; mkdir -p "$RT"; chmod 700 "$RT"
export XDG_RUNTIME_DIR="$RT"
export WAYLAND_DISPLAY="$HOSTSOCK"
export WLR_BACKENDS=wayland
export WLR_RENDERER=pixman
export XDG_CURRENT_DESKTOP=sway

timeout $((RUN_FOR + 180)) dbus-run-session -- sway -c "$OUT/sway.conf" > "$OUT/sway.log" 2>&1

# Nobody could see or close a player that outlives its presenter.
sleep 6
echo "=== is the player still running after the session ended? ==="
left=0
for p in /proc/[0-9]*; do
    [ "$(readlink "$p/cwd" 2>/dev/null)" = "$(readlink -f "$PLAYER_DIR")" ] || continue
    left=1; echo "  LEFT RUNNING: $(tr '\0' ' ' < "$p/cmdline" | cut -c1-80)"; kill -9 "${p#/proc/}"
done
[ "$left" = 0 ] && echo "  NO"
echo
echo "=== the presenter and its compositor ==="
grep -aE "^\[(host|presenter)\]" "$OUT/presenter.log" 2>/dev/null | head -16
echo
echo "=== is any VIP-Sim window on the user's desktop? ==="
python3 - "$OUT/tree.json" <<'PYEOF'
import json, sys
try:
    t = json.load(open(sys.argv[1]))
except Exception as e:
    print("  (no tree: %s)" % e); raise SystemExit
found = []
def walk(n):
    if n.get("app_id") == "VIP-Sim" or (n.get("window_properties") or {}).get("class") == "VIP-Sim":
        found.append(n.get("rect"))
    for c in n.get("nodes", []) + n.get("floating_nodes", []):
        walk(c)
walk(t)
print("  " + (str(found) if found else "NONE -- the player lives in the presenter's compositor"))
PYEOF
echo
echo "=== capture and the effect surface ==="
PLOG0="$OUT/player.log"
[ -s "$PLOG0" ] || PLOG0="$XDG_CONFIG_HOME/unity3d/Zefwih/VIP-Sim/Player.log"
[ -s "$PLOG0" ] || PLOG0=~/.config/unity3d/Zefwih/VIP-Sim/Player.log
grep -aE "vipsim_capture|CaptureSurface|asking for" "$PLOG0" 2>/dev/null | tail -5
echo
echo "=== where does the player think the mouse is? ==="
# Unity writes to its own location when -logFile does not take; look in both.
PLOG="$OUT/player.log"
[ -s "$PLOG" ] || PLOG="$XDG_CONFIG_HOME/unity3d/Zefwih/VIP-Sim/Player.log"
[ -s "$PLOG" ] || PLOG=~/.config/unity3d/Zefwih/VIP-Sim/Player.log
grep -aoE "mouse \([0-9]+,[0-9]+\)" "$PLOG" 2>/dev/null | tail -2
grep -a "running inside the presenter" "$PLOG" 2>/dev/null | head -1
echo
echo "Screenshot and logs in $OUT"
