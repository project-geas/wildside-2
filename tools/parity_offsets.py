#!/usr/bin/env python3
# SPDX-[[vault:v1:9379a168-c95f-4c21-8903-d7fc1bd3559e]]: AGPL-3.0-only
"""How far our picture sits from the footage's own frame, and what the move is worth.

The census measures each checkpoint against the footage's frame as it stands, so a
picture that is right in every way but a few columns off scores badly. This tool
slides our capture over the footage's frame (the video's own low pass over both,
so the recording's texture is not read as a difference) and reports the best place
and the score there, against the score in place. A big gain is a picture that is
off by so much; a small one is a picture that differs in content.

The measure is ffmpeg's own SSIM, the same one the census takes, so the score in
place here is the census's score and the gain is measured on one scale.

    python3 tools/parity_offsets.py --captures test-results/longplay/captures --out test-results/tmp/offsets
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

import numpy as np

CLIPS: list[tuple[str, int]] = [
    ("longplay_00_15", 0),
    ("longplay_15_31_meria", 15 * 60),
    ("longplay_31_37_brad_intro", 31 * 60),
    ("longplay_37_45_brad", 37 * 60),
    ("longplay_45_65_lilka", 45 * 60),
    ("longplay_65_74_lilka_intro", 65 * 60),
    ("longplay_74_82_lilka", 74 * 60),
    ("longplay_82_92_meria", 82 * 60),
    ("longplay_90_102_meria", 90 * 60),
]

BLUR = 1.5


def run(cmd: list[str]) -> subprocess.CompletedProcess:
    return subprocess.run(cmd, capture_output=True, check=False)


def read_gray(png: Path) -> np.ndarray:
    """The picture as ffmpeg reads it: gray, in its own rows and columns."""
    proc = run(["ffmpeg", "-v", "error", "-i", str(png), "-f", "rawvideo", "-pix_fmt", "gray", "-"])
    if proc.returncode != 0:
        raise RuntimeError(f"cannot read {png}: {proc.stderr.decode(errors='replace')}")
    data = np.frombuffer(proc.stdout, dtype=np.uint8)
    # The picture is 640x480 after normalisation; the size is read from the file
    # itself rather than assumed, so a capture of another shape is still read whole.
    size = run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
                "stream=width,height", "-of", "csv=p=0:s=x", str(png)]).stdout.decode().strip()
    width, height = (int(part) for part in size.split("x"))
    return data[: width * height].reshape(height, width).astype(np.float64)


def blur_png(src: Path, dst: Path, sigma: float) -> Path:
    run(["ffmpeg", "-y", "-v", "error", "-i", str(src), "-vf", f"gblur=sigma={sigma}", str(dst)])
    return dst


def shift(arr: np.ndarray, dx: int, dy: int) -> np.ndarray:
    """Move the picture, filling the vacated edge with the frame's own edge (no wrap)."""
    out = np.empty_like(arr)
    if dy >= 0:
        out[dy:, :] = arr[:-dy or None, :]
        out[:dy, :] = arr[0, :]
    else:
        out[:dy, :] = arr[-dy:, :]
        out[dy:, :] = arr[-1, :]
    if dx >= 0:
        out[:, dx:] = out[:, :-dx or None]
        out[:, :dx] = out[:, dx:dx + 1]
    else:
        out[:, :dx] = out[:, -dx:]
        out[:, dx:] = out[:, dx - 1:dx]
    return out


def ssim_map(a: np.ndarray, b: np.ndarray) -> float:
    """The mean SSIM over the picture, with ffmpeg's window and constants.

    ffmpeg's ssim filter uses an 8x8 window and the constants C1 = (0.01*255)^2,
    C2 = (0.03*255)^2, averaged over the picture's rows and columns.
    """
    c1 = (0.01 * 255) ** 2
    c2 = (0.03 * 255) ** 2

    def conv(img: np.ndarray) -> np.ndarray:
        """An 8x8 box filter over the picture, 'valid' at the edges as ffmpeg's is.

        The filter is separable, so it is done in two passes over a running sum:
        the whole sweep of offsets is measured this way, and the picture is far
        too big for a plain convolution at every position.
        """
        h, w = img.shape
        rows = np.cumsum(np.cumsum(np.pad(img, ((1, 0), (0, 0))), axis=0), axis=1)
        # The 8-row sum of each column, then the 8-column sum of those.
        vertical = rows[8:, :] - rows[:-8, :]
        return (vertical[:, 8:] - vertical[:, :-8]) / 64.0

    mu_a = conv(a)
    mu_b = conv(b)
    mu_aa = conv(a * a)
    mu_bb = conv(b * b)
    mu_ab = conv(a * b)
    va = mu_aa - mu_a * mu_a
    vb = mu_bb - mu_b * mu_b
    cov = mu_ab - mu_a * mu_b
    num = (2 * mu_a * mu_b + c1) * (2 * cov + c2)
    den = (mu_a ** 2 + mu_b ** 2 + c1) * (va + vb + c2)
    return float((num / den).mean())


