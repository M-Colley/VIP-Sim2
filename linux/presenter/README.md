# VIP-Sim Wayland presenter — Phase 1 spike

A ~250-line Wayland client that exists to answer three questions before any effort goes
into frame transport. It does **not** talk to Unity; a spike that also had to move frames
could not tell you which half was broken.

The design it is testing is in [docs/LINUX_PORT.md](../../docs/LINUX_PORT.md).

## The three questions

1. **Can we get a layer surface on the overlay layer, covering the whole output?**
   Unity's own window cannot become one — a Wayland surface's role is fixed at creation
   and SDL creates an `xdg_toplevel` — so the overlay has to be a separate process.
2. **Does per-pixel alpha reach the compositor?** Alpha is load-bearing in VIP-Sim: on
   Windows a wrong alpha channel looks exactly like a dead effect, which cost three rounds
   of misdiagnosis. It has to be proven here, not assumed.
3. **Does an empty input region give click-through?** If so, Linux gets it for free at the
   compositor level, without the `WS_EX_TRANSPARENT` juggling and focus races Windows needs.

## Building

```bash
sudo apt install build-essential libwayland-dev wayland-protocols
./build.sh
```

`wayland-scanner` generates the client stubs from the protocol XML, so nothing generated
is committed. `xdg-shell.xml` comes from the system `wayland-protocols` package — the
layer-shell protocol's `get_popup` references `xdg_popup`, so its interface table has to
be linked in even though the spike never creates a popup.

## Running

```bash
./build/vipsim-presenter
```

Exit codes: `0` drew successfully, `1` could not connect or was refused, **`2` the
compositor does not implement `zwlr_layer_shell_v1`** — which is an answer, not a failure.

You should see a full-screen pattern of five horizontal bands at 100%, 75%, 50%, 25% and
0% alpha over a colour ramp, inside a 2px white frame. If the bands show progressively
more of the desktop behind them, per-pixel alpha works. If they look uniform, it does not.
The white frame proves the surface really covers the whole output. Clicks should pass
straight through to whatever is underneath.

Buffers are `ARGB8888`, which Wayland defines as **premultiplied** — each colour channel
is scaled by its own alpha. Forgetting that yields a washed-out overlay that looks almost
right, the same class of mistake as the alpha squaring found on Windows.

## Where it runs

| Compositor | Layer shell | |
|---|---|---|
| KWin, Sway, Hyprland, labwc, niri, COSMIC, Wayfire | yes | the presenter works |
| GNOME / Mutter | **no** | exits 2 — see LINUX_PORT.md |
| WSLg | **no** | exits 2 — verified on this machine |

WSLg's compositor exposes 18 globals and no `zwlr_layer_shell_v1`, so the presenter cannot
be exercised against WSLg directly. Develop in WSL, run inside a **nested** compositor:

```bash
sudo apt install sway
sway            # opens as a window inside WSLg
# then, from a terminal inside that sway session:
./build/vipsim-presenter
```

## Status

**All three questions are answered yes.** Verified 2026-08-18 in a nested Sway 1.11
session under WSLg, software renderer, background set to solid `#1030C0`:

```
[presenter] compositor offers zwlr_layer_shell_v1 v4
[presenter] configured: 1280x720
[presenter] drew alpha test pattern; input region is empty (click-through)
```

![alpha verified](alpha-verified-sway.png)

1. **Layer surface: yes.** Anchored to all four edges, the compositor configured it at the
   full output size, and the 2px white frame is visible on all four edges of the capture.
2. **Per-pixel alpha: yes.** The five bands show the blue background through progressively
   more — opaque at the top, fully transparent at the bottom. If alpha were being dropped
   the bands would look uniform. This is the result the whole design depends on.
3. **Click-through: the empty input region was accepted** without protocol error. Not the
   same as observing a click land underneath, which needs a second window to click into,
   so treat this one as *very likely* rather than proven.

Also verified: against **WSLg** the presenter reports the missing protocol and exits 2
rather than crashing or hanging, which is the behaviour GNOME users will get.

Still unverified: behaviour on a real distro against KWin or GNOME, and anything involving
Unity — the spike does not touch it.

## Phase 3: frame transport — done and verified

VIP-Sim's frames now reach the layer surface. Three pieces:

| | |
|---|---|
| `vipsim_shm.h` | the whole interface: one header struct in one shared segment |
| `libvipsim_present.so` | producer side, loaded by Unity. No Wayland dependency at all |
| `vipsim-presenter` | owns the layer surface, presents whatever the producer publishes |

The producer writes pixels then bumps a sequence number; the presenter watches it and
presents. There is no lock, deliberately: a torn frame is harmless and 16ms from being
replaced, whereas a hung producer holding a lock would stall the compositor callback loop
and freeze an overlay covering the whole desktop.

Verified 2026-08-19 in nested Sway, background `#104020`:

```
[presenter] no VIP-Sim frames yet; showing the alpha test pattern.
[presenter] configured: 1280x720
[presenter] attached to VIP-Sim: 640x360, stride 2560
[presenter] input region = panel rect (interactive)
```

- **Frames arrive.** Two screenshots a second apart differ, so the moving pattern really
  is crossing the process boundary rather than a first frame having stuck.
- **Alpha survives the transport.** The producer's half-transparent ground shows the
  compositor's green through it; the opaque disc does not.
