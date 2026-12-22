"""Measure the grain of the visual aura against the flash exemption of WCAG 2.3.1.

Usage: python tools/measure_flicker.py <gallery-out-dir> [px-per-degree]   (needs numpy and Pillow)

WCAG 2.2 exempts flashing that is "a fine, balanced, pattern such as white noise" with an
element size below 0.1 degree. The aura draws a new noise field several times a second, so
the exemption holds if, inside the ring,
  grain:   the noise loses its spatial correlation (r < 0.1) within 0.1 degree, and
  balance: the mean relative luminance of a 0.1 degree square changes by less than 0.1
           between two fields, the threshold of a general flash (95th percentile).
Reads 00_baseline.png and default_myTeichopsia.png, written by VipSimEffectGallery.
"""

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

LUMA = np.array([0.2126, 0.7152, 0.0722])


def luminance(path):
    rgb = np.asarray(Image.open(path).convert("RGB"), dtype=np.float64) / 255.0
    return np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4) @ LUMA


out = Path(sys.argv[1])
width = json.loads((out / "gallery.json").read_text())["width"]
# The gallery's geometry: a 53.1 cm wide screen at 60 cm.
ppd = float(sys.argv[2]) if len(sys.argv) > 2 else width / (2 * np.degrees(np.arctan(53.1 / 2 / 60.0)))
diff = luminance(out / "default_myTeichopsia.png") - luminance(out / "00_baseline.png")

side = max(1, int(np.floor(0.1 * ppd)))
h, w = (n // side * side for n in diff.shape)
blocks = diff[:h, :w].reshape(h // side, side, w // side, side)
inside = (np.abs(blocks) > 1e-3).mean(axis=(1, 3)) > 0.5
if not inside.any():
    sys.exit("no aura in the image")
means = blocks.mean(axis=(1, 3))[inside]

changed = np.abs(diff) > 1e-3
lags = []
for lag in range(1, 65):
    a, b = diff[:, :-lag], diff[:, lag:]
    m = changed[:, :-lag] & changed[:, lag:]
    lags.append(np.corrcoef(a[m], b[m])[0, 1])
grain = next((i + 1 for i, r in enumerate(lags) if abs(r) < 0.1), len(lags) + 1)

# Two fields are independent draws, so pairs of distant blocks stand in for one block twice.
rng = np.random.default_rng(1)
change = np.abs(means - rng.permutation(means))
p95 = np.quantile(change, 0.95)
area = inside.sum() * side * side / ppd**2

print(f"{ppd:.1f} px per degree, 0.1 degree = {0.1 * ppd:.1f} px, ring area {area:.0f} square degrees")
print(f"grain   {grain} px = {grain / ppd:.3f} degrees (limit 0.1), r at 1 px = {lags[0]:.2f}")
print(f"balance median {np.median(change):.3f}, 95th percentile {p95:.3f} (limit 0.1)")
ok = grain / ppd < 0.1 and p95 < 0.1
print("exempt as a fine, balanced pattern" if ok else "NOT exempt")
sys.exit(0 if ok else 1)
