# -*- coding: utf-8 -*-
"""
The 11 test cases of the lab notes, against a model: panel 1 of the LG plate re-shot (turned 0.6 deg, shifted
(25, -12) px, stretched 0.2 %, noise 2), one defect drawn into it at a place picked from the print; each is inspected
and judged (as expected, found at the place, named right). Each frame is written to inputs/cases/<case>.png, so
Inspect's Open frame... shows every step of it.

    .venv/Scripts/python tools/run_cases.py                    # every case, the model Teach saved last
    .venv/Scripts/python tools/run_cases.py open short          # some of them
    .venv/Scripts/python tools/run_cases.py --model models/lg_panel_1

Needs inputs/lg_panel_1_wide.png (tools/cut_plate.py) and a model taught from lg_panel_1.png.
"""
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src" / "backend"))
import cv2  # noqa: E402

from lab import cases, inspector  # noqa: E402
from lab.model import PrintModel  # noqa: E402


def current_model() -> Path:
    """The model Teach saved last (%LOCALAPPDATA%/LineCameraLab/model.txt)."""
    note = Path(os.environ.get("LOCALAPPDATA", "")) / "LineCameraLab" / "model.txt"
    try:
        return Path(note.read_text(encoding="utf-8").strip())
    except OSError:
        sys.exit("no model: teach one in Teach, or give --model <folder>")


def main(argv):
    model_dir, names = None, []
    it = iter(argv)
    for a in it:
        if a == "--model":
            model_dir = Path(next(it))
        else:
            names.append(a)
    bad = [n for n in names if n not in cases.CASES]
    if bad:
        sys.exit("cases are " + ", ".join(cases.CASES))
    model_dir = model_dir or current_model()
    model = PrintModel.load(model_dir)
    wide = cases.wide()
    out = cases.INPUTS / "cases"
    out.mkdir(parents=True, exist_ok=True)
    print(f"model {model_dir}")
    print(f"{'case':<11} {'expected':<9} {'as exp.':<8} {'place':<6} {'named':<6} result")
    ok_all = 0
    names = names or list(cases.CASES)
    for name in names:
        frame, expected, box = cases.frame(name, model.golden, wide)
        cv2.imencode(".png", frame)[1].tofile(str(out / f"{name}.png"))
        result = inspector.inspect(frame, model)
        ok, at_place, named, found = cases.judge(result, expected, box)
        ok_all += bool(ok)
        yes = lambda v: "yes" if v else "no"
        print(f"{name:<11} {expected:<9} {yes(ok):<8} {yes(at_place):<6} {yes(named):<6} {result.summary}  [{found}]")
    print(f"{ok_all}/{len(names)} cases as expected; frames in {out}")


if __name__ == "__main__":
    main(sys.argv[1:])
