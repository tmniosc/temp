"""Test frames on the real LG plate: the three panels cut out, panel 1 re-shot, one defect drawn into it per case.

Port of the earlier Python lab's run_real.py (crop, reshoot, plan_defects, draw_defects) and run_lg.py (the cases, judge). Every
defect is drawn into panel 1 cut wide (MARGIN px all round) at a place picked from the print itself, then the
panel is re-shot: turned, shifted, stretched along the web, noisy.
"""
from __future__ import annotations

import math
from dataclasses import dataclass
from pathlib import Path

import cv2
import numpy as np

# Panel 1 in the 13500 x 8192 frame; the panels repeat every PITCH px down the plate.
X0, Y0, W, H = 2875, 2375, 8192, 1500
PITCH = 1842


def crop(gray, n, margin=0):
    y = Y0 + (n - 1) * PITCH
    return gray[y - margin:y + H + margin, X0 - margin:X0 + W + margin].copy()


MARGIN = 120                     # re-shots are made from a wider cut, so no edge of the frame is invented

# The plate cut into files once (tools/cut_plate.py): the films, and panel 1 cut wide for the test cases
INPUTS = Path(__file__).resolve().parents[3] / "inputs"
PLATE = "LineScan_20261022_160558_721_F2.png"
WIDE = "lg_panel_1_wide.png"


def cut_plate(plate: Path, out: Path) -> list[Path]:
    """lg_panel_1..3.png (the three prints, exactly the panel) and lg_panel_1_wide.png (panel 1 with MARGIN round
    it, the source of the test cases) from the LG plate."""
    gray = cv2.imdecode(np.fromfile(str(plate), np.uint8), cv2.IMREAD_GRAYSCALE)
    if gray is None:
        raise ValueError(f"cannot read an image from {plate}")
    out.mkdir(parents=True, exist_ok=True)
    files = [(out / f"lg_panel_{n}.png", crop(gray, n)) for n in (1, 2, 3)] + [(out / WIDE, crop(gray, 1, margin=MARGIN))]
    for path, img in files:                          # PNG: a film is exactly the panel, not a JPEG of it
        cv2.imencode(".png", img)[1].tofile(str(path))
    return [p for p, _ in files]


def frame(name: str, golden, wide_cut: np.ndarray | None = None) -> tuple[np.ndarray, str, tuple | None]:
    """Test case `name` as a frame: (frame, the verdict expected, the defect's box in golden pixels or None)."""
    c = CASES[name]
    if c.turn is None:                                            # no film in the frame, only noise
        return np.random.default_rng(5).normal(20, 12, golden.shape).clip(0, 255).astype(np.uint8), "NotFound", None
    src = wide() if wide_cut is None else wide_cut
    expected, box = "PASS", None
    if c.defect:
        plan = {p["code"]: p for p in plan_defects(golden.gray, golden.threshold)}
        src, box = draw(src, golden, c.defect, plan)
        expected = EXPECTED[c.defect]
    return reshoot(src, angle=c.turn, seed=100 + list(CASES).index(name)), expected, box


def wide() -> np.ndarray:
    """Panel 1 cut wide, for the test cases."""
    path = INPUTS / WIDE
    img = cv2.imdecode(np.fromfile(str(path), np.uint8), cv2.IMREAD_GRAYSCALE) if path.exists() else None
    if img is None:
        raise ValueError(f"the test cases need {path}: cut the LG plate once with tools/cut_plate.py")
    return img


