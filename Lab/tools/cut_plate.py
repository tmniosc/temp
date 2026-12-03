# -*- coding: utf-8 -*-
"""
Cut the LG plate (three prints of one panel, one above the other) into the files the lab programs open, once:

    inputs/lg_panel_1.png, lg_panel_2.png, lg_panel_3.png   the three prints, 8192 x 1500 each: the golden and the films
    inputs/lg_panel_1_wide.png                                panel 1 with 120 px of film round it: Inspect's test cases

    .venv/Scripts/python tools/cut_plate.py                   # inputs/LineScan_20261022_160558_721_F2.png
    .venv/Scripts/python tools/cut_plate.py other_plate.png   # another plate laid out the same way
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src" / "backend"))
from lab import cases  # noqa: E402


def main(argv):
    plate = Path(argv[0]) if argv else cases.INPUTS / cases.PLATE
    for path in cases.cut_plate(plate, cases.INPUTS):
        print(path)


if __name__ == "__main__":
    main(sys.argv[1:])
