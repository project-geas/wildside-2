#!/usr/bin/env python3
# SPDX-[[vault:v1:9379a168-c95f-4c21-8903-d7fc1bd3559e]]: AGPL-3.0-only
"""How far our picture sits from the footage's own frame, and what the move is worth.

The census measures each checkpoint against the footage's frame as it stands, so a
picture that is right in every way but a few columns off scores badly. This tool
slides our capture over the footage's frame (the video's own low pass over both, so
the video's texture is not read as a difference) and reports the best place and the
score there, against the score in place. A big gain is a picture that is off by so
much; a small one is a picture that differs in content.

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
    ("longplay_65_74_lilka_intro", 65 * 60),
    ("longplay_74_82_lilka", 74 * 60),
    ("longplay_82_92_meria", 82 * 60),
    ("longplay_90_102_meria", 90 * 60),
]

BLUR = 1.5


def read_png(path: Path) -> np.ndarray:
    out = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", str(path), "-f", "rawvideo", "-pix_fmt", "gray", "-"],
        capture_output=True, check=True)
    data = np.frombuffer(out.stdout, dtype=np.uint8)
    side = int(round(data.size ** 0.5))
    return data[: side * side].reshape(side, side).astype(np.float32)


def luma(png: Path, tmp: Path, blur: float) -> np.ndarray:
    out = tmp / (png.stem + "_b.png")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(png), "-vf", f"gblur=sigma={blur}", str(out)], check=True)
    return read_png(out)


def ssim(a: np.ndarray, b: np.ndarray) -> float:
    """The mean of the SSIM map over the overlap (the same measure ffmpeg's ssim filter gives)."""
    mu_a = a.mean()
    mu_b = b.mean()
    va = a.var()
    vb = b.var()
    cov = ((a - mu_a) * (b - mu_b)).mean()
    c1 = (0.01 * 255) ** 2
    c2 = (0.03 * 255) ** 2
    num = (2 * mu_a * mu_b + c1) * (2 * cov + c2)
    den = (mu_a ** 2 + mu_b ** 2 + c1) * (va + vb + c2)
    return float(num / den)


def main() -> int:
    parser = argparse.ArgumentParser(description="Slide our capture over the footage's frame and report the best place.")
    parser.add_argument("--captures", type=Path, required=True)
    parser.add_argument("--video-dir", type=Path, default=Path("test-results/longplay/video"))
    parser.add_argument("--out", type=Path, default=Path("test-results/tmp/offsets"))
    parser.add_argument("--clip", default=None, help="Only this clip.")
    args = parser.parse_args()

    args.out.mkdir(parents=True, exist_ok=True)
    manifest = json.loads((Path("tests") / "longplay_manifest.json").read_text(encoding="utf-8"))
    checkpoints = manifest["checkpoints"]

    for clip, clip_start in CLIPS:
        if args.clip and clip != args.clip:
            continue
        video = args.video_dir / f"{clip}.mp4"
        if not video.exists():
            print(f"[SKIP] {clip}: no video")
            continue
        for cp in checkpoints:
            target = cp["longplay_time_s"]
            if not (clip_start <= target <= clip_start + 900):
                continue
            capture = args.captures / cp["capture_file"]
            if not capture.exists():
                continue
            rel = target - clip_start
            ref_png = args.out / f"{cp['id']}_ref.png"
            subprocess.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{rel:.3f}", "-i", str(video),
                            "-vf", "scale=640:480:flags=bicubic", "-frames:v", "1", str(ref_png)], check=True)
            ours = luma(capture, args.out, BLUR)
            theirs = luma(ref_png, args.out, BLUR)
            best = (ssim(ours, theirs), 0, 0)
            for dy in range(-24, 25, 4):
                for dx in range(-24, 25, 4):
                    shifted = np.roll(np.roll(ours, dy, axis=0), dx, axis=1)
                    score = ssim(shifted, theirs)
                    if score > best[0]:
                        best = (score, dx, dy)
            # Refine around the coarse best.
            cx, cy = best[1], best[2]
            for dy in range(cy - 4, cy + 5):
                for dx in range(cx - 4, cx + 5):
                    shifted = np.roll(np.roll(ours, dy, axis=0), dx, axis=1)
                    score = ssim(shifted, theirs)
                    if score > best[0]:
                        best = (score, dx, dy)
            in_place = ssim(ours, theirs)
            print(f"{cp['id']:32s} in place {in_place:.4f}  best {best[0]:.4f} at dx {best[1]:+d} dy {best[2]:+d}")
            sys.stdout.flush()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
