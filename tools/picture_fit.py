#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-only
"""The field picture's projection, fitted against the footage's own rows.

The field's 3D picture is drawn with a perspective camera: a field point stands at
``column = 160 + H * (right . (p - focus)) / depth`` and at ``row = (H * (down . (p - focus)) /
depth + L / 2) * 240 / L``, where H is the projection distance, L the lines the picture is
drawn on and the angles the camera's own (the pitch, the yaw and the distance). The columns
are the same whatever L is, so a feature's column fixes the depth and its row fixes the
pitch and the vertical scale.

This tool fits the pitch and the projection distance from the footage's own places: the
points it is given are a field point and the row and the column the footage shows it at.
The fit is a search over the pitch and the projection distance, and it reports the
residual, so a fit that does not hold is visible.

    python3 tools/picture_fit.py --point 64,0,144:188.5,42 --point 16,-16,144:144,32.5

The points are the field's own: a room's marker, a sprite's foot point or a corner of the
room's mesh. The columns and the rows are on the 320 by 240 grid the footage shows.
"""
from __future__ import annotations

import argparse
import math
from dataclasses import dataclass


@dataclass(frozen=True)
class Point:
    """One field point and where the footage shows it, on the 320 by 240 grid."""

    x: float
    y: float
    z: float
    column: float
    row: float


def axes(pitch_units: int, yaw_units: int) -> tuple[tuple[float, float, float], tuple[float, float, float], tuple[float, float, float]]:
    """The camera's right, down and forward axes in field space, for a pitch and a yaw."""
    pitch = pitch_units * math.tau / 4096
    yaw = yaw_units * math.tau / 4096
    right = (math.cos(yaw), 0.0, math.sin(yaw))
    forward0 = (-math.sin(yaw), 0.0, math.cos(yaw))
    down = tuple(math.cos(pitch) * (1.0 if i == 1 else 0.0) + forward0[i] * -math.sin(pitch) for i in range(3))
    forward = tuple(math.sin(pitch) * (1.0 if i == 1 else 0.0) + forward0[i] * math.cos(pitch) for i in range(3))
    return right, down, forward


def project(point: Point, focus: tuple[float, float, float], pitch: int, yaw: int, h: float,
            lines: int = 224, screen: int = 240, columns: int = 320, distance: float = 512.0) -> tuple[float, float]:
    """Where the point stands on the 320 by 240 grid, for the camera given."""
    right, down, forward = axes(pitch, yaw)
    dx = point.x - focus[0]
    dy = point.y - focus[1]
    dz = point.z - focus[2]
    depth = forward[0] * dx + forward[1] * dy + forward[2] * dz + distance
    column = h * (right[0] * dx + right[1] * dy + right[2] * dz) / depth + columns * 0.5
    row = (h * (down[0] * dx + down[1] * dy + down[2] * dz) / depth + lines * 0.5) * screen / lines
    return column, row


def fit(points: list[Point], focus: tuple[float, float, float], yaw: int = 0,
        pitches: range = range(256, 1025, 4), projections: range = range(256, 1025, 4)) -> tuple[float, int, int]:
    """The pitch and the projection distance that best fit the points, and the residual.

    The residual is the sum of the squares of the differences of the columns and the rows, so a
    fit that does not hold is visible in the number.
    """
    best = (float("inf"), 0, 0)
    for pitch in pitches:
        for h in projections:
            error = 0.0
            for point in points:
                column, row = project(point, focus, pitch, yaw, h)
                error += (column - point.column) ** 2 + (row - point.row) ** 2
            if error < best[0]:
                best = (error, pitch, h)
    return best


def parse(text: str) -> Point:
    """A point of the form ``x,y,z:column,row``."""
    where, shown = text.split(":")
    x, y, z = (float(v) for v in where.split(","))
    column, row = (float(v) for v in shown.split(","))
    return Point(x, y, z, column, row)


def main() -> int:
    parser = argparse.ArgumentParser(description="Fit the field picture's projection to the footage's places.")
    parser.add_argument("--point", action="append", default=[], metavar="X,Y,Z:COLUMN,ROW",
                        help="a field point and where the footage shows it; may be given more than once")
    parser.add_argument("--focus", default="0,0,0", help="the camera's focus, in field units")
    parser.add_argument("--yaw", type=int, default=0, help="the camera's yaw, in 4096ths of a turn")
    args = parser.parse_args()
    if not args.point:
        parser.error("give at least one --point")
    focus = tuple(float(v) for v in args.focus.split(","))
    points = [parse(p) for p in args.point]
    error, pitch, h = fit(points, focus, args.yaw)
    print(f"the fit: the pitch {pitch}, the projection distance {h}, the residual {error:.2f}")
    for point in points:
        column, row = project(point, focus, pitch, args.yaw, h)
        print(f"  the point ({point.x}, {point.y}, {point.z}): the footage at ({point.column}, {point.row}), "
              f"the fit at ({column:.1f}, {row:.1f})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
