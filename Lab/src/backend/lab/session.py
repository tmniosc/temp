"""The lab's state between calls: the films, the model taught from them, the last inspection. Every step writes its
picture to a folder and is returned as {name: path}, so the window can show any of them.

Teach: film 1 becomes the golden (Teach 1), its regions and groups come from regions_core (Teach 2), every further
film is aligned and its ink added (Teach 3, 4). Inspect: a frame from a file (tools/run_cases.py writes the test cases as files) through PrintInspector's
steps. Port of the earlier Python lab's filmvision/explain.py, the HTML report replaced by pictures on disk.
"""
from __future__ import annotations

import json
import os
import tempfile
import time
from pathlib import Path
from types import SimpleNamespace

import cv2
import numpy as np

from . import aligner, draw, inspector, regions
from .golden import GoldenTemplate
from .model import PrintModel
from .result import WEIGHT



def _read(path: str) -> np.ndarray:
    gray = cv2.imdecode(np.fromfile(path, np.uint8), cv2.IMREAD_GRAYSCALE)      # fromfile: non-ASCII paths
    if gray is None:
        raise ValueError(f"cannot read an image from {path}")
    return gray


def _fmt(t) -> dict:
    return {"turn": round(t.rotation_deg, 3), "scale": round(t.scale, 4), "dx": round(t.tx, 2), "dy": round(t.ty, 2)}


