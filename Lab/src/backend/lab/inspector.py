"""Judges a printed film against its golden. Port of Inspection/PrintInspector.cs.

    1  ALIGN              aligner.align + warp_to_golden: everything after this is in golden pixels
    2  PULL EACH REGION   aligner.local_shift: each region matched again within +-local_search_px
    3  COMPARE            with a tolerance, not pixel by pixel:
                              missing = InkAlways - dilate(film ink, tol)
                              extra   = film ink  - dilate(InkEver,  tol)
                          fine traces (InkThin) are always read at 1 px
    4  NAME WHAT IS LEFT  blobs; count the golden's connected pieces with the blob taken out:
                              more pieces -> Open, fewer -> Missing, same -> Void
                              extra ink touching two pieces -> Short, otherwise Spot
    +  whole region       masked correlation -> NoMatch ; ink ratio -> InkLow / InkHigh
    +  background sweep   extra ink on the blank film between the regions
"""
from __future__ import annotations

import time

import cv2
import numpy as np

from . import aligner, regions
from .golden import GoldenTemplate
from .model import PrintModel, PrintRoi, RoiLimits
from .result import WEIGHT, Defect, DefectCode, InspectionResult, RoiResult

MIN_MATCH_CONTRAST = 6.0    # a golden region flatter than this has no pattern for the match score to read
MATCH_GROW_PX = 2           # the match score reads the region's shape grown by its tolerance and this: its outline too


def inspect(frame: np.ndarray, model: PrintModel) -> InspectionResult:
    result = InspectionResult()
    golden = model.golden
    if golden is None or not golden.ready:
        result.reason = "This model has no golden picture yet"
        return result

    t0 = time.perf_counter()
    align = aligner.align(golden.gray, frame)
    result.locate_ms = (time.perf_counter() - t0) * 1000
    result.align = align

    if not align.found:
        result.reason = align.message
        r = RoiResult("Film", passed=False, code=DefectCode.NOT_FOUND, reason=align.message)
        r.defects.append(Defect(DefectCode.NOT_FOUND, "Film", 0, 0, 0, 0, 0))
        result.rois.append(r)
        return result

    result.located = True
    t0 = time.perf_counter()
    aligned = aligner.warp_to_golden(frame, align.golden_to_frame, golden.shape, golden.ink_is_dark)
    result.aligned = aligned
    result.missing_map = np.zeros(golden.shape, np.uint8)
    result.extra_map = np.zeros(golden.shape, np.uint8)

    for roi in _regions(model, golden):
        result.rois.append(_inspect_region(golden, aligned, roi, model, result))

    if model.check_background:
        result.rois.append(_sweep_background(golden, aligned, model, result))

    _drop_duplicates(result)
    result.compare_ms = (time.perf_counter() - t0) * 1000
    result.passed = all(r.passed for r in result.rois)
    if result.passed:
        result.reason = "" if align.fine else "coarse alignment only"
    else:
        result.reason = ", ".join([f"{r.roi_name}: {r.reason}" for r in result.rois if not r.passed][:4])
    return result


def _regions(model: PrintModel, golden: GoldenTemplate) -> list[PrintRoi]:
    """No regions at all: the whole film is one region, so a model works the moment it is taught."""
    drawn = [r for r in model.rois if r.enabled and r.w > 4 and r.h > 4]
    if not drawn:
        return [PrintRoi("Film", "Area", 0, 0, 0, golden.shape[1], golden.shape[0], limits=model.defaults)]
    model.ensure_region_map()
    return drawn


# ---------------------------------------------------------------------- one region

