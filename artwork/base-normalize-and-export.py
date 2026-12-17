"""Rebuild the Naiwa cursor set with consistent optical size, without distortion.

Usage:
    python normalize_and_export.py <original-repo-dir> <output-dir>

The visible-area target is 14,800 alpha pixels in a 256 px frame. Every state
is scaled uniformly only: the original aspect ratio and drawing are preserved.
The two narrow states (05, 13) are already almost full height, so the other
states are scaled down to their optical weight instead of stretching them.
All hotspots are remapped through the same uniform scale.
"""

from __future__ import annotations

import csv
import json
import math
import os
import shutil
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image


# Include 96 px because the current display runs at 200% scaling and Windows
# requests 96 px frames for a 48 px cursor base size.  Missing sizes make
# Windows silently fall back to a smaller frame instead of scaling smoothly.
SIZES = (32, 48, 64, 96, 128, 256)
TARGET_MASS = 14800.0
MASTER = 1024
SOLID_ALPHA = 128


def alpha_mass(img: Image.Image, size: int = 256) -> float:
    """Sum of alpha / 255, i.e. coverage in full-alpha pixels."""
    a = np.asarray(img.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA"))[:, :, 3]
    return float(a.astype(np.float64).sum() / 255.0)


def solid_bbox(img: Image.Image) -> tuple[int, int, int, int]:
    """Exclusive-end bounding box of pixels with alpha >= SOLID_ALPHA."""
    a = np.asarray(img.convert("RGBA"))[:, :, 3]
    ys, xs = np.nonzero(a >= SOLID_ALPHA)
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1


def render(im: Image.Image, sx: float, sy: float):
    """Resize around the canvas centre, returning the image and mapping info."""
    nw, nh = round(MASTER * sx), round(MASTER * sy)
    resized = im.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (MASTER, MASTER), (0, 0, 0, 0))
    dx, dy = round((MASTER - nw) / 2), round((MASTER - nh) / 2)
    box = (max(0, -dx), max(0, -dy), min(nw, MASTER - dx), min(nh, MASTER - dy))
    canvas.alpha_composite(resized.crop(box), (max(0, dx), max(0, dy)))
    return canvas, {"sx": sx, "sy": sy, "nw": nw, "nh": nh, "dx": dx, "dy": dy}


def inside_canvas(img: Image.Image) -> bool:
    x0, y0, x1, y1 = solid_bbox(img)
    return x0 >= 0 and y0 >= 0 and x1 <= MASTER and y1 <= MASTER


def normalize(im: Image.Image) -> tuple[Image.Image, dict]:
    w0 = alpha_mass(im)
    ratio = TARGET_MASS / w0
    # Strictly uniform scaling: never change the aspect ratio of the artwork.
    # Target is at the weight of the narrowest source states, so this only shrinks.
    s = min(1.0, math.sqrt(ratio))
    img, info = render(im, s, s)
    m = alpha_mass(img)
    # Correct tiny rounding/resampling drift, without going outside the canvas.
    for _ in range(12):
        if abs(m - TARGET_MASS) / TARGET_MASS < 0.0008:
            break
        ns = s * math.sqrt(TARGET_MASS / m)
        candidate, cinfo = render(im, ns, ns)
        if not inside_canvas(candidate):
            break
        nm = alpha_mass(candidate)
        if abs(nm - TARGET_MASS) >= abs(m - TARGET_MASS):
            break
        s, img, info, m = ns, candidate, cinfo, nm

    info = dict(info)
    info.update(
        {
            "w0": w0,
            "mass": m,
            "sx_eff": info["nw"] / MASTER,
            "sy_eff": info["nh"] / MASTER,
            "ratio": ratio,
        }
    )
    return img, info