def reshoot(wide, angle=0.6, dx=25.0, dy=-12.0, sy=1.002, blur=0.0, noise=2.0, seed=0):
    """The same print as if put under the camera again: turned, shifted, stretched along the web, noisy.

    `wide` is the panel cut with MARGIN px all round; the result is the panel's own window, H x W. blur > 0
    adds a focus that is a little off (the optics are the same between two shots, so 0 by default).
    """
    h, w = wide.shape
    t = math.radians(angle)
    lin = np.array([[math.cos(t), -math.sin(t)], [math.sin(t), math.cos(t)]]) @ np.diag([1.0, sy])
    c = np.array([w / 2, h / 2])
    m = np.hstack([lin, (c + [dx, dy] - lin @ c)[:, None]])
    out = cv2.warpAffine(wide, m, (w, h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    out = out[MARGIN:MARGIN + H, MARGIN:MARGIN + W].astype(np.float32)
    if blur > 0:
        out = cv2.GaussianBlur(out, (0, 0), blur)
    if noise > 0:
        out = out + np.random.default_rng(seed).normal(0, noise, out.shape)
    return np.clip(out, 0, 255).astype(np.uint8)


# ---------------------------------------------------------------------- defects, placed from the print itself

def plan_defects(golden: np.ndarray, threshold: int):
    """Picks where each defect goes, from the ink of the golden (bright print). Returns a list of dicts."""
    ink = np.where(golden > threshold, 255, 0).astype(np.uint8)
    n, labels, stats, cent = cv2.connectedComponentsWithStats(ink, connectivity=8)
    ink_level = int(np.median(golden[ink > 0]))
    plan = []

    def far_from_edges(x, y, w, h, m=200):
        return x > m and y > m and x + w < golden.shape[1] - m and y + h < golden.shape[0] - m

    # a small round dot (a bullet) -> Missing
    dots = [i for i in range(1, n) if 30 <= stats[i, 4] <= 300 and 0.7 <= stats[i, 2] / max(1, stats[i, 3]) <= 1.4
            and stats[i, 4] / (stats[i, 2] * stats[i, 3]) > 0.6 and far_from_edges(*stats[i, :4])]
    if dots:
        i = max(dots, key=lambda i: stats[i, 4])
        x, y, w, h = (int(v) for v in stats[i, :4])
        plan.append({"code": "Missing", "kind": "erase", "box": (x - 2, y - 2, w + 4, h + 4), "what": "erase a round dot"})

    # a tall thin stroke (l, I, 1, the stem of a T) -> cut across the middle -> Open
    stems = [i for i in range(1, n) if stats[i, 3] >= 25 and stats[i, 2] <= 9 and stats[i, 4] >= 60
             and far_from_edges(*stats[i, :4])]
    if stems:
        i = max(stems, key=lambda i: stats[i, 3])
        x, y, w, h = (int(v) for v in stats[i, :4])
        plan.append({"code": "Open", "kind": "erase", "box": (x - 3, y + h // 2 - 3, w + 6, 7),
                     "what": f"cut across a stroke {w} x {h} px"})

    # two letters side by side with a small gap -> a bridge of ink -> Short
    tall = [i for i in range(1, n) if stats[i, 3] >= 16 and stats[i, 4] >= 60 and far_from_edges(*stats[i, :4])]
    tall.sort(key=lambda i: stats[i, 0])
    best = None
    for a in tall:
        ax, ay, aw, ah = stats[a, :4]
        for b in tall:
            bx, by, bw, bh = stats[b, :4]
            gap = bx - (ax + aw)
            overlap = min(ay + ah, by + bh) - max(ay, by)
            if 5 <= gap <= 10 and overlap >= 14:
                cand = (gap, int(ax + aw), int(max(ay, by) + overlap // 2), int(gap))
                if best is None or cand < best:
                    best = cand
    if best:
        _, x, ymid, gap = best
        plan.append({"code": "Short", "kind": "paint", "box": (x - 1, ymid - 2, gap + 2, 5),
                     "what": f"bridge two letters {gap} px apart"})

    # the blank place furthest from any ink, inside the dark panel -> a splash -> Spot
    dist = cv2.distanceTransform(cv2.bitwise_not(ink), cv2.DIST_L2, 5)
    dark = cv2.erode((golden < 60).astype(np.uint8), np.ones((61, 61), np.uint8)) > 0
    dist[~dark] = 0
    dist[:250, :] = 0
    dist[-250:, :] = 0
    dist[:, :250] = 0
    dist[:, -250:] = 0
    _, _, _, (sx, sy) = cv2.minMaxLoc(dist)
    plan.append({"code": "Spot", "kind": "disc", "box": (sx - 7, sy - 7, 15, 15), "what": "a splash r = 7 px"})

    for p in plan:
        p["ink"] = ink_level
    return plan


def draw_defects(img: np.ndarray, plan, offset=0) -> np.ndarray:
    """Draws the planned defects; `offset` = where golden pixel (0, 0) sits in img (MARGIN for a wide cut)."""
    out = img.copy()
    for p in plan:
        x, y, w, h = p["box"]
        x, y = x + offset, y + offset
        if p["kind"] == "erase":                     # the plate as it is right around the place
            ring = out[max(0, y - 12):y + h + 12, max(0, x - 12):x + w + 12]
            out[y:y + h, x:x + w] = int(np.median(ring[ring < 80])) if (ring < 80).any() else 10
        elif p["kind"] == "paint":
            out[y:y + h, x:x + w] = p["ink"]
        elif p["kind"] == "disc":
            cv2.circle(out, (x + w // 2, y + h // 2), w // 2, p["ink"], -1, cv2.LINE_AA)
    return out


M = MARGIN
# Places on panel 1 (golden pixels), read off the print: the English word of the first label, the LG logo
NORMAL_WORD = (2832, 612, 285, 72)
LOGO = (80, 50, 400, 160)


@dataclass
class Case:
    turn: float | None           # None: no film in the frame
    defect: str | None
    film: str                    # what the film shows


CASES = {
    "good": Case(0.6, None, "Panel 1 re-shot: turned 0.6°, shifted (25, -12) px, stretched 0.2 %, noise σ 2"),
    "rotated": Case(1.0, None, "As good, turned 1.0°"),
    "open": Case(0.6, "Open", "A thin upright stroke cut across"),
    "short": Case(0.6, "Short", "Ink bridging two letters 9 - 14 px apart"),
    "missing": Case(0.6, "Missing", "A round dot erased"),
    "void": Case(0.6, "Void", "A 16 x 16 px hole in the most solid ink"),
    "spot": Case(0.6, "Spot", "A splash r = 7 px on blank film"),
    "faded_text": Case(0.6, "faded_text", "\"Normal\" printed faint: 45 % of the ink brightness"),
    "faded_pad": Case(0.6, "faded_pad", "The LG logo printed evenly faint: 55 %"),
    "wrong_text": Case(0.6, "wrong_text", "Wrong artwork: \"Normal\" mirrored"),
    "not_found": Case(None, None, "No film in the frame, only noise"),
}
EXPECTED = {"Open": "Open", "Short": "Short", "Missing": "Missing", "Void": "Void", "Spot": "Spot",
            "faded_text": "InkLow", "faded_pad": "PASS", "wrong_text": "NoMatch"}


def draw(wide: np.ndarray, golden, kind: str, plan: dict) -> tuple[np.ndarray, tuple]:
    """Draws one defect into the wide cut; returns it and the defect's box in golden pixels."""
    out = wide.copy()
    bg = int(np.median(golden.gray[golden.gray < golden.threshold]))
    if kind == "Short":                                           # two letters 9 - 14 px apart, bridged
        return short(out, golden)
    if kind in plan:                                              # run_real's plans: Missing, Open, Spot
        p = plan[kind]
        return draw_defects(out, [p], M), p["box"]
    if kind == "Void":                                            # the deepest point of the ink, off the edges
        ink = (golden.gray > golden.threshold).astype(np.uint8)
        dist = cv2.distanceTransform(ink, cv2.DIST_L2, 5)
        dist[:100, :] = 0
        dist[1100:, :] = 0                                        # the clear film strips along the bottom
        dist[:, :100] = 0
        dist[:, -200:] = 0
        _, _, _, (cx, cy) = cv2.minMaxLoc(dist)
        box = (cx - 8, cy - 8, 16, 16)
        out[cy - 8 + M:cy + 8 + M, cx - 8 + M:cx + 8 + M] = bg
        return out, box
    if kind in ("faded_text", "faded_pad"):
        x, y, w, h = NORMAL_WORD if kind == "faded_text" else LOGO
        keep = 0.45 if kind == "faded_text" else 0.55
        roi = out[y + M:y + h + M, x + M:x + w + M].astype(np.float32)
        lit = roi > golden.threshold
        roi[lit] = bg + (roi[lit] - bg) * keep
        out[y + M:y + h + M, x + M:x + w + M] = roi.clip(0, 255).astype(np.uint8)
        return out, (x, y, w, h)
    if kind == "wrong_text":
        x, y, w, h = NORMAL_WORD
        out[y + M:y + h + M, x + M:x + w + M] = out[y + M:y + h + M, x + M:x + w + M][:, ::-1]
        return out, (x, y, w, h)
    raise ValueError(kind)


def short(out: np.ndarray, golden) -> tuple[np.ndarray, tuple]:
    """A bar of ink 5 px tall across the gap between two letters side by side, the gap 9 - 14 px: wider than
    twice a text tolerance, so the bar is not inside the grown InkEver of either letter."""
    ink = (golden.gray > golden.threshold).astype(np.uint8)
    n, _, st, _ = cv2.connectedComponentsWithStats(ink, connectivity=8)
    H, W = ink.shape
    tall = [i for i in range(1, n) if st[i, 3] >= 16 and st[i, 4] >= 60 and 200 < st[i, 0] < W - 200 and 200 < st[i, 1] < H - 200]
    best = None
    for a in tall:
        ax, ay, aw, ah = st[a, :4]
        for b in tall:
            bx, by, bw, bh = st[b, :4]
            gap, overlap = bx - (ax + aw), min(ay + ah, by + bh) - max(ay, by)
            if 9 <= gap <= 14 and overlap >= 14:
                cand = (gap, int(ax + aw), int(max(ay, by) + overlap // 2), int(gap))
                best = cand if best is None or cand < best else best
    _, x, ymid, gap = best
    level = int(np.median(golden.gray[ink > 0]))
    box = (x - 1, ymid - 2, gap + 2, 5)
    out[ymid - 2 + M:ymid + 3 + M, x - 1 + M:x + gap + 1 + M] = level
    return out, box


def judge(result, expected, box):
    """(as expected, found at the place, named right, what was found)."""
    found = sorted({d.code.value for d in result.defects} | {r.code.value for r in result.rois if not r.passed})
    text = ", ".join(found) or "nothing"
    if expected == "PASS":
        return result.passed, True, True, text
    if expected == "NotFound":
        ok = not result.located
        return ok, ok, ok, text
    gx, gy, gw, gh = box
    m = 12

    def near(x, y, w, h):
        return x < gx + gw + m and gx - m < x + w and y < gy + gh + m and gy - m < y + h

    here = [d.code.value for d in result.defects if near(d.x, d.y, d.w, d.h)]
    here += [r.code.value for r in result.rois if not r.passed and r.roi_name != "Background" and near(r.x, r.y, r.w, r.h)]
    return (not result.passed) and bool(here), bool(here), expected in here, text


