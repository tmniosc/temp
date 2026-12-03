"""Finds the film in the frame before anything is compared.

Port of Inspection/PrintAligner.cs. The same code serves TEACHING (films 2, 3... are aligned to the
golden before their ink is added) and INSPECTION (every film is aligned, then each region is pulled back).

    1  choose anchors      a grid over the golden, the patches with the most pattern
    2  coarse pass         every anchor searched on a 1200 px copy (ZNCC), score >= 0.35
    3  coarse map          median turn / scale / shift of every PAIR of anchors
    4  fine pass           full resolution, +-24 px window, score >= 0.50, sub-pixel peak
    5  fit                 similarity (3-5 anchors) or affine (>= 6), outliers dropped 3 times
    6  straighten          warp with the fit, measure once more, compose
    7  warp to golden      the frame redrawn in golden pixels (linear)
    8  local shift         (inspection only) each region matched again within +-8 px
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field

import cv2
import numpy as np

from .transform import Transform2D

Rect = tuple[int, int, int, int]          # x, y, w, h

COARSE_WIDTH = 1200          # width the coarse pass works at
GRID = 4                     # anchor grid of the coarse pass (adapted to the picture's shape)
COARSE_PATCH = 80            # patch size of the coarse pass, in pixels of the small copy
FINE_PATCH = 128             # patch size of the fine pass, in full-resolution pixels
FINE_SEARCH = 24             # how far the fine pass may move an anchor from the coarse answer
MIN_ANCHOR_SCORE = 0.35      # coarse pass
MIN_FINE_SCORE = 0.50        # fine pass: it reads a fraction of a pixel off the match
MIN_ANCHOR_CONTRAST = 6.0    # a flatter patch carries nothing to recognise
MIN_ANCHOR_SPACING = 80.0    # two anchors closer than this cannot say what the turn is
LOCAL_PATCH = 256            # patch that stands in for a big region when it is pulled back


@dataclass
class Anchor:
    """What happened to one anchor, kept so the steps can be drawn (debug.py)."""
    patch: Rect                             # where it was cut out of the golden (small copy in the coarse pass)
    found: tuple[float, float] | None       # top-left of the best match in the searched picture
    score: float = 0.0
    window: Rect | None = None              # fine pass: the search window in the frame
    status: str = ""                        # kept / low score / pinned / outlier / no match


@dataclass
class AlignResult:
    found: bool = False
    fine: bool = True                       # False: only the coarse pass found the film
    golden_to_frame: Transform2D = field(default_factory=Transform2D)
    score: float = 0.0                      # median of the anchor scores
    tried: int = 0
    used: int = 0
    message: str = ""
    residual: float = 0.0                   # median distance of the kept anchors from the fit, px
    # ---- the steps, for drawing
    k: float = 1.0                          # scale of the coarse copy
    coarse_anchors: list[Anchor] = field(default_factory=list)
    coarse_map: Transform2D | None = None
    fine_anchors: list[Anchor] = field(default_factory=list)
    first_fit: Transform2D | None = None    # the fit before the film was straightened
    second_anchors: list[Anchor] = field(default_factory=list)
    second_fit: Transform2D | None = None


# ---------------------------------------------------------------------- the whole film

def align(golden: np.ndarray, frame: np.ndarray) -> AlignResult:
    result = AlignResult()
    if golden.size == 0 or frame.size == 0:
        result.message = "No picture"
        return result

    k = min(1.0, COARSE_WIDTH / golden.shape[1])
    golden_small = _reduce(golden, k)
    frame_small = _reduce(frame, k)
    result.k = k

    # ---- 1 + 2: anchors on the small copy, each searched over the WHOLE small frame
    src, dst, scores = [], [], []
    for (x, y, w, h) in choose_anchors(golden_small, COARSE_PATCH):
        result.tried += 1
        hit = match(frame_small, golden_small[y:y + h, x:x + w])
        if hit is None:
            result.coarse_anchors.append(Anchor((x, y, w, h), None, 0.0, status="no match"))
            continue
        (fx, fy), score, _ = hit
        ok = score >= MIN_ANCHOR_SCORE
        result.coarse_anchors.append(Anchor((x, y, w, h), (fx, fy), score, status="kept" if ok else "low score"))
        if not ok:
            continue
        src.append((x + w * 0.5, y + h * 0.5))
        dst.append((fx + w * 0.5, fy + h * 0.5))
        scores.append(score)

    if len(src) < 2:
        result.message = f"The film was not recognised ({len(src)} of {result.tried} anchors found)"
        return result

    # ---- 3: the turn is read off the anchors in PAIRS and the median is taken: the print repeats (rows of
    # identical pads) and a small patch can honestly match the pad next door; such an anchor spoils only its pairs.
    coarse = coarse_similarity(src, dst)
    full = Transform2D(coarse.a, coarse.b, coarse.tx / k, coarse.c, coarse.d, coarse.ty / k)
    result.coarse_map = full

    # ---- 4 + 5: fine pass and fit
    fine = refine(golden, frame, full)
    fine.k, fine.coarse_anchors, fine.coarse_map = k, result.coarse_anchors, full
    if fine.found:
        fine.first_fit = fine.golden_to_frame
        # ---- 6: a turned patch is read a little off by template matching (the patch itself is not turned).
        # Once the film has been straightened there is no turn left to bias it: measure once more and compose.
        straight = warp_to_golden(frame, fine.golden_to_frame, golden.shape, True)
        second = refine(golden, straight, Transform2D.identity())
        fine.second_anchors = second.fine_anchors
        if second.found:
            fine.second_fit = second.golden_to_frame
            fine.golden_to_frame = Transform2D.compose(fine.golden_to_frame, second.golden_to_frame)
            fine.score = second.score
            fine.used = second.used
            fine.residual = second.residual
            fine.message = "Straightened and measured again: " + second.message
        return fine

    result.found = True
    result.fine = False
    result.golden_to_frame = full
    result.fine_anchors = fine.fine_anchors
    result.used = len(src)
    result.score = _median(scores)
    result.message = "Coarse alignment only - the fine pass found too few anchors"
    return result


def refine(golden: np.ndarray, frame: np.ndarray, coarse: Transform2D) -> AlignResult:
    """The same anchors at full resolution, in a small window, read to a fraction of a pixel."""
    result = AlignResult()
    gh, gw = golden.shape[:2]
    patch_size = max(48, min(FINE_PATCH, min(gw, gh) // 6))

    src, dst, scores, records = [], [], [], []
    for (x, y, w, h) in choose_anchors(golden, patch_size):
        half_x, half_y = w // 2, h // 2
        centre = (x + half_x, y + half_y)
        ex, ey = coarse.to_pixel(*centre)
        window = clamp((int(round(ex)) - half_x - FINE_SEARCH, int(round(ey)) - half_y - FINE_SEARCH,
                        w + 2 * FINE_SEARCH, h + 2 * FINE_SEARCH), frame.shape)
        if window is None or window[2] < w + FINE_SEARCH or window[3] < h + FINE_SEARCH:
            continue

        result.tried += 1
        wx, wy, ww, wh = window
        hit = match(frame[wy:wy + wh, wx:wx + ww], golden[y:y + h, x:x + w])
        if hit is None:
            result.fine_anchors.append(Anchor((x, y, w, h), None, 0.0, window, "no match"))
            continue
        (fx, fy), score, pinned = hit
        status = "pinned" if pinned else "low score" if score < MIN_FINE_SCORE else "kept"
        anchor = Anchor((x, y, w, h), (wx + fx, wy + fy), score, window, status)
        result.fine_anchors.append(anchor)
        if status != "kept":
            continue
        src.append(centre)
        dst.append((wx + fx + half_x, wy + fy + half_y))
        scores.append(score)
        records.append(anchor)

    if len(src) < 3:
        return result

    affine = len(src) >= 6
    t, used, residual, kept = fit_with_outliers_removed(src, dst, affine)
    for anchor, keep in zip(records, kept):
        if not keep:
            anchor.status = "outlier"
    result.found = True
    result.fine = True
    result.golden_to_frame = t
    result.used = used
    result.residual = residual
    result.score = _median(scores)
    result.message = (f"{'Affine' if affine else 'Similarity'} fit through {used} of {len(src)} anchors, "
                      f"{residual:.2f} px apart")
    return result


def warp_to_golden(frame: np.ndarray, golden_to_frame: Transform2D, golden_shape, ink_is_dark: bool) -> np.ndarray:
    """The frame redrawn as if the film lay exactly where the golden lies.

    Linear, not nearest: nearest DROPS a two pixel trace when it samples between two rows, which reads as a
    break that is not there. Outside the film the background colour is written (reads as missing print).
    """
    gh, gw = golden_shape[:2]
    return cv2.warpAffine(frame, golden_to_frame.matrix(), (gw, gh),
                          flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP,
                          borderMode=cv2.BORDER_CONSTANT, borderValue=255 if ink_is_dark else 0)


# ---------------------------------------------------------------------- one region

def local_shift(golden: np.ndarray, aligned: np.ndarray, roi: Rect, search: int):
    """How far one region still sits from the golden after the whole film was aligned.

    Returns ((dx, dy), score) or None.
    """
    inner = clamp(roi, golden.shape)
    if inner is None or inner[2] < 16 or inner[3] < 16:
        return None
    # A big region is not matched whole: its best-patterned patch stands in for it (same shift, ~50x cheaper).
    if inner[2] > LOCAL_PATCH * 5 // 4 or inner[3] > LOCAL_PATCH * 5 // 4:
        inner = best_patch(golden, inner, LOCAL_PATCH)

    ix, iy, iw, ih = inner
    window = clamp((ix - search, iy - search, iw + 2 * search, ih + 2 * search), aligned.shape)
    if window is None or window[2] <= iw or window[3] <= ih:
        return None
    wx, wy, ww, wh = window
    hit = match(aligned[wy:wy + wh, wx:wx + ww], golden[iy:iy + ih, ix:ix + iw])
    if hit is None:
        return None
    (fx, fy), score, _ = hit
    return (wx + fx - ix, wy + fy - iy), score


def best_patch(gray: np.ndarray, region: Rect, size: int) -> Rect:
    """Of the middle and the four quarters of a region, the patch with the most pattern in it."""
    rx, ry, rw, rh = region
    w, h = min(size, rw), min(size, rh)
    best, best_contrast = region, -1.0
    for fx, fy in ((0.5, 0.5), (0.25, 0.25), (0.75, 0.25), (0.25, 0.75), (0.75, 0.75)):
        cand = clamp((int(rx + fx * rw - w / 2.0), int(ry + fy * rh - h / 2.0), w, h), gray.shape)
        if cand is None:
            continue
        cx, cy, cw, ch = cand
        sd = float(np.std(gray[cy:cy + ch, cx:cx + cw]))
        if sd > best_contrast:
            best, best_contrast = cand, sd
    return best


# ---------------------------------------------------------------------- pieces

def choose_anchors(gray: np.ndarray, patch_size: int = COARSE_PATCH) -> list[Rect]:
    """A grid of patches over the picture, the ones with the most pattern first. Blank patches are left out."""
    h, w = gray.shape[:2]
    aspect = math.sqrt(w / max(1, h))
    grid_x = int(np.clip(round(GRID * aspect), 3, 8))
    grid_y = int(np.clip(round(GRID / aspect), 3, 8))
    cell_w, cell_h = w // grid_x, h // grid_y
    if cell_w <= patch_size or cell_h <= patch_size:
        patch_size = max(24, min(cell_w, cell_h) - 4)

    found = []
    for gy in range(grid_y):
        for gx in range(grid_x):
            patch = clamp((gx * cell_w + (cell_w - patch_size) // 2, gy * cell_h + (cell_h - patch_size) // 2,
                           patch_size, patch_size), gray.shape)
            if patch is None or patch[2] < 24 or patch[3] < 24:
                continue
            px, py, pw, ph = patch
            sd = float(np.std(gray[py:py + ph, px:px + pw]))
            if sd < MIN_ANCHOR_CONTRAST:
                continue
            found.append((sd, patch))
    found.sort(key=lambda f: -f[0])
    return [p for _, p in found]


def match(image: np.ndarray, templ: np.ndarray):
    """Where the template sits in the picture (ZNCC), to a fraction of a pixel.

    Returns ((x, y), score, pinned) or None. `pinned` = the peak lies against the edge of the search area,
    so the real place may be outside it: such a match is a guess.
    """
    ih, iw = image.shape[:2]
    th, tw = templ.shape[:2]
    if iw < tw or ih < th or float(np.std(templ)) < 1e-6:
        return None
    score_map = cv2.matchTemplate(image, templ, cv2.TM_CCOEFF_NORMED)
    score_map = np.nan_to_num(score_map, nan=0.0, posinf=0.0, neginf=0.0)
    _, best, _, (mx, my) = cv2.minMaxLoc(score_map)
    rows, cols = score_map.shape
    pinned = cols > 2 and rows > 2 and (mx == 0 or my == 0 or mx == cols - 1 or my == rows - 1)
    x = mx + _sub_pixel(score_map, mx, my, horizontal=True)
    y = my + _sub_pixel(score_map, mx, my, horizontal=False)
    return (x, y), float(best), pinned


def _sub_pixel(score_map: np.ndarray, x: int, y: int, horizontal: bool) -> float:
    """A parabola through the peak and its two neighbours: d = 0.5 (L - R) / (L - 2M + R)."""
    limit = score_map.shape[1] if horizontal else score_map.shape[0]
    at = x if horizontal else y
    if at <= 0 or at >= limit - 1:
        return 0.0
    if horizontal:
        left, mid, right = score_map[y, x - 1], score_map[y, x], score_map[y, x + 1]
    else:
        left, mid, right = score_map[y - 1, x], score_map[y, x], score_map[y + 1, x]
    den = float(left) - 2 * float(mid) + float(right)
    if abs(den) < 1e-9:
        return 0.0
    d = 0.5 * (float(left) - float(right)) / den
    return 0.0 if abs(d) > 1 else d


def fit_with_outliers_removed(src, dst, affine: bool):
    """Fit, throw out the anchors that disagree with the fit (> max(0.8, 2 x median)), fit again; 3 rounds."""
    kept = list(range(len(src)))                     # indices into src/dst still in the fit
    t = _fit(src, dst, affine)
    residual = 0.0
    for _ in range(3):
        residuals = []
        for i in kept:
            px, py = t.to_pixel(*src[i])
            residuals.append(math.hypot(px - dst[i][0], py - dst[i][1]))
        residual = _median(residuals)
        if len(kept) <= 3:
            break
        limit = max(0.8, residual * 2.0)
        nxt = [i for i, r in zip(kept, residuals) if r <= limit]
        if len(nxt) < 3 or len(nxt) == len(kept):
            break
        kept = nxt
        t = _fit([src[i] for i in kept], [dst[i] for i in kept], affine)
    mask = [i in set(kept) for i in range(len(src))]
    return t, len(kept), residual, mask


def _fit(src, dst, affine: bool) -> Transform2D:
    return Transform2D.fit_affine(src, dst) if affine and len(src) >= 6 else Transform2D.fit_similarity(src, dst)


def coarse_similarity(src, dst) -> Transform2D:
    """Turn, scale and shift as the MEDIAN of what every pair of anchors says (stands up to ~1/3 bad anchors)."""
    angles, scales = [], []
    for i in range(len(src)):
        for j in range(i + 1, len(src)):
            fx, fy = src[j][0] - src[i][0], src[j][1] - src[i][1]
            tx, ty = dst[j][0] - dst[i][0], dst[j][1] - dst[i][1]
            fl, tl = math.hypot(fx, fy), math.hypot(tx, ty)
            if fl < MIN_ANCHOR_SPACING or tl < 1:
                continue
            turn = math.atan2(ty, tx) - math.atan2(fy, fx)
            turn = (turn + math.pi) % (2 * math.pi) - math.pi
            angles.append(turn)
            scales.append(tl / fl)

    angle = _median(angles) if angles else 0.0
    scale = float(np.clip(_median(scales), 0.9, 1.1)) if scales else 1.0
    t = Transform2D(a=scale * math.cos(angle), b=-scale * math.sin(angle),
                    c=scale * math.sin(angle), d=scale * math.cos(angle))
    t.tx = _median([d[0] - (t.a * s[0] + t.b * s[1]) for s, d in zip(src, dst)])
    t.ty = _median([d[1] - (t.c * s[0] + t.d * s[1]) for s, d in zip(src, dst)])
    return t


def clamp(rect: Rect, shape) -> Rect | None:
    """Pulls a rectangle inside the picture; None when nothing is left of it."""
    x, y, w, h = rect
    height, width = shape[:2]
    x1, y1 = max(0, x), max(0, y)
    x2, y2 = min(width, x + w), min(height, y + h)
    if x2 - x1 < 1 or y2 - y1 < 1:
        return None
    return int(x1), int(y1), int(x2 - x1), int(y2 - y1)


def _reduce(src: np.ndarray, k: float) -> np.ndarray:
    if k >= 0.999:
        return src.copy()
    return cv2.resize(src, (0, 0), fx=k, fy=k, interpolation=cv2.INTER_AREA)


def _median(values) -> float:
    if len(values) == 0:
        return 0.0
    ordered = sorted(values)
    return float(ordered[len(ordered) // 2])