class Lab:
    def __init__(self, folder: str | None = None):
        # %TEMP%/LineCameraLab/<program>: LabTeach and LabInspect each draw into their own
        self.folder = Path(folder or os.path.join(tempfile.gettempdir(), "LineCameraLab", os.environ.get("LAB_APP", "")))
        self.folder.mkdir(parents=True, exist_ok=True)
        self.model: PrintModel | None = None
        self.model_folder: Path | None = None        # where the model lives: every change is written there
        self.last = None                             # the last inspection (golden, aligned, result, defects ranked): cards
        self.films: list[str] = []

    # ------------------------------------------------------------------ pictures

    def _save(self, sub: str, name: str, img: np.ndarray, exact: bool = False) -> str:
        """Every picture as PNG, so it is exact pixel by pixel when zoomed (JPEG moved the colour of one pixel in seven
        on a map, and blurred the rims of 1 px strokes); 0.2 - 0.4 s for a 8192 x 1500 film. `exact` is kept for the
        callers, every picture is exact now."""
        d = self.folder / sub
        d.mkdir(parents=True, exist_ok=True)
        path = d / f"{name}.png"
        ok, buf = cv2.imencode(".png", img, [cv2.IMWRITE_PNG_COMPRESSION, 3])
        buf.tofile(str(path))
        return str(path)

    def _clear(self, sub: str):
        d = self.folder / sub
        if d.exists():
            for f in d.iterdir():
                f.unlink()

    # ------------------------------------------------------------------ teach

    def teach(self, films: list[str], objs, groups, levels: dict | None = None) -> dict:
        """Teach 1-4 over the films; `objs` / `groups` are film 1's regions and groups from regions_core; `levels`
        {always, ever, thin_core} where the maps are cut from InkProb (the defaults when left out)."""
        t0 = time.perf_counter()
        self._clear("teach")
        first = _read(films[0])
        golden = GoldenTemplate.from_frame(first)                              # Teach 1
        golden.set_levels(**(levels or {}))
        model = PrintModel(name="lab")
        model.golden = golden
        summary = regions.build(golden, model, objs, groups)                   # Teach 2
        pics = {}
        films_out = [{"path": films[0], "role": "golden", "message": "the golden", "align": None}]
        align = None                                                           # film 2's, for the summary
        for n, path in enumerate(films[1:], 2):
            film = _read(path)
            if film.shape != golden.shape:
                films_out.append({"path": path, "role": "failed", "message": f"{film.shape[1]} x {film.shape[0]}, "
                                  f"the golden is {golden.shape[1]} x {golden.shape[0]}", "align": None})
                continue
            a = aligner.align(golden.gray, film)                               # Teach 3
            aligned = aligner.warp_to_golden(film, a.golden_to_frame, golden.shape, golden.ink_is_dark) if a.found else None
            al = self._alignment("teach", golden, film, a, aligned, f"_{n}")   # every film's steps are drawn
            pics.update(al.pop("pictures"))
            align = align or al
            if not a.found:
                films_out.append({"path": path, "role": "failed", "message": a.message, "align": al})
                continue
            golden.accumulate(aligned)                                         # Teach 4
            films_out.append({"path": path, "role": "added", "message": f"aligned at {a.score:.2f}", "align": al})
        pics["inkprob"] = self._save("teach", "inkprob", draw.heat(golden.ink_prob), exact=True)   # every film taught, merged
        pics["certainty"] = self._save("teach", "certainty", draw.certainty(golden), exact=True)
        pics["thin"] = self._save("teach", "thin", thin_picture(golden), exact=True)
        pics["eroded"] = self._save("teach", "eroded", erosion_picture(golden), exact=True)
        for key, mask in (("ink_always", golden.ink_always), ("ink_ever", golden.ink_ever), ("ink_thin", golden.ink_thin)):
            pics[key] = self._save("teach", key, draw.final_map(mask), exact=True)      # the three maps, each on its own
        self.model, self.films = model, list(films)
        p = golden.thin_parts()
        certain = p["certain"] > 0
        maps = {"golden_ink": int(cv2.countNonZero(golden.mask(golden.gray))), "certain": int(certain.sum()),
                "ink_always": int((golden.ink_always > 0).sum()), "ink_ever": int((golden.ink_ever > 0).sum()),
                "ink_thin": int((golden.ink_thin > 0).sum()), "core": int((p["core"] > 0).sum()),
                "rim": int((certain & (golden.ink_always == 0)).sum()), "levels": golden.levels}
        return {"width": golden.shape[1], "height": golden.shape[0], "threshold": golden.threshold,
                "inkIsDark": golden.ink_is_dark, "taught": golden.taught_count, "regions": summary,
                "rois": len(model.rois), "films": films_out, "align": align, "maps": maps, "pictures": pics,
                "ms": round((time.perf_counter() - t0) * 1000, 1)}

    def limits(self, group: int, **limits) -> int:
        """A group's limits (RoiLimits fields); written to the model's model.json at once."""
        if self.model is None:
            raise ValueError("no model: teach or open one")
        n = regions.set_limits(self.model, group, **limits)
        if n and self.model_folder is not None:
            self.model.save_json(self.model_folder)
        return n

    def save(self, folder: str) -> dict:
        """The taught model as a folder (model.json, golden.png, inkprob.png, regions.png), for LabInspect."""
        if self.model is None:
            raise ValueError("nothing taught yet")
        _keep_limits(self.model, Path(folder))
        self.model.save(Path(folder))
        self.model_folder = Path(folder).resolve()
        return {"folder": str(self.model_folder), "files": sorted(f.name for f in Path(folder).iterdir())}

    def open(self, folder: str) -> dict:
        """A model saved by LabTeach: what it holds and its golden and regions as pictures."""
        self.model = PrintModel.load(Path(folder))
        self.model_folder = Path(folder).resolve()
        g = self.model.golden
        self._clear("model")
        groups = sorted({r.group for r in self.model.rois})
        return {"folder": str(Path(folder).resolve()), "name": self.model.name, "width": g.shape[1],
                "height": g.shape[0], "threshold": g.threshold, "inkIsDark": g.ink_is_dark,
                "taught": g.taught_count, "rois": len(self.model.rois), "levels": g.levels,
                "groups": [{"group": k, "regions": sum(1 for r in self.model.rois if r.group == k),
                            **_limits_out(first.limits)}
                           for k in groups for first in [next(r for r in self.model.rois if r.group == k)]],
                "pictures": {"golden": self._save("model", "golden", g.gray),
                             "regions": self._save("model", "regions", draw.draw_regions(g.gray, self.model, names=False)),
                             "inkprob": self._save("model", "inkprob", draw.heat(g.ink_prob), exact=True)}}

    def card(self, index: int) -> str:
        """The last inspection's defect `index` (worst first) zoomed: golden | film | missing / extra."""
        if self.last is None:
            raise ValueError("inspect a frame first")
        golden, aligned, result, ranked = self.last
        if not 0 <= index < len(ranked):
            raise ValueError(f"defect {index}: there are {len(ranked)}")
        return self._save("inspect", f"card_{index:02d}",
                          draw.defect_card(golden, aligned, result, ranked[index], region_map=self.model.region_map))

    def _alignment(self, sub: str, golden: GoldenTemplate, frame: np.ndarray, a, aligned, suffix: str = "") -> dict:
        """Teach 3.1-3.3 (and Inspect 1): coarse pass, fine pass and fit, second pass, before / after; the pictures
        named coarse{suffix}... (Teach: _n for film n)."""
        k = lambda name: name + suffix
        pics = {k("coarse"): self._save(sub, k("coarse"), draw.draw_coarse(golden.gray, frame, a))}
        if a.first_fit is not None:
            pics[k("fine")] = self._save(sub, k("fine"), draw.draw_fine(frame, a.fine_anchors, a.first_fit, "first fit", 20))
        if a.second_fit is not None:
            straight = aligner.warp_to_golden(frame, a.first_fit, golden.shape, True)
            pics[k("second")] = self._save(sub, k("second"), draw.draw_fine(straight, a.second_anchors, a.second_fit, "second fit", 50))
        if aligned is not None:
            pics[k("before_after")] = self._save(sub, k("before_after"), draw.side_by_side(
                draw.overlay_rg(golden.gray, frame, golden.ink_is_dark), draw.overlay_rg(golden.gray, aligned, golden.ink_is_dark)))
        kept = sum(1 for x in a.coarse_anchors if x.status == "kept")
        return {"found": a.found, "message": a.message, "coarseKept": kept, "coarseTried": len(a.coarse_anchors),
                "coarse": _fmt(a.coarse_map) if a.coarse_map else None,
                "firstFit": _fmt(a.first_fit) if a.first_fit else None,
                "secondFit": _fmt(a.second_fit) if a.second_fit else None,
                "final": _fmt(a.golden_to_frame), "residual": round(a.residual, 2), "used": a.used, "tried": a.tried,
                "score": round(a.score, 3), "fine": a.fine,
                "anchors": [{"status": x.status, "score": round(x.score, 3)} for x in a.fine_anchors],
                "pictures": pics}

    # ------------------------------------------------------------------ inspect

    def inspect(self, path: str) -> dict:
        """A frame from a file through the inspector's steps, every step drawn."""
        if self.model is None:
            raise ValueError("teach first: there is no model")
        golden = self.model.golden
        frame = _read(path)
        self._clear("inspect")
        self.last = None
        result = inspector.inspect(frame, self.model)
        pics = {"frame": self._save("inspect", "frame", frame)}
        out = {"what": path, "passed": result.passed,
               "located": result.located, "summary": result.summary, "reason": result.reason,
               "locateMs": round(result.locate_ms, 1), "compareMs": round(result.compare_ms, 1)}
        if result.align is not None:
            al = self._alignment("inspect", golden, frame, result.align, result.aligned if result.located else None)
            pics.update(al.pop("pictures"))
            out["align"] = al
        if result.located:
            aligned = result.aligned
            pics["shifts"] = self._save("inspect", "shifts", draw.draw_shifts(aligned, result, self.model, 10))
            pics["compare"] = self._save("inspect", "compare", draw.draw_difference(aligned, result))
            pics["blobs"] = self._save("inspect", "blobs", draw.draw_blobs(aligned, result))
            pics["result"] = self._save("inspect", "result", draw.draw_final(aligned, result, self.model), exact=True)
            # every defect, worst first; its zoomed card is drawn when asked for (card), a bad film has hundreds.
            # A region failed as a whole (NoMatch, InkLow, InkHigh) has no blob: it is a row of its own, first
            whole = []
            for r in result.rois:
                roi = next((x for x in self.model.rois if x.name == r.roi_name), None)
                if r.passed or r.code.value not in ("NoMatch", "InkLow", "InkHigh") or roi is None:
                    continue
                whole.append(SimpleNamespace(code=r.code, roi_name=r.roi_name, area_px=roi.area_px, x=roi.x, y=roi.y,
                                             w=roi.w, h=roi.h, region_label=roi.label, text=f"{r.code.value} {r.roi_name}: {r.reason}"))
            ranked = whole + sorted((d for d in result.defects if d.code.value != "NotFound"),
                                    key=lambda d: (-WEIGHT.get(d.code, 0), -d.area_px))
            self.last = (golden, aligned, result, ranked)
            out["cards"] = [{"code": d.code.value, "region": d.roi_name, "area": d.area_px, "x": d.x, "y": d.y,
                             "text": getattr(d, "text", None) or str(d)} for d in ranked]
            out["blobs"] = {"all": len(result.blobs), "dropped": sum(1 for b in result.blobs if b[5] is None)}
        out["failed"] = [{"region": r.roi_name, "code": r.code.value, "match": round(r.match_score, 3),
                          "inkRatio": round(r.ink_ratio, 2), "shift": [round(r.shift[0], 1), round(r.shift[1], 1)],
                          "reason": r.reason} for r in result.rois if not r.passed]
        out["defects"] = [{"code": d.code.value, "region": d.roi_name, "area": d.area_px, "x": d.x, "y": d.y,
                           "w": d.w, "h": d.h} for d in result.defects]
        out["pictures"] = pics
        return out


