"""Pictures of every step for the lab window.

Nothing here changes a result: it only draws what aligner / golden / regions / inspector already measured.
Port of the earlier Python lab's filmvision/debug.py (the HTML report is gone: the window shows the steps).
"""
from __future__ import annotations

import cv2
import numpy as np

from .aligner import AlignResult
from .model import PrintModel
from .result import DefectCode, InspectionResult

# BGR colours
WHITE, GREY, DARK = (240, 240, 240), (130, 130, 130), (60, 60, 60)
GREEN, RED, ORANGE, YELLOW = (80, 200, 80), (60, 60, 230), (0, 150, 255), (0, 220, 230)
BLUE, MAGENTA, CYAN = (230, 140, 40), (200, 60, 200), (220, 200, 0)
# the maps' colours, the same in the notes (docs/vision_lab, Teach 4.2) and FilmVision's Learned mask
MAP_MUST, MAP_THIN, MAP_RIM, MAP_SOME = (255, 255, 255), (111, 191, 63), (74, 200, 230), (58, 137, 232)
MAP_THICK = (154, 154, 154)          # thick ink kept round the core
MAP_FINAL = (226, 144, 74)           # a map on its own (#4a90e2): blue where it is, the film dark
# one colour per group (RGB, written BGR), the same twelve as the window's Scene.Palette; a region in no group grey
GROUP_RGB = [(230, 80, 80), (80, 160, 245), (90, 200, 90), (240, 205, 60), (185, 100, 235), (60, 215, 215),
             (250, 140, 40), (240, 110, 180), (165, 215, 60), (150, 150, 255), (205, 165, 115), (120, 225, 175)]


def group_colour(group: int):
    """BGR colour of group n (counted from 1); 0 = no group."""
    if group <= 0:
        return (160, 160, 160)
    r, g, b = GROUP_RGB[(group - 1) % len(GROUP_RGB)]
    return (b, g, r)
# one colour a kind of defect (BGR), none shared: LabInspect's table colours its Defect column the same
CODE_COLOUR = {DefectCode.OPEN: (60, 60, 235), DefectCode.SHORT: (200, 60, 200), DefectCode.MISSING: (255, 120, 50),
               DefectCode.VOID: (0, 220, 230), DefectCode.SPOT: (0, 150, 255), DefectCode.NO_MATCH: (220, 200, 0),
               DefectCode.INK_LOW: (255, 160, 170), DefectCode.INK_HIGH: (60, 110, 170)}
STATUS_COLOUR = {"kept": GREEN, "outlier": RED, "pinned": ORANGE, "low score": GREY, "no match": DARK}
FONT = cv2.FONT_HERSHEY_SIMPLEX


def bgr(gray: np.ndarray) -> np.ndarray:
    return cv2.cvtColor(gray, cv2.COLOR_GRAY2BGR) if gray.ndim == 2 else gray.copy()


def unit(img) -> float:
    """Marks grow with the picture, so a frame 8192 px wide shown at screen size still shows them."""
    return max(1.0, img.shape[1] / 1600)


def lw(img, n) -> int:
    return max(1, int(round(n * unit(img))))


def label(img, text, org, colour=WHITE, scale=0.45, thick=1):
    x, y = int(org[0]), int(org[1])
    u = unit(img)
    scale, thick = scale * u, max(1, int(round(thick * u)))
    cv2.putText(img, text, (x, y), FONT, scale, (0, 0, 0), thick + 2, cv2.LINE_AA)
    cv2.putText(img, text, (x, y), FONT, scale, colour, thick, cv2.LINE_AA)


def rect(img, r, colour, thick=1):
    x, y, w, h = (int(round(v)) for v in r)
    cv2.rectangle(img, (x, y), (x + w - 1, y + h - 1), colour, lw(img, thick))


def tint(img, mask, colour, alpha=0.55):
    m = mask > 0
    img[m] = (img[m] * (1 - alpha) + np.array(colour) * alpha).astype(np.uint8)
    return img


def side_by_side(*imgs, gap=8):
    h = max(i.shape[0] for i in imgs)
    parts = []
    for i, im in enumerate(imgs):
        im = bgr(im)
        if im.shape[0] < h:
            im = cv2.copyMakeBorder(im, 0, h - im.shape[0], 0, 0, cv2.BORDER_CONSTANT, value=(11, 11, 11))
        parts.append(im)
        if i < len(imgs) - 1:
            parts.append(np.full((h, gap, 3), 11, np.uint8))
    return np.hstack(parts)