def make_frame(img: Image.Image, size: int) -> bytes:
    rgba = np.array(img.resize((size, size), Image.Resampling.LANCZOS).convert("RGBA"))
    alpha = rgba[:, :, 3].copy()
    rgba[alpha == 0, :3] = 0
    bgra = rgba[:, :, [2, 1, 0, 3]][::-1].copy()   # bottom-up BGRA
    mask = np.packbits((alpha == 0).astype(np.uint8), axis=1)
    # DIB scanlines are padded to a 4-byte (32-bit) boundary. Sizes 32/64/128/256
    # are already aligned, but 48 px needs two zero padding bytes per row.
    row_bytes = ((size + 31) // 32) * 4
    if mask.shape[1] < row_bytes:
        mask = np.pad(mask, ((0, 0), (0, row_bytes - mask.shape[1])))
    mask = mask[::-1].copy()
    header = struct.pack(
        "<IiiHHIIiiII",
        40,
        size,
        size * 2,
        1,
        32,
        0,
        size * size * 4 + mask.nbytes,
        0,
        0,
        0,
        0,
    )
    return header + bgra.tobytes() + mask.tobytes()


def write_cur(path: Path, img: Image.Image, hotspot: tuple[float, float]) -> dict:
    """Write a 5-frame, multi-resolution CUR; hotspot is in 256-px coordinates."""
    frames = []
    for size in SIZES:
        hx = max(0, min(size - 1, round(hotspot[0] * size / 256.0)))
        hy = max(0, min(size - 1, round(hotspot[1] * size / 256.0)))
        frames.append((size, hx, hy, make_frame(img, size)))

    offset = 6 + 16 * len(frames)
    entries, body = [], bytearray()
    for size, hx, hy, data in frames:
        entries.append(
            struct.pack(
                "<BBBBHHII",
                0 if size == 256 else size,
                0 if size == 256 else size,
                0,
                0,
                hx,
                hy,
                len(data),
                offset,
            )
        )
        body += data
        offset += len(data)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack("<HHH", 0, 2, len(frames)) + b"".join(entries) + bytes(body))
    return {size: (hx, hy) for size, hx, hy, _ in frames}


def main(repo: Path, out: Path) -> None:
    repo = repo.resolve()
    out = out.resolve()
    manifest = json.loads((repo / "manifest.json").read_text(encoding="utf-8"))

    (out / "cursors").mkdir(parents=True, exist_ok=True)
    (out / "masters").mkdir(parents=True, exist_ok=True)
    (out / "preview").mkdir(parents=True, exist_ok=True)

    rows = []
    normalized = {}
    for state in manifest["states"]:
        master_path = repo / "cursor_assets" / "masters" / state["master"]
        im = Image.open(master_path).convert("RGBA")
        out_im, info = normalize(im)

        # Map the original hotspot through the exact resize+centre placement.
        hx0, hy0 = state["hotspot_256"]
        hx = (info["dx"] + (hx0 * 4) * info["sx_eff"]) / 4.0
        hy = (info["dy"] + (hy0 * 4) * info["sy_eff"]) / 4.0

        nm = out / "masters" / state["master"]
        out_im.save(nm, format="PNG", compress_level=6)
        save_im = Image.open(nm).convert("RGBA")
        saved = write_cur(
            out / "cursors" / state["file"], save_im, (hx, hy)
        )
        normalized[state["file"]] = {
            "image": out_im,
            "info": info,
            "hx": hx,
            "hy": hy,
            "saved_hotspots": saved,
        }
        rows.append(
            {
                "id": state["id"],
                "role": state["name_zh"],
                "file": state["file"],
                "mass_before_256": round(info["w0"], 1),
                "mass_after_256": round(info["mass"], 1),
                "scale_x": round(info["sx_eff"], 5),
                "scale_y": round(info["sy_eff"], 5),
                "hotspot_old_256": f"{hx0},{hy0}",
                "hotspot_new_256": f"{hx:.2f},{hy:.2f}",
            }
        )
        print(
            f"{state['id']:2d} {state['name_zh']:<7s} {info['w0']:7.0f} -> {info['mass']:7.0f}"
            f"  scale x{info['sx_eff']:.4f} y{info['sy_eff']:.4f}"
            f"  hotspot {hx0},{hy0} -> {hx:.2f},{hy:.2f}",
            flush=True,
        )

    with (out / "size-report.csv").open("w", encoding="utf-8-sig", newline="") as fh:
        writer = csv.DictWriter(fh, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)

    adjusted_manifest = json.loads(json.dumps(manifest, ensure_ascii=False))
    adjusted_manifest["static_cur_sizes"] = list(SIZES)
    adjusted_manifest["adjustment"] = {
        "description": "Uniform-scale optical-size normalization to equal visible alpha area (no stretching)",
        "target_visible_pixels_at_256": TARGET_MASS,
        "metric": "sum(alpha)/255 in a 256x256 frame",
        "notes": "All states keep their original aspect ratio and are scaled uniformly only. The narrower 05/13 states stay at their original optical weight; the other 15 states are scaled down to match. Hotspots were remapped through the same uniform scale.",
    }
    for state in adjusted_manifest["states"]:
        n = normalized[state["file"]]
        state["hotspot_256_original"] = state["hotspot_256"]
        state["hotspot_256"] = [round(n["hx"], 2), round(n["hy"], 2)]
        state["adjustment_scale"] = [
            round(n["info"]["sx_eff"], 5),
            round(n["info"]["sy_eff"], 5),
        ]
    (out / "manifest.json").write_text(
        json.dumps(adjusted_manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"\nWrote {out}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit("usage: normalize_and_export.py <original-repo-dir> <output-dir>")
    main(Path(sys.argv[1]), Path(sys.argv[2]))
