"""Regions are SHAPES, not boxes: the region of a printed "ZZZ" is the ZZZ itself.

Port of Inspection/RegionBuilder.cs (1.1.0). The regions themselves come from regions_core (pieces of ink joined by
where they sit, then grouped by how alike their pieces are); here they become the model's LABEL MAP, a 16-bit picture
the size of the golden where each pixel holds the number of the region that owns it, 0 where none does:

    1  every region of every group, biggest group first, is painted in with its own ink only
    2  every region is one window (cell_px 0, as FilmVision 1.4.41); cell_px > 0 cuts one wider or taller than it
       into cells, one pull-back per cell when inspecting
    3  every cell keeps its group and is named G{group}-{nn}; its limits start as the defaults (set_limits changes a
       group's: of the limits only the tolerance and the smallest defect differ from one kind of print to another)
"""
from __future__ import annotations

import cv2
import numpy as np

from .aligner import clamp
from .golden import GoldenTemplate
from .model import PrintModel, PrintRoi, RoiLimits

MIN_INK_PX = 10         # less ink than this in a cell is a speck (C# MinCellInkPx)
MIN_WINDOW_PX = 24      # a region's window is never smaller (a 6 px dot needs room to be matched)


def build(golden: GoldenTemplate, model: PrintModel, objs, groups) -> str:
    """Replaces the model's regions and label map. `objs` are regions_core.Obj (box + own ink cut to the box),
    `groups` lists of indices into objs, biggest first (None: not grouped, every region its own, group 0)."""
    shape = golden.shape
    cell = model.cell_px
    model.region_map = np.zeros(shape, np.uint16)
    model.rois = []
    order = [(g + 1, k) for g, members in enumerate(groups) for k in members] if groups else \
        [(0, k) for k in range(len(objs))]
    counter: dict[int, int] = {}
    nxt = 1
    cut = 0
    for group, k in order:
        o = objs[k]
        bx, by, bw, bh = (int(v) for v in o.box)
        ink = np.where(o.ink > 0, 255, 0).astype(np.uint8)
        pieces = [((0, 0, bw, bh), ink)]
        if cell > 0 and (bw > cell or bh > cell):
            cut += 1
            across, down = int(np.ceil(bw / cell)), int(np.ceil(bh / cell))
            cw, ch = int(np.ceil(bw / across)), int(np.ceil(bh / down))
            pieces = []
            for gy in range(down):
                for gx in range(across):
                    c = (gx * cw, gy * ch, min(cw, bw - gx * cw), min(ch, bh - gy * ch))
                    if c[2] >= 1 and c[3] >= 1:
                        pieces.append((c, ink[c[1]:c[1] + c[3], c[0]:c[0] + c[2]]))
        for (cx, cy, _, _), part in pieces:
            px = int(cv2.countNonZero(part))
            if px < MIN_INK_PX:
                continue
            tx, ty, tw, th = cv2.boundingRect(part)
            in_picture = (bx + cx + tx, by + cy + ty, tw, th)
            _paint(model.region_map, part[ty:ty + th, tx:tx + tw], in_picture, nxt)
            counter[group] = counter.get(group, 0) + 1
            name = f"G{group}-{counter[group]:02d}" if group else f"R{counter[group]:02d}"
            x, y, w, h = _at_least(in_picture, shape)
            model.rois.append(PrintRoi(name=name, kind="Area", label=nxt, x=x, y=y, w=w, h=h, area_px=px,
                                       limits=RoiLimits(), group=group))
            nxt += 1
    n_groups = len(groups) if groups else 0
    cells = f" ({cut} cut into cells of {cell} px)" if cell > 0 else ""
    return f"{len(model.rois)} regions from {len(objs)}{cells}, {n_groups} groups"


def set_limits(model: PrintModel, group: int, **limits) -> int:
    """Every region of a group takes these limits (RoiLimits fields: tolerance_px, min_defect_area_px...); returns
    how many. (RoiKind's presets are only pairs of tolerance and smallest defect: Area, Icon, Symbol 2 px / 24 px,
    Text 2 / 16, Trace 1 / 16, Pad 2.5 / 40.)"""
    n = 0
    for roi in model.rois:
        if roi.group == group:
            for name, value in limits.items():
                setattr(roi.limits, name, type(getattr(roi.limits, name))(value))
            n += 1
    return n


def from_box(golden: GoldenTemplate, model: PrintModel, box, name: str) -> PrintRoi | None:
    """A box drawn by hand SELECTS: the region is the print inside it. A box with no ink watches blank film."""
    box = clamp(box, golden.shape)
    if box is None or box[2] < 4 or box[3] < 4:
        return None
    model.ensure_region_map()
    label = model.next_label()
    bx, by, bw, bh = box
    ink_here = golden.mask(golden.gray[by:by + bh, bx:bx + bw])
    ink_px = int(cv2.countNonZero(ink_here))
    zone_mask = ink_here if ink_px >= MIN_INK_PX else np.full((bh, bw), 255, np.uint8)
    tx, ty, tw, th = cv2.boundingRect(zone_mask)
    in_picture = (bx + tx, by + ty, tw, th)
    _paint(model.region_map, zone_mask[ty:ty + th, tx:tx + tw], in_picture, label)
    x, y, w, h = _at_least(in_picture, golden.shape)
    return PrintRoi(name=name, kind="Area", label=label, x=x, y=y, w=w, h=h, area_px=ink_px)


def zone(model: PrintModel, roi: PrintRoi, box) -> np.ndarray:
    """The region's shape as an 8-bit mask over its box."""
    bx, by, bw, bh = box
    if model.region_map is None or roi.label <= 0:
        return np.full((bh, bw), 255, np.uint8)
    return np.where(model.region_map[by:by + bh, bx:bx + bw] == roi.label, 255, 0).astype(np.uint8)


def _at_least(box, shape):
    x, y, w, h = box
    ww, hh = max(MIN_WINDOW_PX, w), max(MIN_WINDOW_PX, h)
    r = clamp((x + w // 2 - ww // 2, y + h // 2 - hh // 2, ww, hh), shape)
    return r if r is not None else box


def _paint(region_map, zone_mask, box, label):
    x, y, w, h = box
    region_map[y:y + h, x:x + w][zone_mask > 0] = label