def zoom(img, factor):
    return cv2.resize(img, None, fx=factor, fy=factor, interpolation=cv2.INTER_NEAREST)


# ---------------------------------------------------------------------- alignment

def draw_coarse(golden: np.ndarray, frame: np.ndarray, a: AlignResult) -> np.ndarray:
    """Step 1-2: anchors on the small golden (left) and where ZNCC found each in the small frame (right)."""
    k = a.k
    g = bgr(cv2.resize(golden, None, fx=k, fy=k, interpolation=cv2.INTER_AREA) if k < 0.999 else golden)
    f = bgr(cv2.resize(frame, None, fx=k, fy=k, interpolation=cv2.INTER_AREA) if k < 0.999 else frame)
    canvas = side_by_side(g, f, gap=20)
    off = g.shape[1] + 20
    for n, an in enumerate(a.coarse_anchors, 1):
        c = STATUS_COLOUR.get(an.status, GREY)
        rect(canvas, an.patch, c, 2 if an.status == "kept" else 1)
        label(canvas, str(n), (an.patch[0] + 3, an.patch[1] + 14), c)
        if an.found is not None:
            fx, fy = an.found
            rect(canvas, (fx + off, fy, an.patch[2], an.patch[3]), c, 2 if an.status == "kept" else 1)
            label(canvas, f"{n}:{an.score:.2f}", (fx + off + 3, fy + 14), c)
            if an.status == "kept":
                p1 = (an.patch[0] + an.patch[2] // 2, an.patch[1] + an.patch[3] // 2)
                p2 = (int(fx + off + an.patch[2] / 2), int(fy + an.patch[3] / 2))
                cv2.line(canvas, p1, p2, c, lw(canvas, 1), cv2.LINE_AA)
    return canvas


def draw_fine(frame: np.ndarray, anchors, fit, title_fit="fit", arrow_gain=20.0) -> np.ndarray:
    """Step 4-5: search windows (grey), found patches by status, and each kept anchor's residual against the
    fit drawn as an arrow magnified arrow_gain times (an arrow of 20 px = 1 px off)."""
    img = bgr(frame)
    for an in anchors:
        if an.window:
            rect(img, an.window, DARK, 1)
    for n, an in enumerate(anchors, 1):
        c = STATUS_COLOUR.get(an.status, GREY)
        if an.found is None:
            continue
        fx, fy = an.found
        rect(img, (fx, fy, an.patch[2], an.patch[3]), c, 2)
        label(img, f"{n} {an.score:.2f} {an.status}", (fx + 3, fy - 5), c, 0.42)
        if fit is not None and an.status in ("kept", "outlier"):
            cx, cy = an.patch[0] + an.patch[2] // 2, an.patch[1] + an.patch[3] // 2
            px, py = fit.to_pixel(cx, cy)
            found_c = (fx + an.patch[2] // 2, fy + an.patch[3] // 2)
            dx, dy = found_c[0] - px, found_c[1] - py
            p0 = (int(round(px)), int(round(py)))
            p1 = (int(round(px + dx * arrow_gain)), int(round(py + dy * arrow_gain)))
            cv2.circle(img, p0, lw(img, 3), WHITE, -1)
            cv2.arrowedLine(img, p0, p1, c, lw(img, 2), cv2.LINE_AA, tipLength=0.25)
    label(img, f"arrows: anchor found - {title_fit}, x{arrow_gain:g}", (10, img.shape[0] - 12), WHITE, 0.55)
    return img


def overlay_rg(golden: np.ndarray, film: np.ndarray, ink_is_dark=True) -> np.ndarray:
    """Golden ink in RED, film ink in GREEN: where they sit on each other the print is YELLOW."""
    h, w = golden.shape
    f = film[:h, :w]
    if f.shape != golden.shape:
        f = cv2.copyMakeBorder(f, 0, h - f.shape[0], 0, w - f.shape[1], cv2.BORDER_CONSTANT, value=255 if ink_is_dark else 0)
    g_ink = 255 - golden if ink_is_dark else golden
    f_ink = 255 - f if ink_is_dark else f
    return cv2.merge([np.zeros_like(golden), f_ink, g_ink])


# ---------------------------------------------------------------------- teaching

def histogram(gray: np.ndarray, threshold: int, ink_is_dark: bool, width=512, height=200) -> np.ndarray:
    """Grey-level histogram (log scale) with the Otsu threshold; the ink side is shaded."""
    hist = cv2.calcHist([gray], [0], None, [256], [0, 256]).ravel()
    hist = np.log1p(hist)
    hist = hist / max(1e-9, hist.max()) * (height - 30)
    img = np.full((height, width, 3), 18, np.uint8)
    sx = width / 256
    ink_from, ink_to = (0, threshold) if ink_is_dark else (threshold, 255)
    cv2.rectangle(img, (int(ink_from * sx), 0), (int(ink_to * sx), height), (40, 40, 70), -1)
    for v in range(256):
        x = int(v * sx)
        cv2.line(img, (x, height - 18), (x, height - 18 - int(hist[v])), (200, 200, 200), max(1, int(sx)))
    cv2.line(img, (int(threshold * sx), 0), (int(threshold * sx), height), RED, 2)
    label(img, f"Otsu threshold {threshold}", (int(threshold * sx) + 6, 18), RED, 0.5)
    label(img, "ink" if ink_is_dark else "film", (6, 18), WHITE, 0.5)
    label(img, "film" if ink_is_dark else "ink", (width - 44, 18), WHITE, 0.5)
    return img


def heat(prob: np.ndarray) -> np.ndarray:
    return cv2.applyColorMap(prob, cv2.COLORMAP_INFERNO)


def final_map(mask: np.ndarray) -> np.ndarray:
    """One map as it is used: blue where it holds, dark film elsewhere (the notes' final pictures)."""
    img = np.full(mask.shape + (3,), 11, np.uint8)
    img[mask > 0] = MAP_FINAL
    return img


def certainty(golden) -> np.ndarray:
    """The check map, what the inspection uses: InkAlways must be printed - its core white, the thick ink kept round the
    core grey, InkThin green (checked more strictly); the rim of thick ink the erosion took yellow and ink only some
    films had (InkEver only) orange - both not judged."""
    img = np.full(golden.shape + (3,), 11, np.uint8)
    p = golden.thin_parts()
    img[golden.ink_ever > 0] = MAP_SOME
    img[(p["certain"] > 0) & (golden.ink_always == 0)] = MAP_RIM
    img[golden.ink_always > 0] = MAP_THICK
    img[(p["core"] > 0) & (golden.ink_always > 0)] = MAP_MUST
    img[golden.ink_thin > 0] = MAP_THIN
    return img


# ---------------------------------------------------------------------- regions

def draw_regions(golden_gray: np.ndarray, model: PrintModel, names=True, verdicts=None) -> np.ndarray:
    """Every region tinted in its group's colour (or green / red by verdict), with its name."""
    img = bgr(golden_gray)
    rm = model.region_map
    if rm is None:
        return img
    for roi in model.rois:
        colour = group_colour(roi.group)
        if verdicts is not None:
            colour = GREEN if verdicts.get(roi.name, True) else RED
        x, y, w, h = roi.rect
        sub = img[y:y + h, x:x + w]
        mask = cv2.dilate((rm[y:y + h, x:x + w] == roi.label).astype(np.uint8), np.ones((3, 3), np.uint8))
        tint(sub, mask, colour, 0.75)
        if names:
            label(img, roi.name, (x, max(10, y - 3)), colour, 0.38)
    return img


# ---------------------------------------------------------------------- inspection

def draw_shifts(aligned: np.ndarray, result: InspectionResult, model: PrintModel, gain=10.0) -> np.ndarray:
    img = bgr(aligned)
    rois = {r.name: r for r in model.rois}
    for r in result.rois:
        roi = rois.get(r.roi_name)
        if roi is None:
            continue
        x, y, w, h = roi.rect
        rect(img, roi.rect, DARK, 1)
        c = (x + w // 2, y + h // 2)
        e = (int(c[0] + r.shift[0] * gain), int(c[1] + r.shift[1] * gain))
        cv2.circle(img, c, lw(img, 2), WHITE, -1)
        if abs(r.shift[0]) + abs(r.shift[1]) > 0.05:
            cv2.arrowedLine(img, c, e, CYAN, lw(img, 2), cv2.LINE_AA, tipLength=0.3)
    label(img, f"local shift of each region, x{gain:g}", (10, img.shape[0] - 12), WHITE, 0.55)
    return img


def draw_difference(aligned: np.ndarray, result: InspectionResult) -> np.ndarray:
    """Missing ink (red) and extra ink (blue) that is LEFT after the tolerance band."""
    img = (bgr(aligned) * 0.5).astype(np.uint8)
    img[result.missing_map > 0] = RED
    img[result.extra_map > 0] = BLUE
    return img


def draw_blobs(aligned: np.ndarray, result: InspectionResult) -> np.ndarray:
    """Every blob: grey = dropped by the size filter, coloured = kept, named by what it does to the print."""
    img = (bgr(aligned) * 0.6).astype(np.uint8)
    img[result.missing_map > 0] = (40, 40, 140)
    img[result.extra_map > 0] = (140, 80, 30)
    for (x, y, w, h, area, code, why) in result.blobs:
        g = 4
        if code is None:
            rect(img, (x - g, y - g, w + 2 * g, h + 2 * g), GREY, 1)
        else:
            c = CODE_COLOUR.get(code, RED)
            rect(img, (x - g, y - g, w + 2 * g, h + 2 * g), c, 2)
            label(img, f"{code.value} {area}px", (x - g, y - g - 4), c, 0.45)
    return img


def draw_final(aligned: np.ndarray, result: InspectionResult, model: PrintModel) -> np.ndarray:
    """The film darkened and every defect's own pixels painted in its kind's colour (CODE_COLOUR), no box, no name:
    the ink missing (Open, Missing, Void) from the missing map, the ink extra (Short, Spot) from the extra map; a region
    failed as a whole (NoMatch, InkLow, InkHigh: no blob of its own) painted over its shape."""
    img = (bgr(aligned) * 0.45).astype(np.uint8)
    missing_codes = {DefectCode.OPEN, DefectCode.MISSING, DefectCode.VOID}
    rm = model.region_map
    for r in result.rois:
        if r.passed or r.code not in (DefectCode.NO_MATCH, DefectCode.INK_LOW, DefectCode.INK_HIGH) or rm is None:
            continue
        roi = next((x for x in model.rois if x.name == r.roi_name), None)
        if roi is None:
            continue
        x, y, w, h = roi.rect
        img[y:y + h, x:x + w][rm[y:y + h, x:x + w] == roi.label] = CODE_COLOUR.get(r.code, RED)
    for d in result.defects:
        if d.code == DefectCode.NOT_FOUND:
            continue
        source = result.missing_map if d.code in missing_codes else result.extra_map
        if source is None:
            continue
        box = (slice(d.y, d.y + d.h), slice(d.x, d.x + d.w))
        img[box][source[box] > 0] = CODE_COLOUR.get(d.code, RED)
    return img


def defect_card(golden, aligned, result: InspectionResult, d, factor=4, pad=14, region_map=None) -> np.ndarray:
    """One defect zoomed: golden | film | the defect's own pixels in its kind's colour (CODE_COLOUR, as on the result),
    any other ink missing (dim red) or extra (dim blue) in the crop."""
    h, w = golden.gray.shape
    x0, y0 = max(0, d.x - pad), max(0, d.y - pad)
    x1, y1 = min(w, d.x + d.w + pad), min(h, d.y + d.h + pad)
    g = bgr(golden.gray[y0:y1, x0:x1])
    f = bgr(aligned[y0:y1, x0:x1])
    diff = (bgr(aligned[y0:y1, x0:x1]) * 0.4).astype(np.uint8)
    diff[result.missing_map[y0:y1, x0:x1] > 0] = (40, 40, 140)
    diff[result.extra_map[y0:y1, x0:x1] > 0] = (140, 80, 30)
    own = np.zeros(diff.shape[:2], bool)
    label = getattr(d, "region_label", 0)
    if label and region_map is not None:                          # a region failed as a whole: its shape
        own[d.y - y0:d.y - y0 + d.h, d.x - x0:d.x - x0 + d.w] = region_map[d.y:d.y + d.h, d.x:d.x + d.w] == label
    else:
        source = result.missing_map if d.code in (DefectCode.OPEN, DefectCode.MISSING, DefectCode.VOID) else result.extra_map
        own[d.y - y0:d.y - y0 + d.h, d.x - x0:d.x - x0 + d.w] = source[d.y:d.y + d.h, d.x:d.x + d.w] > 0
    diff[own] = CODE_COLOUR.get(d.code, RED)
    return side_by_side(zoom(g, factor), zoom(f, factor), zoom(diff, factor))


def defect_cards(golden, aligned, result: InspectionResult, factor=4, pad=14):
    """Every defect zoomed (defect_card), the frame not found left out."""
    return [(d, defect_card(golden, aligned, result, d, factor, pad))
            for d in result.defects if d.code != DefectCode.NOT_FOUND]


