#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-only
"""Compare Project Wild 2 rendered captures against a retail US Wild Arms 2 longplay video.

Extracts candidate frames around each checkpoint's timestamp from a local longplay
video with ffmpeg, aligns to the best-matching frame by SSIM within the configured
search window, generates 3-panel side-by-side + amplified-diff PNGs and a sorted
contact sheet, and writes report.json + report.md.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import Any


SSIM_RE = re.compile(r"All:([0-9.]+)")
PSNR_RE = re.compile(r"average:([0-9.]+|inf)")


def run_cmd(cmd: list[str]) -> subprocess.CompletedProcess[str]:
    return subprocess.run(cmd, capture_output=True, text=True, check=False)


def probe_video(video: Path) -> dict[str, Any]:
    proc = run_cmd([
        "ffprobe",
        "-v", "error",
        "-select_streams", "v:0",
        "-show_entries", "stream=width,height,r_frame_rate,duration",
        "-show_entries", "format=duration",
        "-of", "json",
        str(video),
    ])
    if proc.returncode != 0:
        raise RuntimeError(f"ffprobe failed on {video}: {proc.stderr.strip()}")
    data = json.loads(proc.stdout)
    stream = data["streams"][0]
    dur_str = stream.get("duration") or data.get("format", {}).get("duration") or "0"
    rate = stream.get("r_frame_rate", "30/1")
    if "/" in rate:
        num, den = rate.split("/", 1)
        fps = float(num) / float(den) if float(den) else 30.0
    else:
        fps = float(rate)
    return {
        "width": int(stream["width"]),
        "height": int(stream["height"]),
        "duration": float(dur_str),
        "fps": rate,
        "frames_a_second": fps,
    }


def detect_pillarbox_crop(video: Path, sample_time: float) -> str | None:
    """Detect pure-black pillarbox bars (e.g. 16:9 YouTube capture of 4:3 PS1)."""
    proc = run_cmd([
        "ffmpeg",
        "-hide_banner",
        "-ss", f"{sample_time:.2f}",
        "-i", str(video),
        "-t", "1.0",
        "-vf", "cropdetect=limit=16:round=2:reset=0",
        "-f", "null",
        "-",
    ])
    matches = re.findall(r"crop=(\d+:\d+:\d+:\d+)", proc.stderr)
    return matches[-1] if matches else None


def build_crop_filter(mode: str, info: dict[str, Any], detected_crop: str | None, custom_crop: str | None) -> str:
    if custom_crop:
        return f"crop={custom_crop},scale=640:480:flags=bicubic"
    w, h = info["width"], info["height"]
    # Reference longplay (Oy7DPXxUS_w) is 686x480 (1028x720 at 1.5x):
    # - hires (title art): 640x480 centered with 23px (34px @ 720p) black side bars, the 4:3 picture of the
    #   title screen, which is the screen's own 320 columns at 3 pixels a column
    # - field/battle/menu: the frame is the screen, its 320 columns at 3.2 pixels, so the whole frame is
    #   the screen and is scaled whole (the menus fill it as the field scenes do)
    #
    # The recording's field frames are the game's own 320 by 240 screen, not stretched: the camp's tent stands
    # 0.1955 of the recording's width and 0.1953 of ours, and the message window's marble band stands at the
    # screen's rows 166 to 227 in both (the longplay at 256.8 s against our capture of the same moment). So the
    # frame is scaled whole, as the field scenes are.
    #
    # The detected crop is not used for them: cropdetect reads a dark corner of the picture as a black bar
    # (the camp's ruins at the top left, for one) and would cut the screen's own picture away. Only the hires
    # title art has the black side bars the crop is for.
    screen_w = int(round(h * 4 / 3))
    if mode == "hires" and w / max(h, 1) > 1.38:
        target_w = min(screen_w, w)
        offset_x = max(0, (w - target_w) // 2)
        return f"crop={target_w}:{h}:{offset_x}:0,scale=640:480:flags=bicubic"
    if mode == "field":
        return "scale=640:480:flags=bicubic"
    if detected_crop:
        return f"crop={detected_crop},scale=640:480:flags=bicubic"
    return "scale=640:480:flags=bicubic"


def normalize_capture(src: Path, dst: Path) -> None:
    # If the capture viewport is wider than 4:3 (e.g., 1280x720 with centered 960x720 4:3 content),
    # center-crop to 4:3 before scaling to 640x480.
    vf = "crop='if(gt(iw/ih,1.5),round(ih*4/3),iw)':ih,scale=640:480:flags=bicubic"
    proc = run_cmd([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", str(src),
        "-vf", vf,
        str(dst),
    ])
    if proc.returncode != 0:
        raise RuntimeError(f"failed to normalize {src}: {proc.stderr.strip()}")


def measure_ssim_psnr(ref_png: Path, test_png: Path, region: list[int] | None = None) -> tuple[float, float]:
    if region:
        rx, ry, rw, rh = region
        # A filter output label can only be consumed once, so the cropped frames are split before both measures.
        vf = f"[0:v]crop={rw}:{rh}:{rx}:{ry},split=2[r1][r2];[1:v]crop={rw}:{rh}:{rx}:{ry},split=2[t1][t2];[r1][t1]ssim;[r2][t2]psnr"
    else:
        vf = "[0:v][1:v]ssim;[0:v][1:v]psnr"
    proc = run_cmd([
        "ffmpeg", "-hide_banner",
        "-i", str(ref_png),
        "-i", str(test_png),
        "-lavfi", vf,
        "-f", "null", "-",
    ])
    ssim_m = SSIM_RE.search(proc.stderr)
    psnr_m = PSNR_RE.search(proc.stderr)
    ssim = float(ssim_m.group(1)) if ssim_m else 0.0
    if psnr_m:
        psnr = 99.9 if psnr_m.group(1) == "inf" else float(psnr_m.group(1))
    else:
        psnr = 0.0
    return ssim, psnr


def measure_blurred_ssim(ref_png: Path, test_png: Path, tmp: Path, sigma: float) -> float:
    """The SSIM of the two pictures with the video's own low pass over both of them.

    The footage is a recording of a screen, so its picture is softer than the disc's own dither:
    the dithered screens (the menus, the windows) are measured against a reference the video has
    already blurred. The same blur goes over both pictures, so the measure stays a comparison of
    the two and the raw score is still the one the verdict is taken from.
    """
    if sigma <= 0:
        return 0.0
    blurred = []
    for src in (ref_png, test_png):
        out = tmp / (src.stem + "_blur.png")
        proc = run_cmd([
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
            "-i", str(src), "-vf", f"gblur=sigma={sigma}", str(out),
        ])
        if proc.returncode != 0:
            return 0.0
        blurred.append(out)
    ssim, _ = measure_ssim_psnr(blurred[0], blurred[1])
    return ssim


def footage_ceiling(video: Path, clip_start: float, t_target: float, vf: str, tmp: Path, step: float) -> float:
    """The footage's own agreement with itself a quarter of a second later.

    The video is a recording, and it is not a clean one: it resamples, it compresses and it holds
    its own frames still only so far. Two of its frames a quarter of a second apart are the best
    two pictures of the same moment the footage can give, so their agreement is the ceiling the
    video allows of a checkpoint: a capture that scores near it is as close to the retail as this
    recording can show.
    """
    frames = []
    for index, moment in enumerate((t_target, t_target + step)):
        out = tmp / f"ceiling_{index}.png"
        proc = run_cmd([
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
            "-ss", f"{moment - clip_start:.3f}", "-i", str(video),
            "-frames:v", "1", "-vf", vf, str(out),
        ])
        if proc.returncode != 0:
            return 0.0
        frames.append(out)
    ssim, _ = measure_ssim_psnr(frames[0], frames[1])
    return ssim


def make_side_by_side(ref_png: Path, test_png: Path, out_png: Path) -> None:
    # 3-panel 1920x480: Retail | Project Wild 2 | Amplified 3x Difference
    lavfi = (
        "[0:v]format=rgb24,split=2[r1][r2];"
        "[1:v]format=rgb24,split=2[t1][t2];"
        "[r2][t2]blend=all_mode=difference,lutrgb=r='clip(val*3,0,255)':g='clip(val*3,0,255)':b='clip(val*3,0,255)'[d];"
        "[r1][t1][d]hstack=inputs=3"
    )
    proc = run_cmd([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", str(ref_png),
        "-i", str(test_png),
        "-lavfi", lavfi,
        str(out_png),
    ])
    if proc.returncode != 0:
        raise RuntimeError(f"failed to generate side-by-side {out_png}: {proc.stderr.strip()}")


def make_contact_sheet(panels: list[Path], out_png: Path) -> None:
    if not panels:
        return
    cols = 2
    rows = math.ceil(len(panels) / cols)
    inputs: list[str] = []
    for p in panels:
        inputs.extend(["-i", str(p)])
    # Scale each 3-panel strip to 960x240 so the sheet stays compact and legible.
    scale_chains = [f"[{i}:v]scale=960:240:flags=bicubic[s{i}]" for i in range(len(panels))]
    # Pad odd count with a black tile.
    total = cols * rows
    if len(panels) < total:
        scale_chains.append("color=c=black:s=960x240:d=1[pad]")
    labels = [f"[s{i}]" for i in range(len(panels))] + ["[pad]"] * (total - len(panels))
    layout = "|".join(f"{(i % cols) * 960}_{(i // cols) * 240}" for i in range(total))
    lavfi = ";".join(scale_chains) + f";{''.join(labels)}xstack=inputs={total}:layout={layout}"
    run_cmd([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        *inputs,
        "-lavfi", lavfi,
        "-frames:v", "1",
        str(out_png),
    ])


def main() -> int:
    parser = argparse.ArgumentParser(description="Verify Project Wild 2 captures against a retail longplay.")
    parser.add_argument("--video", required=True, type=Path, help="Local longplay video file (.mp4/.mkv/.webm)")
    parser.add_argument("--video-offset", type=float, default=0.0, help="Start timestamp (seconds) of the video clip in the full longplay")
    parser.add_argument("--manifest", type=Path, default=Path("tests/longplay_manifest.json"))
    parser.add_argument("--captures", required=True, type=Path, help="Directory containing Project Wild 2 capture subdirectories")
    parser.add_argument("--out", required=True, type=Path, help="Output directory for side-by-side PNGs and report")
    parser.add_argument("--only", default="", help="Comma-separated checkpoint IDs to evaluate")
    parser.add_argument("--step", type=float, default=0.25, help="Candidate frame sample interval in seconds")
    parser.add_argument("--ssim-pass", type=float, default=0.85, help="Minimum SSIM to mark PASS automatically")
    parser.add_argument("--workers", type=int, default=8, help="Candidates scored at once")
    parser.add_argument("--blur", type=float, default=1.5, help="The video's own low pass, in pixels, for the second score")
    args = parser.parse_args()

    if not args.video.exists():
        print(f"ERROR: video not found: {args.video}", file=sys.stderr)
        return 2

    manifest = json.loads(args.manifest.read_text(encoding="utf-8"))
    checkpoints = manifest["checkpoints"]
    only_set = {x.strip() for x in args.only.split(",") if x.strip()}
    if only_set:
        checkpoints = [c for c in checkpoints if c["id"] in only_set]

    info = probe_video(args.video)
    clip_start = args.video_offset
    clip_end = args.video_offset + info["duration"]
    detected_crop = detect_pillarbox_crop(args.video, min(30.0, max(1.0, info["duration"] * 0.1)))

    out_dir = args.out
    sbs_dir = out_dir / "side_by_side"
    sbs_dir.mkdir(parents=True, exist_ok=True)

    results: list[dict[str, Any]] = []
    with tempfile.TemporaryDirectory(prefix="wa2-longplay-") as tmp_str:
        tmp = Path(tmp_str)
        for cp in checkpoints:
            cp_id = cp["id"]
            capture_path = args.captures / cp["capture_file"]
            t_target = float(cp["longplay_time_s"])
            window = float(cp.get("search_window_s", 2.0))
            mode = cp.get("mode", "field")

            entry: dict[str, Any] = {
                "id": cp_id,
                "suite": cp.get("suite", ""),
                "capture_file": cp["capture_file"],
                "target_s": t_target,
                "notes": cp.get("notes", ""),
            }

            if not capture_path.exists():
                entry["status"] = "MISSING_CAPTURE"
                results.append(entry)
                print(f"[MISS] {cp_id}: {capture_path} not found")
                continue

            if t_target < clip_start - window or t_target > clip_end + window:
                entry["status"] = "OUT_OF_RANGE"
                results.append(entry)
                print(f"[SKIP] {cp_id}: {t_target:.2f}s outside clip [{clip_start:.1f}s, {clip_end:.1f}s]")
                continue

            norm_cap = tmp / f"{cp_id}_cap.png"
            normalize_capture(capture_path, norm_cap)

            rel_start = max(0.0, (t_target - window) - clip_start)
            rel_end = min(info["duration"], (t_target + window) - clip_start)
            span = max(args.step, rel_end - rel_start)
            cand_dir = tmp / cp_id
            cand_dir.mkdir(parents=True, exist_ok=True)

            # Every candidate is one of the video's own frames: the input seek lands on the frame after the
            # window's start and every n-th frame is kept (the video is 60 frames a second), so a candidate sits at
            # its own time to the frame. The fps filter would not do that: it starts its slots at the keyframe the
            # seek landed on, and its candidates ended up a tenth of a second late (the footage's band wipe, which
            # grows 80 rows a tenth of a second, was measured against the wrong frame).
            skip = max(1, int(round(args.step * info["frames_a_second"])))
            vf = f"select='not(mod(n\\,{skip}))'," + build_crop_filter(mode, info, detected_crop, cp.get("crop"))
            proc = run_cmd([
                "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
                "-ss", f"{rel_start:.3f}",
                "-i", str(args.video),
                "-t", f"{span + args.step * 0.5:.3f}",
                "-vf", vf,
                "-fps_mode", "passthrough",
                str(cand_dir / "cand_%04d.png"),
            ])
            cands = sorted(cand_dir.glob("cand_*.png"))
            if proc.returncode != 0 or not cands:
                entry["status"] = "EXTRACT_ERROR"
                entry["error"] = proc.stderr.strip()
                results.append(entry)
                print(f"[ERR ] {cp_id}: frame extraction failed")
                continue

            # The first frame the seek landed on: the frame after the window's start (the seek keeps the frames
            # from the target on), so a candidate is that frame plus its own step.
            first_frame = (math.floor(rel_start * info["frames_a_second"]) + 1) / info["frames_a_second"]
            best_ssim = -1.0
            best_psnr = 0.0
            best_cand = cands[0]
            best_time = clip_start + first_frame

            # The candidates are scored in parallel: each is an independent ffmpeg run, and the
            # census walks the eight clips of the longplay, so the wall clock of the whole run is
            # what decides whether a checkpoint is measured again after a change.
            scored = list(ThreadPoolExecutor(max_workers=args.workers).map(
                lambda pair: (pair[0], measure_ssim_psnr(pair[1], norm_cap)), list(enumerate(cands))))
            for idx, (ssim, psnr) in scored:
                if ssim > best_ssim:
                    best_ssim = ssim
                    best_psnr = psnr
                    best_cand = cands[idx]
                    best_time = clip_start + first_frame + idx * args.step

            blurred_ssim = measure_blurred_ssim(best_cand, norm_cap, tmp, args.blur)
            ceiling = footage_ceiling(args.video, clip_start, t_target, vf, tmp, args.step)

            region_metrics: dict[str, dict[str, float]] = {}
            for rname, rect in (cp.get("regions") or {}).items():
                r_ssim, r_psnr = measure_ssim_psnr(best_cand, norm_cap, rect)
                region_metrics[rname] = {"ssim": round(r_ssim, 4), "psnr": round(r_psnr, 2)}

            sbs_path = sbs_dir / f"{cp_id}.png"
            make_side_by_side(best_cand, norm_cap, sbs_path)

            threshold = float(cp.get("ssim_pass", args.ssim_pass))
            status = "PASS" if best_ssim >= threshold else ("REVIEW" if best_ssim >= 0.70 else "FAIL")
            entry.update({
                "status": status,
                "ssim": round(best_ssim, 4),
                "ssim_blurred": round(blurred_ssim, 4),
                "ceiling": round(ceiling, 4),
                "psnr": round(best_psnr, 2),
                "matched_s": round(best_time, 2),
                "drift_s": round(best_time - t_target, 2),
                "regions": region_metrics,
                "side_by_side": str(sbs_path),
            })
            results.append(entry)
            print(f"[{status:4s}] {cp_id:30s} SSIM={best_ssim:.4f} PSNR={best_psnr:5.2f}dB @ {best_time:6.2f}s (drift {best_time - t_target:+.2f}s)")

    evaluated = [r for r in results if "ssim" in r]
    evaluated.sort(key=lambda r: r["ssim"])
    sheet_path = out_dir / "contact_sheet.png"
    if evaluated:
        make_contact_sheet([Path(r["side_by_side"]) for r in evaluated], sheet_path)

    summary = {
        "video": str(args.video),
        "video_info": info,
        "detected_crop": detected_crop,
        "total": len(results),
        "evaluated": len(evaluated),
        "pass": sum(1 for r in results if r["status"] == "PASS"),
        "review": sum(1 for r in results if r["status"] == "REVIEW"),
        "fail": sum(1 for r in results if r["status"] == "FAIL"),
        "missing": sum(1 for r in results if r["status"] == "MISSING_CAPTURE"),
        "out_of_range": sum(1 for r in results if r["status"] == "OUT_OF_RANGE"),
        "mean_ssim": round(sum(r["ssim"] for r in evaluated) / len(evaluated), 4) if evaluated else 0.0,
        "results": results,
    }
    (out_dir / "report.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")

    lines = [
        "# Longplay Verification Report",
        "",
        f"- **Video**: `{args.video}` ({info['width']}x{info['height']}, {info['duration']:.1f}s, crop `{detected_crop or 'none'}`)",
        f"- **Evaluated**: {summary['evaluated']} / {summary['total']} — **PASS**: {summary['pass']}, **REVIEW**: {summary['review']}, **FAIL**: {summary['fail']}, **MEAN SSIM**: {summary['mean_ssim']:.4f}",
        "",
        "| Checkpoint | Status | SSIM | PSNR (dB) | Target (s) | Matched (s) | Drift (s) | Notes |",
        "| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |",
    ]
    for r in sorted(results, key=lambda x: x.get("ssim", 2.0)):
        if "ssim" in r:
            lines.append(
                f"| `{r['id']}` | **{r['status']}** | {r['ssim']:.4f} | {r['psnr']:.2f} | {r['target_s']:.2f} | {r['matched_s']:.2f} | {r['drift_s']:+.2f} | {r['notes']} |"
            )
        else:
            lines.append(f"| `{r['id']}` | {r['status']} | — | — | {r['target_s']:.2f} | — | — | {r['notes']} |")
    (out_dir / "report.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"\nReport written to {out_dir / 'report.md'} (mean SSIM {summary['mean_ssim']:.4f})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