- **Hot attach works.** The presenter was already running and showing the test pattern
  when the producer started, and picked it up without a restart.
- **The input region switches**, which is the Wayland answer to `infoState` /
  `tutorialState`: outside the panel rectangle the compositor never routes input here.

`testproducer` stands in for Unity against the same library, so what was tested is the
real path rather than a mock of it.

## Phase 2: capture — done and verified

`libvipsim_capture.so` takes the place of VIP-Sim's window list. On Wayland there is
nothing to enumerate: a client cannot see, list or read another client's surface, which is
the security model working rather than a gap to route around. Instead the portal shows the
compositor's own picker, the user hands over one source, and a PipeWire node carries the
frames. `LinuxCapture.cs` is the Unity end, uploading BGRA straight into a `Texture2D`.

Unlike the overlay, **this works on GNOME**, since the portal is supported everywhere and
layer-shell is not.

What is verified here: it compiles and links against real GLib and PipeWire headers, all
seven ABI symbols are exported, and on a machine with no portal it reports exactly that,
in two seconds, and returns — rather than hanging on a DBus call that will never be
answered. That last behaviour is the one a user with an unusual setup actually meets:

```
[vipsim_capture] xdg-desktop-portal with a ScreenCast backend is not available
                 (...ServiceUnknown: The name org.freedesktop.portal.Desktop was not
                 provided by any .service files). Screen capture needs one.
```

`build/testhost` checks the nested compositor with a real client: globals, window size, premultiplied
alpha, frame callbacks and a change of the display size. It needs no display server, and CI runs it.

The streaming path is verified too, by `./run-capture-test.sh`. It stands up the whole
stack — session bus, PipeWire, WirePlumber, `xdg-desktop-portal` and its wlroots backend
— inside a nested Sway session, with `chooser_type=none` so the picker resolves to the
only output and nobody has to be at the keyboard:

```
$ ./run-capture-test.sh 10
  format settled: 1280x720
  t= 1s  frames=1 (0 blank)  state=streaming  centre BGRA=20 30 a0 ff
  t= 2s  frames=2 (0 blank)  state=streaming  centre BGRA=50 30 20 ff
  ...
11 distinct frames in 10 seconds (1280x720), 0 of them blank
last non-blank frame: 100.0% non-zero bytes, mean 123.8
```

The pixels are the evidence, not the frame count. The harness repaints the background
between `#A03020` and `#203050`, and the captured centre pixel alternates `20 30 a0` and
`50 30 20` in step with it — the same two colours, BGRA. The dumped frame is 99.97% the
expected colour, the rest being the status bar. A frame counter on its own proves only
that bytes moved; it cannot tell live content from a buffer of zeros, which is why the
run counts blank frames separately and reports the last one that had something in it.

Three things had to be right, and each failed in a way that reported no error:

- **Map the buffers by hand.** `PW_STREAM_FLAG_MAP_BUFFERS` maps with the protection
  implied by the data flags, and xdg-desktop-portal-wlr sets only `MAPPABLE` — neither
  `READABLE` nor `WRITABLE` — so the mapping came back `PROT_NONE`: a plausible,
  page-aligned address that segfaults on the first byte.
- **Request `MemFd` only.** A `MemPtr` address belongs to the producer's process and is a
  pointer into nothing on this side of the boundary.
- **Skip chunks of size 0.** wlroots emits them around a renegotiation. Copying one
  publishes a black frame and counts it as delivered, so the capture looks alive and shows
  nothing.

Still outstanding: a real GPU (this runs on the pixman software renderer), and KWin.

## Where the libraries have to go

Unity looks for a `[DllImport("vipsim_present")]` in **`<player>_Data/Plugins/x86_64/`**,
not beside the executable. Copying them next to the binary silently fails with
"not found", which cost a debugging round here. For a packaged build they belong in
`Assets/Plugins/x86_64/` in the Unity project, so Unity includes them itself.

## Phase 4: dmabuf — probed, deliberately not implemented

The presenter now binds `zwp_linux_dmabuf_v1` when offered and reports the formats and
modifiers the compositor accepts. That is as far as this can honestly go here, and the
probe is what established why:

```
[presenter] dmabuf: not offered here; wl_shm is the only path.
```

Nested Sway on the software renderer does not advertise the protocol at all — not "I
cannot allocate a buffer", but the compositor never offers it, because there is no GPU
behind it. The container has no `/dev/dri` and no `udmabuf` kernel module either, so a
dmabuf cannot be created by any route.

Writing the import path anyway would put a few hundred lines of protocol code in the tree
that had never once run, and a first dmabuf attempt usually renders black for exactly the
reasons a probe like this exists to rule out. On a machine with a GPU the probe prints the
accepted ARGB8888 modifiers, which is the information the import path must be written
against, and the remaining work is then: export Unity's texture as a dmabuf through a
native rendering plugin, pass the fd, and build a `wl_buffer` from it on this side.

## Next

1. **Run `testcapture` on a real desktop** — the cheapest way to turn the paragraph above
   from unverified into verified.
2. **dmabuf** — `zwp_linux_dmabuf_v1` on both sides, to drop the CPU copies. Needed for
   4K at rate; the current path copies twice per frame each way.
3. **The global cursor** — Wayland does not let a client read the pointer, deliberately.
   Still open; webcam gaze may simply be the default on this platform.
