# inputs

Pictures for the lab programs: line-scan frames saved with Save Frame, photos of film, a golden to try.

- Every picture here is ignored by git (a line-scan frame can pass 100 MB, over GitHub's limit); only this README is
  committed, so the folder is always there.
- The lab notes (`docs/vision_lab`) use `LineScan_20261022_160558_721_F2.png`: the LG plate, three prints of one panel, one
  above the other. Cut it once, from `Lab/`:

      .venv/Scripts/python tools/cut_plate.py

  which writes `lg_panel_1.png`, `lg_panel_2.png`, `lg_panel_3.png` (the three prints, 8192 x 1500: the golden and the
  films LabTeach opens) and `lg_panel_1_wide.png` (panel 1 with 120 px of film round it: LabInspect's test cases).