def _limits_out(lim) -> dict:
    """A region's limits as LabInspect shows them."""
    return {"tolerance": lim.tolerance_px, "minArea": lim.min_defect_area_px, "minThickness": lim.min_defect_thickness_px,
            "matchMin": lim.match_score_min, "inkMin": lim.ink_ratio_min, "inkMax": lim.ink_ratio_max}


def _keep_limits(model: PrintModel, folder: Path) -> None:
    """Taught again into a folder that holds a model: each group keeps the limits set on it (LabInspect's), so
    teaching again does not undo them."""
    old = folder / "model.json"
    if not old.exists():
        return
    try:
        rois = json.loads(old.read_text(encoding="utf-8"))["rois"]
    except (OSError, ValueError, KeyError):
        return
    kept = {r["group"]: r["limits"] for r in rois if r.get("group")}
    for roi in model.rois:
        if roi.group in kept:
            for name in ("tolerance_px", "min_defect_area_px", "min_defect_thickness_px", "match_score_min",
                         "ink_ratio_min", "ink_ratio_max"):
                if name in kept[roi.group]:
                    setattr(roi.limits, name, type(getattr(roi.limits, name))(kept[roi.group][name]))


def erosion_picture(golden: GoldenTemplate) -> np.ndarray:
    """The erosion alone, as the notes draw it (Teach 4.2, "Mài bớt"): certain ink it keeps white, what it takes
    yellow - thin strokes too, before the thin ink is given back."""
    p = golden.thin_parts()
    img = np.full(golden.shape + (3,), 11, np.uint8)
    certain = p["certain"] > 0
    img[certain] = draw.MAP_RIM
    img[certain & (p["eroded"] > 0)] = draw.WHITE
    return img


def thin_picture(golden: GoldenTemplate) -> np.ndarray:
    """Thick and thin ink, as the notes draw them (Teach 4.2, "Dày hay mỏng"): the core white, the thick ink round it
    grey, thin ink green, the film dark. The rim the erosion takes is the check map's, not shown here."""
    p = golden.thin_parts()
    img = np.full(golden.shape + (3,), 11, np.uint8)
    certain = p["certain"] > 0
    img[certain & (p["thick"] > 0)] = draw.MAP_THICK
    img[p["core"] > 0] = draw.WHITE
    img[p["thin"] > 0] = draw.MAP_THIN
    return img
