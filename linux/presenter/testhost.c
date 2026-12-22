// Tests the nested compositor in host.c with a real Wayland client, without a display server:
// the host serves a socket of its own and a child process connects to it as the player does.
//
// Usage: build/testhost   (exit code 0 when every check passes)

#define _GNU_SOURCE   // memfd_create
#include "host.h"

#include <poll.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/wait.h>
#include <unistd.h>
#include <wayland-client.h>

#include "xdg-shell-client-protocol.h"

static struct wl_compositor *compositor;
static struct wl_shm        *shm;
static struct xdg_wm_base   *wm;
static struct wl_output     *output;
static int out_w, out_h, top_w, top_h, configures, answered;

static void check(bool ok, const char *what)
{
    printf("[testhost] %s  %s\n", ok ? "ok  " : "FAIL", what);
    fflush(stdout);
    if (!ok) _exit(1);
}

static void on_global(void *d, struct wl_registry *r, uint32_t name, const char *i, uint32_t v)
{
    (void)d; (void)v;
    if (!strcmp(i, "wl_compositor")) compositor = wl_registry_bind(r, name, &wl_compositor_interface, 4);
    if (!strcmp(i, "wl_shm"))        shm = wl_registry_bind(r, name, &wl_shm_interface, 1);
    if (!strcmp(i, "xdg_wm_base"))   wm = wl_registry_bind(r, name, &xdg_wm_base_interface, 1);
    if (!strcmp(i, "wl_output"))     output = wl_registry_bind(r, name, &wl_output_interface, 2);
}
static void on_global_remove(void *d, struct wl_registry *r, uint32_t n) { (void)d; (void)r; (void)n; }
static const struct wl_registry_listener registry_listener = { on_global, on_global_remove };

static void on_geometry(void *d, struct wl_output *o, int32_t x, int32_t y, int32_t pw, int32_t ph,
                        int32_t s, const char *mk, const char *md, int32_t t)
{ (void)d; (void)o; (void)x; (void)y; (void)pw; (void)ph; (void)s; (void)mk; (void)md; (void)t; }
static void on_mode(void *d, struct wl_output *o, uint32_t f, int32_t w, int32_t h, int32_t r)
{ (void)d; (void)o; (void)f; (void)r; out_w = w; out_h = h; }
static void on_done(void *d, struct wl_output *o) { (void)d; (void)o; }
static void on_scale(void *d, struct wl_output *o, int32_t f) { (void)d; (void)o; (void)f; }
static const struct wl_output_listener output_listener = {
    .geometry = on_geometry, .mode = on_mode, .done = on_done, .scale = on_scale };

static void on_toplevel(void *d, struct xdg_toplevel *t, int32_t w, int32_t h, struct wl_array *s)
{ (void)d; (void)t; (void)s; top_w = w; top_h = h; }
static void on_close(void *d, struct xdg_toplevel *t) { (void)d; (void)t; }
static const struct xdg_toplevel_listener toplevel_listener = { .configure = on_toplevel, .close = on_close };

static void on_surface(void *d, struct xdg_surface *s, uint32_t serial)
{ (void)d; xdg_surface_ack_configure(s, serial); configures++; }
static const struct xdg_surface_listener surface_listener = { on_surface };

static void on_frame(void *d, struct wl_callback *cb, uint32_t t)
{ (void)d; (void)t; wl_callback_destroy(cb); answered++; }
static const struct wl_callback_listener frame_listener = { on_frame };

static int client(const char *socket)
{
    alarm(10);   // a check that waits for an event which never comes ends here
    struct wl_display *dpy = wl_display_connect(socket);
    check(dpy != NULL, "a client connects");
    struct wl_registry *reg = wl_display_get_registry(dpy);
    wl_registry_add_listener(reg, &registry_listener, NULL);
    wl_display_roundtrip(dpy);
    check(compositor && shm && wm && output, "every global the player needs is there");
    wl_output_add_listener(output, &output_listener, NULL);
    wl_display_roundtrip(dpy);
    check(out_w == 64 && out_h == 32, "the output has the overlay's size");

    struct wl_surface *s = wl_compositor_create_surface(compositor);
    struct xdg_surface *xs = xdg_wm_base_get_xdg_surface(wm, s);
    xdg_surface_add_listener(xs, &surface_listener, NULL);
    struct xdg_toplevel *top = xdg_surface_get_toplevel(xs);
    xdg_toplevel_add_listener(top, &toplevel_listener, NULL);
    wl_display_roundtrip(dpy);
    check(configures == 1 && top_w == 64 && top_h == 32, "the window is configured to the same size");

    int size = 64 * 32 * 4, fd = memfd_create("testhost", 0);
    check(fd >= 0 && ftruncate(fd, size) == 0, "shared memory");
    uint32_t *px = mmap(NULL, (size_t)size, PROT_READ | PROT_WRITE, MAP_SHARED, fd, 0);
    for (int i = 0; i < 64 * 32; i++) px[i] = 0x80FF0000u;   // red, half transparent, straight alpha
    struct wl_shm_pool *pool = wl_shm_create_pool(shm, fd, size);
    struct wl_buffer *buf = wl_shm_pool_create_buffer(pool, 0, 64, 32, 64 * 4, WL_SHM_FORMAT_ARGB8888);

    // Two requests before one commit, as SDL and EGL make them side by side.
    wl_callback_add_listener(wl_surface_frame(s), &frame_listener, NULL);
    wl_callback_add_listener(wl_surface_frame(s), &frame_listener, NULL);
    wl_surface_attach(s, buf, 0, 0);
    wl_surface_commit(s);
    wl_display_roundtrip(dpy);
    check(answered == 2, "every frame callback is answered");

    while (configures < 2 && wl_display_dispatch(dpy) >= 0) { }
    check(top_w == 80 && top_h == 40 && out_w == 80 && out_h == 40,
          "a new overlay size reaches the output and the window");

    // Leaves with a request open: the host has to clean up after it.
    wl_surface_frame(s);
    wl_display_flush(dpy);
    wl_display_disconnect(dpy);
    return 0;
}

int main(void)
{
    char dir[] = "/tmp/testhost-XXXXXX";
    if (!mkdtemp(dir)) return 1;
    setenv("XDG_RUNTIME_DIR", dir, 1);

    vipsim_host_set_output_size(64, 32);
    const char *socket = vipsim_host_start();
    check(socket != NULL, "the host starts");
    fflush(stdout);

    pid_t pid = fork();
    if (pid == 0) _exit(client(socket));

    bool resized = false;
    int status = 0;
    while (waitpid(pid, &status, WNOHANG) == 0) {
        struct pollfd p = { .fd = vipsim_host_fd(), .events = POLLIN };
        poll(&p, 1, 20);
        vipsim_host_dispatch();
        const void *data; int32_t w, h; uint32_t stride;
        if (!resized && vipsim_host_frame(&data, &w, &h, &stride)) {
            check(w == 64 && h == 32 && *(const uint32_t *)data == 0x80800000u,
                  "the frame arrives with premultiplied alpha");
            vipsim_host_set_output_size(80, 40);
            vipsim_host_flush();
            resized = true;
        }
    }
    // The hangup takes a few turns of the event loop to arrive. The host frees the window and
    // its open callback then, under the address sanitizer.
    for (int i = 0; i < 5; i++) {
        struct pollfd p = { .fd = vipsim_host_fd(), .events = POLLIN };
        poll(&p, 1, 20);
        vipsim_host_dispatch();
    }
    check(WIFEXITED(status) && WEXITSTATUS(status) == 0, "the client finished");
    vipsim_host_stop();
    rmdir(dir);
    return 0;
}
