"""The one affine map of the program: golden-picture pixels -> camera pixels.

    px = a*x + b*y + tx
    py = c*x + d*y + ty

Port of Inspection/Transform2D.cs.
"""
from __future__ import annotations

import math
from dataclasses import dataclass

import numpy as np


@dataclass
class Transform2D:
    a: float = 1.0
    b: float = 0.0
    tx: float = 0.0
    c: float = 0.0
    d: float = 1.0
    ty: float = 0.0

    @staticmethod
    def identity() -> "Transform2D":
        return Transform2D()

    def to_pixel(self, x: float, y: float) -> tuple[float, float]:
        return self.a * x + self.b * y + self.tx, self.c * x + self.d * y + self.ty

    def matrix(self) -> np.ndarray:
        """The 2x3 matrix OpenCV warps with."""
        return np.array([[self.a, self.b, self.tx], [self.c, self.d, self.ty]], dtype=np.float64)

    @property
    def rotation_deg(self) -> float:
        return math.degrees(math.atan2(self.c, self.a))

    @property
    def scale(self) -> float:
        """Average scale of the map, ignoring rotation and mirroring."""
        return math.sqrt(abs(self.a * self.d - self.b * self.c))

    def inverse(self) -> "Transform2D":
        det = self.a * self.d - self.b * self.c
        if abs(det) < 1e-12:
            return Transform2D()
        a, b, c, d = self.d / det, -self.b / det, -self.c / det, self.a / det
        return Transform2D(a, b, -(a * self.tx + b * self.ty), c, d, -(c * self.tx + d * self.ty))

    @staticmethod
    def compose(outer: "Transform2D", inner: "Transform2D") -> "Transform2D":
        """Returns outer(inner(x))."""
        return Transform2D(
            a=outer.a * inner.a + outer.b * inner.c,
            b=outer.a * inner.b + outer.b * inner.d,
            tx=outer.a * inner.tx + outer.b * inner.ty + outer.tx,
            c=outer.c * inner.a + outer.d * inner.c,
            d=outer.c * inner.b + outer.d * inner.d,
            ty=outer.c * inner.tx + outer.d * inner.ty + outer.ty,
        )

    # ------------------------------------------------------------------ fitting

    @staticmethod
    def fit_similarity(src: list[tuple[float, float]], dst: list[tuple[float, float]]) -> "Transform2D":
        """Least-squares rotation + uniform scale + shift. A single pair gives a pure shift."""
        n = len(src)
        if n == 0:
            return Transform2D()
        s = np.asarray(src, dtype=np.float64)
        t = np.asarray(dst, dtype=np.float64)
        if n == 1:
            return Transform2D(tx=t[0, 0] - s[0, 0], ty=t[0, 1] - s[0, 1])

        # x' = p*x - q*y + tx ;  y' = q*x + p*y + ty
        rows = np.zeros((2 * n, 4))
        rhs = np.zeros(2 * n)
        rows[0::2] = np.column_stack([s[:, 0], -s[:, 1], np.ones(n), np.zeros(n)])
        rows[1::2] = np.column_stack([s[:, 1], s[:, 0], np.zeros(n), np.ones(n)])
        rhs[0::2] = t[:, 0]
        rhs[1::2] = t[:, 1]
        (p, q, tx, ty), *_ = np.linalg.lstsq(rows, rhs, rcond=None)
        return Transform2D(a=p, b=-q, tx=tx, c=q, d=p, ty=ty)

    @staticmethod
    def fit_affine(src: list[tuple[float, float]], dst: list[tuple[float, float]]) -> "Transform2D":
        """Least-squares full affine; falls back to a similarity when the system is too small or degenerate."""
        n = len(src)
        if n < 3:
            return Transform2D.fit_similarity(src, dst)
        s = np.asarray(src, dtype=np.float64)
        t = np.asarray(dst, dtype=np.float64)
        design = np.column_stack([s[:, 0], s[:, 1], np.ones(n)])
        if np.linalg.matrix_rank(design) < 3:
            return Transform2D.fit_similarity(src, dst)
        (a, b, tx), *_ = np.linalg.lstsq(design, t[:, 0], rcond=None)
        (c, d, ty), *_ = np.linalg.lstsq(design, t[:, 1], rcond=None)
        return Transform2D(a=a, b=b, tx=tx, c=c, d=d, ty=ty)
