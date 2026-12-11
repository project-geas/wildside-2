#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-only
"""The parity census: every footage checkpoint measured against the local longplay.

The longplay is a three-part video; the local copies are one clip per stretch of
it, each named for the minutes of the longplay it holds (longplay_00_15 covers
0 to 15 minutes, longplay_15_31_meria the 15th to the 31st minute, and so on).
The verifier measures one clip at a time and reports the checkpoints whose time
lies in it, so the census runs the verifier over every clip and merges the
reports: with one clip alone the checkpoints outside it are left unmeasured.

    python3 tools/longplay_census.py --captures test-results/longplay/captures \
        --out test-results/tmp/parity

The captures are the project's own pictures of the game at the moments the
manifest names, and they are read, never written, here. The table holds three
numbers a checkpoint is read by: the SSIM against the footage's own frame, the
same SSIM with the video's low pass over both pictures, and the footage's
agreement with itself a quarter of a second later (the ceiling the video allows
of that moment). A checkpoint at its ceiling has nothing of ours left in it.
"""
from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
from pathlib import Path

# The local clips and the second of the longplay each one starts at. The names
# give the minutes; the seconds are what the verifier needs.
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

VERIFIER = Path(__file__).with_name("longplay_verify.py")


def main() -> int:
    parser = argparse.ArgumentParser(description="Measure every footage checkpoint against the local longplay.")
    parser.add_argument("--video-dir", type=Path, default=Path("test-results/longplay/video"))
    parser.add_argument("--captures", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--step", type=float, default=0.25)
    parser.add_argument("--skip-existing", action="store_true", help="keep a clip's report when it is already there.")
    args = parser.parse_args()

    args.out.mkdir(parents=True, exist_ok=True)
    # The verifier keeps its candidate frames in a temporary directory; the
    # shared /tmp is often full, so the frames go beside the reports.
    scratch = args.out / "scratch"
    scratch.mkdir(parents=True, exist_ok=True)
    os.environ["TMPDIR"] = str(scratch.resolve())
    merged: dict[str, dict] = {}
    measured: dict[str, list[tuple[str, dict]]] = {}
    problems: list[tuple[str, dict]] = []
    for clip, offset in CLIPS:
        video = args.video_dir / f"{clip}.mp4"
        if not video.exists():
            print(f"[SKIP] {clip}: {video} is not there", file=sys.stderr)
            continue
        report = args.out / clip / "report.json"
        if args.skip_existing and report.exists():
            print(f"[KEEP] {clip}: the report is already there")
        else:
            print(f"[RUN ] {clip}: from {offset} s")
            result = subprocess.run([
                sys.executable, str(VERIFIER),
                "--video", str(video), "--video-offset", str(offset),
                "--captures", str(args.captures), "--out", str(args.out / clip),
                "--step", str(args.step),
            ])
            if result.returncode != 0:
                print(f"[FAIL] {clip}: the verifier returned {result.returncode}", file=sys.stderr)
                continue
        data = json.loads(report.read_text(encoding="utf-8"))
        for entry in data.get("results", []):
            # A clip reports the checkpoints outside it as out of range, and a
            # checkpoint whose window reaches over the edge of a clip is
            # measured by that clip too: the stretches of the longplay overlap
            # at a checkpoint's window, so one checkpoint can be measured twice.
            # The clip that holds the checkpoint's own time is the right one,
            # and it is the one whose match lies nearest the target.
            if entry.get("status") == "OUT_OF_RANGE":
                continue
            if entry.get("ssim") is None:
                problems.append((clip, entry))
                continue
            measured.setdefault(entry["id"], []).append((clip, entry))

    manifest = json.loads((Path("tests") / "longplay_manifest.json").read_text(encoding="utf-8"))
    order = {c["id"]: c["longplay_time_s"] for c in manifest["checkpoints"]}

    # A checkpoint measured by two clips keeps the measurement whose match lies
    # nearest its target: the clip that holds the target's own time. A
    # checkpoint that no clip could measure (no capture, a broken frame) keeps
    # the status the clip reported.
    for name, entries in measured.items():
        merged[name] = min(entries, key=lambda pair: (abs(pair[1].get("drift_s") or 0.0), -(pair[1].get("ssim") or 0.0)))[1]
    for clip, entry in problems:
        merged.setdefault(entry["id"], entry)

    counts: dict[str, int] = {}
    print()
    print(f"{'checkpoint':30s} {'suite':10s} {'status':8s} {'ssim':>6s} {'blur':>6s} {'ceil':>6s} {'drift':>7s} {'clips':>5s}  time")
    for checkpoint in sorted(merged, key=lambda name: order.get(name, 0.0)):
        entry = merged[checkpoint]
        status = entry.get("status", "?")
        counts[status] = counts.get(status, 0) + 1
        ssim = entry.get("ssim")
        blurred = entry.get("ssim_blurred")
        ceiling = entry.get("ceiling")
        drift = entry.get("drift_s")
        clips = len(measured.get(checkpoint, []))
        print(f"{checkpoint:30s} {entry.get('suite', ''):10s} {status:8s} "
              f"{(f'{ssim:.4f}' if ssim is not None else '-'):>6s} "
              f"{(f'{blurred:.4f}' if blurred is not None else '-'):>6s} "
              f"{(f'{ceiling:.4f}' if ceiling is not None else '-'):>6s} "
              f"{(f'{drift:+.2f}' if drift is not None else '-'):>7s} {clips:>5d}  {order.get(checkpoint, 0):.1f} s")
    print()
    print(f"{sum(counts.values())} checkpoints: " + ", ".join(f"{n} {s}" for s, n in sorted(counts.items())))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
