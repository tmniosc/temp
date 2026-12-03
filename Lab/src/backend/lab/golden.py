"""The taught picture and how sure the model is about each of its pixels.

Port of Inspection/GoldenTemplate.cs.

    first film   -> becomes the golden: its grey picture, the Otsu threshold and the ink polarity
    every other  -> aligned to the golden FIRST (aligner.align + warp_to_golden), then only its INK MASK is
                    added to a running sum. The golden picture itself stays the first film (an average of
                    several films would be a blur).

    InkProb    share of taught films that had ink at each pixel, 0..255
    InkAlways  ink in (nearly) every film: what MUST be printed. Eroded by one pixel where the ink is thick
               enough (the outermost pixel lands differently on every film); thin ink is kept whole.
    InkEver    ink in at least one film: where ink is ALLOWED to be
    InkThin    the part of the certain ink only 1-3 px wide (fine traces), always judged at 1 px tolerance
"""
from __future__ import annotations

from pathlib import Path

import cv2
import numpy as np

# The defaults of a golden's three levels (the C# program's constants); LabTeach sets them per model.
ALWAYS_LEVEL = 250     # ink in at least this share (of 255) of the taught films counts as certain ink
NEVER_LEVEL = 6        # ink in less than this share counts as certain background
THIN_CORE = 1.5        # a stroke whose middle is no further than this from its edge is thin (kept whole)
LEGACY_THIN = False    # True: the rule before the fix of 2026-10-29 (every stroke's rim counted as thin)


