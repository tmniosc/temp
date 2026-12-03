"""What an inspection found. Port of Inspection/PrintResult.cs."""
from __future__ import annotations

from dataclasses import dataclass, field
from enum import Enum

import numpy as np

from .aligner import AlignResult


class DefectCode(str, Enum):
    NONE = "-"
    OPEN = "Open"            # ink missing, and the gap cuts a trace in two
    SHORT = "Short"          # ink joins two parts of the print the golden keeps apart
    VOID = "Void"            # ink missing but the print carries on around it (pinhole, scratch)
    MISSING = "Missing"      # a whole piece of the print is gone (a dot, a letter, a pad)
    SPOT = "Spot"            # ink where the golden has none (smear, splash, hair)
    NO_MATCH = "NoMatch"     # the region does not look like the golden at all
    INK_LOW = "InkLow"       # too little ink over the whole region (faded)
    INK_HIGH = "InkHigh"     # too much ink over the whole region (bleeding)
    NOT_FOUND = "NotFound"   # the film could not be found in the frame


WEIGHT = {DefectCode.OPEN: 4, DefectCode.SHORT: 4, DefectCode.MISSING: 3, DefectCode.VOID: 2, DefectCode.SPOT: 1}


@dataclass
class Defect:
    code: DefectCode
    roi_name: str
    x: int
    y: int
    w: int
    h: int
    area_px: int
    thickness_px: int = 0
    size_mm: float = 0.0

    @property
    def centre(self):
        return self.x + self.w // 2, self.y + self.h // 2

    def __str__(self):
        cx, cy = self.centre
        return f"{self.code.value} {self.area_px} px ({self.size_mm:.2f} mm) at {cx},{cy}"


@dataclass
class RoiResult:
    roi_name: str
    roi_label: int = 0
    x: int = 0
    y: int = 0
    w: int = 0
    h: int = 0
    passed: bool = True
    code: DefectCode = DefectCode.NONE
    reason: str = ""
    match_score: float = 1.0
    ink_ratio: float = 1.0
    shift: tuple[float, float] = (0.0, 0.0)
    missing_px: int = 0
    extra_px: int = 0
    defects: list[Defect] = field(default_factory=list)


@dataclass
class InspectionResult:
    located: bool = False
    passed: bool = False
    reason: str = ""
    align: AlignResult | None = None
    aligned: np.ndarray | None = None
    rois: list[RoiResult] = field(default_factory=list)
    locate_ms: float = 0.0
    compare_ms: float = 0.0
    # ---- whole-film pictures of step 3 and 4, for the report (golden pixels)
    missing_map: np.ndarray | None = None      # ink that should be there and is not (after tolerance)
    extra_map: np.ndarray | None = None        # ink that is there and should not be (after tolerance)
    blobs: list[tuple] = field(default_factory=list)   # (x, y, w, h, area, code or None=filtered, why)

    @property
    def defects(self) -> list[Defect]:
        return [d for r in self.rois for d in r.defects]

    @property
    def failed_rois(self) -> int:
        return sum(1 for r in self.rois if not r.passed)

    @property
    def summary(self) -> str:
        a = self.align
        anchors = f"{a.used}/{a.tried} anchors{'' if a.fine else ', COARSE ONLY'}" if a else "-"
        score = a.score if a else 0.0
        return (f"{'PASS' if self.passed else 'FAIL'}  {self.failed_rois}/{len(self.rois)} regions, "
                f"{len(self.defects)} defects, align {score:.2f} ({anchors}), "
                f"locate {self.locate_ms:.0f} ms + compare {self.compare_ms:.0f} ms")