def _inspect_region(golden, aligned, roi: PrintRoi, model: PrintModel, film: InspectionResult) -> RoiResult:
    limits = roi.limits or model.defaults
    res = RoiResult(roi.name, roi.label, roi.x, roi.y, roi.w, roi.h)

    g_rect = aligner.clamp(roi.rect, golden.shape)
    if g_rect is None or g_rect[2] < 8 or g_rect[3] < 8:
        res.passed, res.code = False, DefectCode.NOT_FOUND
        res.reason = "The region lies outside the golden picture or is too small to judge"
        return res

    # ---- 2. pull the region back onto the golden
    hit = aligner.local_shift(golden.gray, aligned, g_rect, model.local_search_px)
    shift = hit[0] if hit else (0.0, 0.0)
    res.shift = shift
    t_rect = (g_rect[0] + int(round(shift[0])), g_rect[1] + int(round(shift[1])), g_rect[2], g_rect[3])
    pair = _pair(g_rect, t_rect, aligned.shape)
    if pair is None:
        res.passed, res.code, res.reason = False, DefectCode.NOT_FOUND, "The region fell off the edge of the film"
        return res
    g_rect, t_rect = pair
    gx, gy, w, h = g_rect
    tx, ty = t_rect[0], t_rect[1]

    g_gray = golden.gray[gy:gy + h, gx:gx + w]
    t_raw = aligned[ty:ty + h, tx:tx + w]
    zone = regions.zone(model, roi, g_rect)          # the region's SHAPE: everything is read inside it only

    # light drift: the film is carried into the golden's brightness and contrast
    t_gray = _normalise(t_raw, g_gray)
    # read on the shape grown past its edges: inside solid ink there is only grain, alike or not by chance (a solid
    # logo came out NoMatch); the outline, the holes and the strokes are what makes it the golden's or not
    grow = limits.tolerance + MATCH_GROW_PX
    match_zone = cv2.dilate(zone, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * grow + 1, 2 * grow + 1)))
    res.match_score = _masked_correlation(g_gray, t_gray, match_zone)

    # ---- 3. ink masks and the tolerance band
    tol = limits.tolerance
    g_always = golden.ink_always[gy:gy + h, gx:gx + w]
    g_ever = golden.ink_ever[gy:gy + h, gx:gx + w]
    t_ink = golden.mask(t_gray)
    kernel = (cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * tol + 1, 2 * tol + 1)) if tol > 0
              else np.ones((1, 1), np.uint8))
    missing = cv2.subtract(g_always, cv2.dilate(t_ink, kernel))     # should be there and is not
    extra = cv2.subtract(t_ink, cv2.dilate(g_ever, kernel))         # is there and should not be

    # Fine traces at 1 px whatever the region: a tolerance of t closes a gap of 2t.
    if tol > 1:
        g_thin = golden.ink_thin[gy:gy + h, gx:gx + w]
        tight = cv2.dilate(t_ink, cv2.getStructuringElement(cv2.MORPH_CROSS, (3, 3)))
        missing = cv2.bitwise_or(missing, cv2.subtract(g_thin, tight))

    missing = cv2.bitwise_and(missing, zone)
    extra = cv2.bitwise_and(extra, zone)
    res.missing_px, res.extra_px = int(cv2.countNonZero(missing)), int(cv2.countNonZero(extra))
    film.missing_map[gy:gy + h, gx:gx + w] |= missing
    film.extra_map[gy:gy + h, gx:gx + w] |= extra

    # Against every ink pixel of the golden, not the (eroded) core.
    golden_ink = int(cv2.countNonZero(cv2.bitwise_and(g_ever, zone)))
    film_ink = int(cv2.countNonZero(cv2.bitwise_and(t_ink, zone)))
    res.ink_ratio = film_ink / golden_ink if golden_ink > 32 else 1.0

    # ---- 4. group what is left and name it
    _collect(res, missing, g_ever, g_rect, limits, model.pixel_size_mm, True, film)
    _collect(res, extra, g_ever, g_rect, limits, model.pixel_size_mm, False, film)
    _judge(res, limits, golden_ink)
    return res