class GoldenTemplate:
    def __init__(self):
        self.gray = np.zeros((0, 0), np.uint8)
        self.ink_prob = np.zeros((0, 0), np.uint8)
        self.ink_always = np.zeros((0, 0), np.uint8)
        self.ink_ever = np.zeros((0, 0), np.uint8)
        self.ink_thin = np.zeros((0, 0), np.uint8)
        self.threshold = 128
        self.ink_is_dark = True
        self.taught_count = 0
        self.always_level = ALWAYS_LEVEL       # InkProb from which ink is certain (InkAlways)
        self.ever_level = NEVER_LEVEL          # InkProb from which ink is allowed (InkEver)
        self.thin_core = THIN_CORE             # px: a stroke this thin from its middle to its edge is kept whole
        self._sum: np.ndarray | None = None

    @property
    def ready(self) -> bool:
        return self.gray.size > 0

    @property
    def shape(self):
        return self.gray.shape

    # ------------------------------------------------------------------ teaching

    @staticmethod
    def from_frame(gray: np.ndarray, force_ink_dark: bool | None = None) -> "GoldenTemplate":
        """The first good film: it becomes the golden and sets the ink threshold and the polarity."""
        g = GoldenTemplate()
        g.gray = gray.copy()
        # Otsu splits film from ink; which side is the ink is decided by area (print covers less than film).
        th, dark = cv2.threshold(g.gray, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
        g.threshold = int(round(th))
        dark_pixels = int(cv2.countNonZero(dark))
        g.ink_is_dark = force_ink_dark if force_ink_dark is not None else dark_pixels * 2 < g.gray.size

        g._sum = (g.mask(g.gray) / 255.0).astype(np.float32)
        g.taught_count = 1
        g._rebuild()
        return g

    def accumulate(self, aligned_gray: np.ndarray) -> None:
        """Another good film, ALREADY ALIGNED to the golden. Only the certainty map moves."""
        if self._sum is None or aligned_gray.shape != self.gray.shape:
            return
        self._sum += (self.mask(aligned_gray) / 255.0).astype(np.float32)
        self.taught_count += 1
        self._rebuild()

    def set_levels(self, always: int | None = None, ever: int | None = None, thin_core: float | None = None) -> None:
        """Where InkAlways, InkEver and InkThin are cut from InkProb; the maps are cut again."""
        if always is not None:
            self.always_level = int(always)
        if ever is not None:
            self.ever_level = int(ever)
        if thin_core is not None:
            self.thin_core = float(thin_core)
        if self.ink_prob.size:
            self._rebuild_masks()

    @property
    def levels(self) -> dict:
        return {"always": self.always_level, "ever": self.ever_level, "thin_core": self.thin_core}

    def mask(self, gray: np.ndarray) -> np.ndarray:
        """Ink mask of a picture, with the golden's own threshold and polarity (255 = ink)."""
        mode = cv2.THRESH_BINARY_INV if self.ink_is_dark else cv2.THRESH_BINARY
        _, m = cv2.threshold(gray, self.threshold, 255, mode)
        return m

    def _rebuild(self) -> None:
        self.ink_prob = np.clip(np.rint(self._sum * (255.0 / self.taught_count)), 0, 255).astype(np.uint8)
        self._rebuild_masks()

    def _rebuild_masks(self) -> None:
        self.ink_ever = np.where(self.ink_prob >= self.ever_level, 255, 0).astype(np.uint8)
        parts = self.thin_parts()
        self.ink_always = cv2.bitwise_or(parts["eroded"], parts["thin"])
        self.ink_thin = parts["thin"]

    def thin_parts(self) -> dict:
        """The pieces InkAlways and InkThin are made of, kept apart so a lesson can draw them."""
        certain = np.where(self.ink_prob >= self.always_level, 255, 0).astype(np.uint8)

        # A trace two pixels wide HAS no core: eroding it leaves nothing, and a break in nothing cannot be
        # reported. So ink is eroded only where it is thick enough to spare a pixel; thinner ink is kept whole.
        # Thin is decided per STROKE: the core is the ink deeper than thin_core from its edge (the distance
        # counts to the centre of the nearest film pixel, half a pixel past the edge), the core grown by 2 px is
        # the thick ink with its rim, and thin is what is left. (Before the fix of 2026-10-29 the test was
        # "distance <= thin_core" per pixel: that is the rim of EVERY stroke, and InkAlways came out equal to
        # the certain ink. LEGACY_THIN = True brings that back, to compare.)
        distance = cv2.distanceTransform(certain, cv2.DIST_L2, 3)
        core = np.where(distance > self.thin_core + 0.5, 255, 0).astype(np.uint8)
        thick = cv2.dilate(core, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
        if LEGACY_THIN:
            thin = np.where((distance <= self.thin_core) & (certain > 0), 255, 0).astype(np.uint8)
        else:
            thin = cv2.subtract(certain, thick)
        eroded = cv2.erode(certain, cv2.getStructuringElement(cv2.MORPH_CROSS, (3, 3)))
        return {"certain": certain, "core": core, "thick": thick, "thin": thin, "eroded": eroded}

    # ------------------------------------------------------------------ disk

    def save(self, folder: Path) -> None:
        folder.mkdir(parents=True, exist_ok=True)
        cv2.imwrite(str(folder / "golden.png"), self.gray)
        cv2.imwrite(str(folder / "inkprob.png"), self.ink_prob)

    @staticmethod
    def load(folder: Path, threshold: int, ink_is_dark: bool, taught: int, levels: dict | None = None) -> "GoldenTemplate | None":
        gray = cv2.imread(str(folder / "golden.png"), cv2.IMREAD_GRAYSCALE)
        if gray is None:
            return None
        g = GoldenTemplate()
        g.gray, g.threshold, g.ink_is_dark, g.taught_count = gray, threshold, ink_is_dark, max(1, taught)
        prob = cv2.imread(str(folder / "inkprob.png"), cv2.IMREAD_GRAYSCALE)
        g.ink_prob = prob if prob is not None and prob.shape == gray.shape else g.mask(gray)
        g._sum = (g.ink_prob.astype(np.float32) * (g.taught_count / 255.0))
        levels = levels or {}
        g.set_levels(levels.get("always"), levels.get("ever"), levels.get("thin_core"))   # cuts the maps
        return g
