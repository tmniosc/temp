"""One film: the golden, the regions (as shapes in a label map), their groups and limits.

Port of Models/PrintModel.cs (via the earlier Python lab). Saved as a folder: model.json + golden.png + inkprob.png + regions.png (16 bit).
"""
from __future__ import annotations

import json
import math
from dataclasses import asdict, dataclass, field
from datetime import datetime
from pathlib import Path

import cv2
import numpy as np

from .golden import GoldenTemplate

KINDS = ("Area", "Text", "Icon", "Symbol", "Trace", "Pad")


@dataclass
class RoiLimits:
    """What one region is allowed to do. Every region owns its own copy."""
    tolerance_px: float = 2.0          # how far the print may sit from the golden before it is wrong
    min_defect_area_px: int = 24       # smaller is dust
    min_defect_thickness_px: int = 2   # thinner is a one-pixel edge
    match_score_min: float = 0.55      # below: the region does not look like the golden (NoMatch)
    ink_ratio_min: float = 0.80        # film ink / golden ink outside these: faded (InkLow) / heavy (InkHigh)
    ink_ratio_max: float = 1.20
    check_open_short: bool = True

    @property
    def tolerance(self) -> int:
        """Rounds UP: 1.5 px is granted as 2, 2.5 as 3 (Python's round(2.5) would give 2)."""
        return max(0, math.ceil(self.tolerance_px - 1e-9))

    @staticmethod
    def for_kind(kind: str) -> "RoiLimits":
        lim = RoiLimits()
        if kind == "Trace":
            # ink grown by t px from both ends closes a gap of 2t: fine traces have to run tight
            lim.min_defect_area_px, lim.tolerance_px = 16, 1
        elif kind == "Text":
            lim.min_defect_area_px = 16
        elif kind == "Pad":
            lim.min_defect_area_px, lim.tolerance_px = 40, 2.5
        return lim


@dataclass
class PrintRoi:
    name: str
    kind: str
    label: int                    # its number in the label map: its SHAPE is every pixel carrying it
    x: int
    y: int
    w: int
    h: int
    area_px: int = 0
    enabled: bool = True
    limits: RoiLimits = field(default_factory=RoiLimits)
    group: int = 0                # the group of alike regions it belongs to (G1, G2...), 0 = none

    @property
    def rect(self):
        return self.x, self.y, self.w, self.h


@dataclass
class PrintModel:
    name: str = "film"
    pixel_size_mm: float = 0.035
    cell_px: int = 0               # a region wider / taller than this is cut into cells; 0 = kept whole (C# CellPx)
    local_search_px: int = 8       # how far a region may be pulled back onto the golden
    auto_merge_px: int = 16        # strokes closer than this fuse into one region
    check_background: bool = True
    defaults: RoiLimits = field(default_factory=RoiLimits)
    background_limits: RoiLimits = field(default_factory=RoiLimits)
    rois: list[PrintRoi] = field(default_factory=list)
    golden: GoldenTemplate | None = None
    region_map: np.ndarray | None = None      # uint16, 0 = no region

    @property
    def ready(self) -> bool:
        return self.golden is not None and self.golden.ready

    def next_label(self) -> int:
        return 1 if not self.rois else max(r.label for r in self.rois) + 1

    def ensure_region_map(self) -> None:
        """Every region in the map; one with no label yet is painted in as its box."""
        shape = self.golden.shape
        fresh = self.region_map is None or self.region_map.shape != shape
        if fresh:
            self.region_map = np.zeros(shape, np.uint16)
        for roi in self.rois:
            paint = fresh or roi.label <= 0
            if roi.label <= 0:
                roi.label = self.next_label()
            if paint:
                self.region_map[roi.y:roi.y + roi.h, roi.x:roi.x + roi.w] = roi.label

    # ------------------------------------------------------------------ disk

    def save(self, folder: Path) -> None:
        folder = Path(folder)
        folder.mkdir(parents=True, exist_ok=True)
        self.save_json(folder)
        self.golden.save(folder)
        if self.region_map is not None:
            cv2.imwrite(str(folder / "regions.png"), self.region_map)

    def save_json(self, folder: Path) -> None:
        """model.json alone: the regions and their limits, the golden's numbers."""
        g = self.golden
        data = {
            "name": self.name, "saved": datetime.now().isoformat(timespec="seconds"),
            "pixel_size_mm": self.pixel_size_mm, "cell_px": self.cell_px,
            "local_search_px": self.local_search_px, "auto_merge_px": self.auto_merge_px,
            "check_background": self.check_background,
            "golden": {"width": g.shape[1], "height": g.shape[0], "threshold": g.threshold,
                       "ink_is_dark": g.ink_is_dark, "taught_count": g.taught_count, "levels": g.levels},
            "defaults": asdict(self.defaults), "background_limits": asdict(self.background_limits),
            "rois": [asdict(r) for r in self.rois],
        }
        (Path(folder) / "model.json").write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")

    @staticmethod
    def load(folder: Path) -> "PrintModel":
        folder = Path(folder)
        data = json.loads((folder / "model.json").read_text(encoding="utf-8"))
        gd = data["golden"]
        m = PrintModel(
            name=data["name"], pixel_size_mm=data["pixel_size_mm"], cell_px=data.get("cell_px", 0),   # the auto_cell_px (512) of older models is not read
            local_search_px=data["local_search_px"], auto_merge_px=data["auto_merge_px"],
            check_background=data["check_background"], defaults=RoiLimits(**data["defaults"]),
            background_limits=RoiLimits(**data["background_limits"]),
        )
        for r in data["rois"]:
            lim = RoiLimits(**r.pop("limits"))
            m.rois.append(PrintRoi(**r, limits=lim))
        m.golden = GoldenTemplate.load(folder, gd["threshold"], gd["ink_is_dark"], gd["taught_count"], gd.get("levels"))
        rm = cv2.imread(str(folder / "regions.png"), cv2.IMREAD_UNCHANGED)
        m.region_map = rm.astype(np.uint16) if rm is not None else None
        return m