def _collect(res: RoiResult, mask, golden_ink, origin, limits: RoiLimits, pixel_mm, is_missing, film):
    """Blobs of one mask, filtered by size and named by what they do to the print around them.

    A cut or a bridge passes a far smaller filter than a spot: the size limit is there for dust, and dust
    does not cut a trace in two.
    """
    count, labels, stats, _ = cv2.connectedComponentsWithStats(mask, connectivity=8, ltype=cv2.CV_32S)
    if count <= 1:
        return
    tol = limits.tolerance
    severe_floor = max(3, limits.min_defect_area_px // 6) if limits.check_open_short else limits.min_defect_area_px
    ox, oy = origin[0], origin[1]

    for i in range(1, count):
        left, top, w, h, area = (int(v) for v in stats[i])
        if area < min(severe_floor, limits.min_defect_area_px):
            film.blobs.append((ox + left, oy + top, w, h, area, None, "smaller than any limit"))
            continue

        # how thick the blob really is (a diagonal hair fills a big box and is still 1 px thick)
        own = np.where(labels[top:top + h, left:left + w] == i, 255, 0).astype(np.uint8)
        thick = float(cv2.distanceTransform(own, cv2.DIST_L2, 3).max()) * 2

        code = DefectCode.VOID if is_missing else DefectCode.SPOT
        if limits.check_open_short:
            margin = max(6, tol + 4)
            window = aligner.clamp((left - margin, top - margin, w + 2 * margin, h + 2 * margin), mask.shape)
            if window is not None:
                wx, wy, ww, wh = window
                blob = np.where(labels[wy:wy + wh, wx:wx + ww] == i, 255, 0).astype(np.uint8)
                ink_window = golden_ink[wy:wy + wh, wx:wx + ww]
                if is_missing:
                    code = {"cut": DefectCode.OPEN, "gone": DefectCode.MISSING}.get(_cuts(ink_window, blob), DefectCode.VOID)
                elif _joins(ink_window, blob, tol):
                    code = DefectCode.SHORT

        severe = code in (DefectCode.OPEN, DefectCode.SHORT)
        if not severe and (area < limits.min_defect_area_px or thick < limits.min_defect_thickness_px):
            film.blobs.append((ox + left, oy + top, w, h, area, None, f"{code.value} below limit ({area} px)"))
            continue
        if severe and area < severe_floor:
            film.blobs.append((ox + left, oy + top, w, h, area, None, f"{code.value} below floor ({area} px)"))
            continue

        d = Defect(code, res.roi_name, ox + left, oy + top, w, h, area, int(round(thick)), max(w, h) * pixel_mm)
        res.defects.append(d)
        film.blobs.append((d.x, d.y, w, h, area, code, res.roi_name))


def _cuts(golden_ink, blob) -> str:
    """Count the golden's pieces before and after taking the missing part out: more = cut, fewer = gone."""
    before = cv2.connectedComponents(golden_ink, connectivity=8)[0]
    after = cv2.connectedComponents(cv2.subtract(golden_ink, blob), connectivity=8)[0]
    return "cut" if after > before else "gone" if after < before else "dent"


def _joins(golden_ink, blob, tolerance_px) -> bool:
    """Does this extra ink touch two pieces the golden keeps apart? (grown by tol+1 to reach them again)"""
    count, labels = cv2.connectedComponents(golden_ink, connectivity=8)
    if count <= 2:
        return False
    reach_px = tolerance_px + 1
    reach = cv2.dilate(blob, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * reach_px + 1, 2 * reach_px + 1)))
    touched = np.unique(labels[(reach > 0) & (labels > 0)])
    return len(touched) >= 2


def _sweep_background(golden, aligned, model: PrintModel, film: InspectionResult) -> RoiResult:
    """Extra ink anywhere no region looks: the blank film between the regions. Every blob is a Spot (or Short)."""
    limits = model.background_limits or model.defaults
    res = RoiResult("Background", 0, 0, 0, golden.shape[1], golden.shape[0])
    t_ink = golden.mask(_normalise(aligned, golden.gray))
    tol = limits.tolerance
    grown = cv2.dilate(golden.ink_ever, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * tol + 1, 2 * tol + 1)))
    extra = cv2.subtract(t_ink, grown)
    if model.region_map is not None and model.region_map.shape == extra.shape:
        extra[model.region_map > 0] = 0                 # what a region owns is that region's business
    res.extra_px = int(cv2.countNonZero(extra))
    film.extra_map |= extra
    _collect(res, extra, golden.ink_ever, (0, 0, golden.shape[1], golden.shape[0]), limits,
             model.pixel_size_mm, False, film)
    if not res.defects:
        return res
    worst = max(res.defects, key=lambda d: (WEIGHT.get(d.code, 0), d.area_px))
    res.passed, res.code = False, worst.code
    res.reason = (f"{worst.code.value.lower()} on the blank film, {worst.area_px} px" if len(res.defects) == 1
                  else f"{len(res.defects)} spots on the blank film, worst {worst.area_px} px")
    return res