def main() -> int:
    parser = argparse.ArgumentParser(description="Slide our capture over the footage's frame and report the best place.")
    parser.add_argument("--captures", type=Path, required=True)
    parser.add_argument("--video-dir", type=Path, default=Path("test-results/longplay/video"))
    parser.add_argument("--out", type=Path, default=Path("test-results/tmp/offsets"))
    parser.add_argument("--clip", default=None, help="Only this clip.")
    parser.add_argument("--only", default="", help="Only these checkpoints (comma separated).")
    parser.add_argument("--radius", type=int, default=24, help="How far to look, in pixels.")
    args = parser.parse_args()

    args.out.mkdir(parents=True, exist_ok=True)
    manifest = json.loads((Path("tests") / "longplay_manifest.json").read_text(encoding="utf-8"))
    checkpoints = manifest["checkpoints"]
    only_set = {x.strip() for x in args.only.split(",") if x.strip()}

    for clip, clip_start in CLIPS:
        if args.clip and clip != args.clip:
            continue
        video = args.video_dir / f"{clip}.mp4"
        if not video.exists():
            print(f"[SKIP] {clip}: no video")
            continue
        for cp in checkpoints:
            if only_set and cp["id"] not in only_set:
                continue
            target = cp["longplay_time_s"]
            if not (clip_start <= target <= clip_start + 900):
                continue
            capture = args.captures / cp["capture_file"]
            if not capture.exists():
                continue
            rel = target - clip_start
            ref_png = args.out / f"{cp['id']}_ref.png"
            # The footage's frame as the census reads it: the same crop the census
            # uses for this checkpoint's mode, scaled to the same 640x480.
            mode = cp.get("mode", "field")
            vf = ("crop='if(gt(iw/ih,1.5),round(ih*4/3),iw)':ih,scale=640:480:flags=bicubic"
                  if mode == "field" else
                  "crop='if(gt(iw/ih,1.4286),round(ih*4/3),iw)':ih,scale=640:480:flags=bicubic")
            # The reference frame is taken once: a seek that lands past the clip's
            # end writes no frame, and the measure has nothing to compare against,
            # so the checkpoint is left out and the sweep goes on.
            extracted = subprocess.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{rel:.3f}", "-i", str(video),
                                        "-vf", vf, "-frames:v", "1", str(ref_png)], check=False)
            if extracted.returncode != 0 or not ref_png.exists():
                print(f"[SKIP] {cp['id']}: the footage's frame at {rel:.3f} s was not read")
                ref_png.unlink(missing_ok=True)
                continue

            ours = read_gray(blur_png(capture, args.out / f"{cp['id']}_ours.png", BLUR))
            theirs = read_gray(blur_png(ref_png, args.out / f"{cp['id']}_theirs.png", BLUR))
            if ours.shape != theirs.shape:
                print(f"[SKIP] {cp['id']}: {ours.shape} against {theirs.shape}")
                continue

            in_place = ssim_map(ours, theirs)
            best = (in_place, 0, 0)
            for dy in range(-args.radius, args.radius + 1, 4):
                for dx in range(-args.radius, args.radius + 1, 4):
                    score = ssim_map(shift(ours, dx, dy), theirs)
                    if score > best[0]:
                        best = (score, dx, dy)
            cx, cy = best[1], best[2]
            for dy in range(cy - 4, cy + 5):
                for dx in range(cx - 4, cx + 5):
                    score = ssim_map(shift(ours, dx, dy), theirs)
                    if score > best[0]:
                        best = (score, dx, dy)
            gain = best[0] - in_place
            print(f"{cp['id']:32s} in place {in_place:.4f}  best {best[0]:.4f} at dx {best[1]:+d} dy {best[2]:+d}"
                  f"  (gain {gain:+.4f})")
            sys.stdout.flush()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