def _drop_duplicates(result: InspectionResult) -> None:
    """Regions overlap where a trace runs into a pad: a defect found twice is one defect."""
    seen: list[Defect] = []
    for roi in result.rois:
        keep = []
        for d in roi.defects:
            twin = any(s.code == d.code and abs(s.centre[0] - d.centre[0]) <= 4 and abs(s.centre[1] - d.centre[1]) <= 4
                       for s in seen)
            if not twin:
                seen.append(d)
                keep.append(d)
        roi.defects = keep
        if not roi.defects and not roi.passed and roi.code not in (
                DefectCode.NO_MATCH, DefectCode.INK_LOW, DefectCode.INK_HIGH, DefectCode.NOT_FOUND):
            roi.passed, roi.code, roi.reason = True, DefectCode.NONE, ""


def _judge(res: RoiResult, limits: RoiLimits, golden_ink: int) -> None:
    """PASS or FAIL, and the one sentence that says why."""
    if res.match_score < limits.match_score_min:
        res.passed, res.code = False, DefectCode.NO_MATCH
        res.reason = f"does not look like the golden ({res.match_score:.2f} against {limits.match_score_min:.2f})"
        return
    if golden_ink > 32:
        if res.ink_ratio < limits.ink_ratio_min:
            res.passed, res.code, res.reason = False, DefectCode.INK_LOW, f"faded print, {res.ink_ratio:.2f} of the golden ink"
            return
        if res.ink_ratio > limits.ink_ratio_max:
            res.passed, res.code, res.reason = False, DefectCode.INK_HIGH, f"heavy print, {res.ink_ratio:.2f} of the golden ink"
            return
    if not res.defects:
        res.passed, res.code, res.reason = True, DefectCode.NONE, ""
        return
    worst = max(res.defects, key=lambda d: (WEIGHT.get(d.code, 0), d.area_px))
    res.passed, res.code = False, worst.code
    res.reason = (f"{worst.code.value.lower()}, {worst.area_px} px" if len(res.defects) == 1
                  else f"{len(res.defects)} defects, worst {worst.code.value.lower()} {worst.area_px} px")


# ---------------------------------------------------------------------- helpers

def _normalise(film: np.ndarray, golden: np.ndarray) -> np.ndarray:
    """The film carried into the golden's brightness and contrast (an aged lamp moves every edge at once)."""
    fm, fs = float(film.mean()), float(film.std())
    gm, gs = float(golden.mean()), float(golden.std())
    if fs < 1.0 or gs < 1.0:
        return film.copy()
    alpha = float(np.clip(gs / fs, 0.5, 2.0))
    beta = gm - alpha * fm
    return np.clip(np.rint(film.astype(np.float32) * alpha + beta), 0, 255).astype(np.uint8)


def _masked_correlation(a: np.ndarray, b: np.ndarray, mask: np.ndarray) -> float:
    """How alike two pictures are INSIDE a shape, -1..1. Flat golden -> 1 (nothing to disagree with)."""
    m = mask > 0
    if a.shape != b.shape or not m.any():
        return 0.0
    av, bv = a[m].astype(np.float64), b[m].astype(np.float64)
    sa, sb = av.std(), bv.std()
    if sa < MIN_MATCH_CONTRAST:
        return 1.0
    if sb < 1.0:
        return 0.0
    cov = float(((av - av.mean()) * (bv - bv.mean())).mean())
    return float(np.clip(cov / (sa * sb), -1, 1))


def _pair(golden_rect, film_rect, shape):
    """Keeps the golden rect and the shifted film rect the same size while pulling both inside the picture."""
    gx, gy, gw, gh = golden_rect
    fx, fy, fw, fh = film_rect
    height, width = shape[:2]
    cut_l, cut_t = max(0, -fx), max(0, -fy)
    cut_r, cut_b = max(0, fx + fw - width), max(0, fy + fh - height)
    w, h = fw - cut_l - cut_r, fh - cut_t - cut_b
    if w < 16 or h < 16:
        return None
    return (gx + cut_l, gy + cut_t, w, h), (fx + cut_l, fy + cut_t, w, h)
