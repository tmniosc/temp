# Line camera lab

The lab of the docs (`docs/vision_lab`) as one program, **LineCameraLab** (`LineCameraLab.sln`), its window in two parts, a bar on top to go from one to the other:

- **Teach** (Phần 1 · Teach): a golden picture split into **regions** (listed under the pipeline, one row each: group, size, ink; a row picks the region on the map, the mouse over the list shows its measures; Ctrl / Shift pick several, a right click or Delete deletes them: the backend groups and teaches without them until the next split), the regions **grouped by how alike their pieces are**, then the model taught from the films: film 1 is the golden, every further film is aligned onto it and its ink added (InkProb, InkAlways, InkEver, InkThin). It is taught again and saved to `models/<golden's name>` by itself after every change.
- **Inspect** (Phần 2 · Inspect): a saved model against a frame: a test case drawn on panel 1 of the LG plate, or a picture from a file. The frame is aligned onto the golden, every region pulled back onto it, compared with its tolerance, the blobs left named, PASS / FAIL.

Regions are grouped by DINOv2 embeddings (or the Fourier descriptor) of their pieces, pieces compared only with pieces of about their size, as many groups as the picture has kinds of region. The groups are not named (G1, G2... biggest first); in Teach a group's limits are set (tolerance and smallest defect first, the two a kind of print changes), and Inspect checks with them.

**How the work is split:**
- **C# (WinForms):** the window and its two parts; each part lives the whole run, so going back and forth keeps what each shows, and Inspect opens the model Teach saved since it last looked.
- **Python:** one backend, with all the algorithm; each part starts its own worker. It runs as a separate process and talks to the window over JSON-RPC 2.0 on stdio (Content-Length framing, like LSP). Each step writes its picture to `%TEMP%\LineCameraLab\<program>` and hands back the path.

```
Lab/
  LineCameraLab.sln          the solution: LineCameraLab (src/lab)
  src/backend/
    lab_backend.py           the JSON-RPC worker: load / group / remove (regions), teach / limits / saveModel,
                             openModel / inspect, ping / shutdown
    regions_core.py          ink (Otsu), merge (fixed, graph, DBSCAN or none), regions, groups (by pieces)
    dino.py                  DINOv2-small or -base embeddings of the pieces (optional: onnxruntime +
                             models/dinov2_small.onnx, models/dinov2_base.onnx)
    lab/                     teach and inspect, ported from the C# program (Inspection/*.cs):
      golden.py              the golden: Otsu, InkProb, InkAlways, InkEver, InkThin
      aligner.py             coarse pass, fine pass and fit, second pass; local shift of a region
      regions.py             the regions and groups as the model's label map, each region whole, named G{g}-{nn}
      model.py               the model: regions and their limits, saved as a folder
      inspector.py           align, pull back, compare with tolerance, blobs, Cuts / Joins, PASS / FAIL
      result.py              defect codes, results
      cases.py               the LG plate cut into its panels (cut_plate); the 11 test cases drawn on panel 1; the judge
      draw.py                the picture of every step
      session.py             what the worker holds between calls: films, model, last inspection
    lab_check.py             checks numpy + cv2 before the worker starts (stdlib only)
    requirements.txt
  src/shared/                compiled into both programs (linked, no third project)
    LabWindow.cs             the program's name and data folder; what a window gives automation
    LabWorker.cs             finds Python, checks the packages, starts the worker
    PythonBackend.cs         the RPC calls
    PythonSetup.cs           checks the packages, offers to install them into .venv
    PipelineView.cs          the steps as a vertical pipeline in a column left of the map; click a stage to show it
    MapView.cs               the map: zoom, pan, click to pick a region, the regions shaded, or a picture of a step
    Scene.cs                 the picture, the ink mask, each region's ink
    Shots.cs                 the pictures of the steps; the row of views of a stage; reading the replies
    Noir.cs, NoirControls.cs the dark noir theme of the docs, a number box and a radio button drawn in it
    AutomationServer.cs      the automation pipe: drive a window without the mouse (AUTOMATION.md)
  src/lab/                   the program: LineCameraLab.csproj (it compiles shared, teach and inspect), Program.cs,
                             LabForm.cs (the window: the Teach | Inspect bar, both parts in it)
  src/teach/                 Teach: TeachForm.cs, TeachSettings.cs
  src/inspect/               Inspect: InspectForm.cs, InspectSettings.cs
  inputs/                    pictures to open (git keeps only its README): the LG plate and lg_panel_*.png cut from it
  models/                    the models Teach saves, one folder a golden; the DINOv2 models (not in git)
  tools/
    ctl.py                   the automation client, standard library only
    cut_plate.py             the LG plate cut once into inputs/lg_panel_1..3.png and lg_panel_1_wide.png
    run_cases.py             the 11 test cases against a model: a table of the verdicts, the frames to inputs/cases
  AUTOMATION.md              the automation protocol
```

## Run

```bash
.venv/Scripts/python tools/cut_plate.py
```

```bash
.venv/Scripts/python tools/run_cases.py
```

```bash
dotnet run --project src/lab
```

On the first run, if Python lacks `numpy` or `opencv-python-headless`, the UI asks, then creates a `.venv` in the root folder and installs them there.

**Grouping needs two more things**, not installed by the UI: `pip install onnxruntime` and `models/dinov2_small.onnx` (onnx-community/dinov2-small on Hugging Face, the ONNX export of facebook/dinov2-small, Apache-2.0, 88.5 MB). DINOv2-base is a choice too, with `models/dinov2_base.onnx` (onnx-community/dinov2-base, `onnx/model.onnx`, Apache-2.0, 346.6 MB). Without them the regions still split; the Groups stage says what is missing.

**Which Python is used, in this order:**
1. the `LAB_PYTHON` environment variable;
2. a `.venv` in the root folder (or in `src`);
3. `python` on PATH.

**Test the backend alone, without the UI** (the calls of both programs, the error cases included; it draws its own test film and a shifted copy, teaches, saves, opens and inspects; the DINOv2 group calls answer `-32003` without the model):

```bash
.venv/Scripts/python src/backend/lab_backend.py --selftest
```

## Regions and groups: the steps

1. **Ink:** Otsu threshold over the whole picture; the side covering less of it is the ink. The picture must be film only.
2. **Merge:** how the 8-connected pieces of ink become regions, with an **X** (across) and a **Y** (down) value. A Y below X joins the words of a line without joining the lines.
   - **Fixed (px):** as the lab (Teach 2.1): the dense ink (box blur fill ≥ 0.22 in an X × Y window) grown by an X × Y px ellipse, the rest of the ink grown in the room left. Regions under 10 px (dense) / 30 px (sparse) of ink are specks and dropped. About 10 px for the lab's synthetic film, 16 px for the LG plate.
   - **Graph α:** two neighbouring pieces join when their gaps across (gx) and down (gy) satisfy (gx / (αX s))² + (gy / (αY s))² ≤ 1, s = the longer side of the smaller piece's box: big print may sit further apart than small print, and a speck does not stick to the letter beside it. Neighbours come from a distance transform with labels; regions under 30 px of ink are dropped. A circuit whose ink is one connected piece stays one region.
   - **DBSCAN:** the same neighbours and score as Graph α, **eps X / Y** in place of α; a piece with at least **Min** pieces (itself counted) scoring 1 or less is a core; cores join through those neighbours, a piece near a core joins the nearest, any other piece is a region of its own; regions under 30 px of ink are dropped. Min 1 or 2 is Graph α itself. Measured at Graph α's values (LG 0.7 × 0.6, 0-22.jpg 0.2): Min 3 gives 10 / 224 / 232 regions against 11 / 205 / 240 (the LG crop loses its two-speck region), Min 5 breaks the logo and the letters into single pieces (102 on the LG crop). An HDBSCAN merge was tried before it (no eps, a smallest region in pieces) and dropped: no setting gave the LG crop's 11 regions.
   - **None:** no merge; every 8-connected piece of ink with at least 30 px is a region of its own.
3. **Regions:** each region is its own ink pixels, nothing drawn round them; the UI shades its convex hull.
4. **Groups**, by pieces:
   - **Pieces:** every 8-connected piece of every region, however small: none is left out (no least ink, no frames or marks set aside), so every region is grouped and every piece weighs in by its ink.
   - **Embed:** each piece's own ink, black on white, padded to a square (so its size drops out), 224 × 224 px, into DINOv2-small or DINOv2-base (**Model**), or the **Fourier** descriptor of the piece's outer outline (128 points, |c₂..c₉| and |c₋₁..c₋₈| over |c₁|; two pieces exp(−d² / 2·0.4²) alike; 0.03 s for the LG crop against 7.5 s, no turns); the CLS token, L2-normalised (384 or 768 numbers); two pieces are as alike as the cosine.
   - **Two regions:** each piece of A takes its best cosine match among the pieces of B, **only among pieces at most 2× apart in size** (others count 0); the mean over A's pieces, **weighted by their ink**, is A → B; the similarity is **the lower** of A → B and B → A. On 0-22.jpg a big trace with 27 dots on it was 0.95 like a lone dot counted piece by piece and averaged both ways, 0.55 weighted by ink, 0.09 with the lower way too (the dot finds itself among the dots, the trace finds nothing in the dot). A region of letters matches another letter by letter; a logo matches no letter, as no letter is near its size.
   - **Groups**, by one of three methods on the similarity:
     - **Linkage:** average linkage, cut so that the regions of a group are on average at least **Similarity** alike (0.50).
     - **HDBSCAN:** no threshold; **Min group** (2) is the smallest group and the neighbour count for the core distance. It keeps the groups that stay together over the widest range of distances (excess of mass); the whole picture is never one group. Written in numpy in `regions_core.hdbscan`, as scikit-learn is not needed for anything else.
     - **Affinity:** Affinity Propagation. Each region picks an exemplar among the regions by messages passed between them; **Preference** (0.50) is how readily a region is its own exemplar, higher giving more groups. Also in numpy (`regions_core.affinity_propagation`). It tends to split one big, even group into a few of about the same size: on 0-22.jpg the 194 pads come out as 112 + 82 at 0.50 and stay together only at 0.10 or lower.
     - Every way, a region like no other is a group of one.
   - **Turns** > 1 averages every embedding over the crop turned to 0, 360/turns, ... degrees, as the model is not turn-invariant. About 60–90 ms a piece a turn on a CPU; each turn count is embedded once a picture.

Measured on LG panel 1: fixed 16 × 16 px gives 37 regions at block level, fixed 24 × 6 px 52 at line level (each English line apart from the Thai line under it, the words of a line together), graph α 0.5 × 0.5 48 regions. Measured with ink weights and the lower way, graph α 0.7 × 0.6, every piece counted. LG crop (11 regions, 139 pieces, about 8 s to embed): the seven labels are 0.53–0.96 alike (Program with its frame counted is the 0.53); the LG logo with its letters and the power button 0.59; either of those with any label 0.42 at most. A cut at 0.40 or 0.50 gives G1 the seven labels, G2 the logo and the button, G3 the two specks; 0.60 leaves Program and the logo and the button on their own. Whole regions alone could not do this: the LG region is more like the labels (0.77) than like the power button (0.58), as the model sees its letters. 0-22.jpg (205 regions, 275 pieces), cut 0.5: groups of 194, 6 and 4 and one of one. Whole LG panel (240 regions, 1 657 pieces, 91 s), cut 0.5: 198 (specks: ink 45 px at the median, 501 at most), 24 (the print), 9, 2, 2, 2, 2.

With pieces under 30 px of ink, frames and marks left out (as before), the same cuts gave: LG crop the same two groups with the specks alone; the whole panel 28, 23, 2, 2, 2, 2 with 181 regions alone (361 pieces, 20 s).

## The window

**Teach** and **Inspect** on the bar on top: the part shown is drawn white, the other one waits as it was. **Restart backend** beside them stops the Python worker of the part shown and starts it again. Both parts have the docs' dark noir theme: black and greys, square corners, headings as white cards with black capitals, buttons that turn white on hover, a dark title bar. The pipeline is a column left of the map; the side panel on the right holds every config, whatever the stage, and scrolls. Wheel zooms, drag pans, double click fits. A stage that shows the backend's pictures has a row of views above its text (coarse, fine, before / after...); pictures of one size keep the zoom when switched, so two steps can be compared at one place.

### Teach

- **Golden picture:** **Browse...** a picture (png, jpg, bmp, tif): film 1.
- **Films:** a list, one row a film with what teaching made of it (aligned at a score, or why not), the merged ink the last row; the row picked is drawn white. **Add film...** (films 2, 3..., several at once), **Remove film** (the one picked, or the Delete key; not the golden), **Clear films**. **Each film has its own pipeline**, the row picked is the one shown:
  - **film 1, the golden:** 0 · Original, 1 · Ink mask, 2 · Regions, 3 · Groups (below);
  - **film 2, 3...:** 0 · Original (that film in grey), 1 · Ink mask (its ink by the golden's threshold, as teaching reads it, white; in orange the faint ink its own Otsu threshold would count and the golden's misses), 2 · Align (that film onto the golden);
  - **Merged ink**, everyone's: 0 · InkProb, 1 · Maps.
  - Switching keeps the step shown when the other pipeline has it (Original, Ink mask).
- **The steps:**
  - **Original:** the picture in grey, as the backend reads it.
  - **Ink mask:** the whole Otsu mask (white = ink), before specks are dropped; the box gives the threshold and whether the ink is dark or bright.
  - **Regions** (golden): the film darkened, dropped ink grey, and the ink of every region in its own colour (the picked one white); the box gives the merge and the region count.
  - **Groups** (golden): the regions grouped (embedded the first time it is clicked): the ink of every group in its colour with its tag (G1, G2... biggest first). With a region picked, its ink goes white and every other region's ink takes a heat map colour by how alike it is to the picked one: dark blue 0, blue, cyan, green, yellow, red 1, with the similarity written over it.
  - **Align** (film 2, 3...): that film onto the golden: Coarse (anchors on the small pictures), Fine (search windows, the anchors kept, each one's residual against the fit as an arrow 20× longer), Second pass, Before / after (golden ink red, film ink green, yellow where they sit on each other).
  - **InkProb** (merged ink): the share of films in which a pixel is ink, after each film was added.
  - **Maps** (merged ink): Certainty (InkAlways white, InkEver only orange, InkThin green), Thick / thin (how InkAlways and InkThin are cut), Histogram (the Otsu threshold), Regions (each in its group's colour).
  - The steps of teaching (Align, InkProb, Maps) teach the first time they are opened.
- **Region config:** None (every piece a region), Fixed (px) X / Y, Graph α X / Y, or DBSCAN X / Y / Min; changing a value splits the picture again (or **Find again**).
- **Group config:** **Model** (DINOv2-small, -base or Fourier); **Linkage** with **Similarity ≥**, **HDBSCAN** with **Min group** or **Affinity** with **Preference**; **Turns**. Changing one groups again (or **Group**).
- **Group limits** (under Group config): pick the **Group** of the saved model, then its regions' limits: **Tolerance** (px) and **Smallest defect** (px), the two that change from one kind of print to another (the program's presets are pairs of them: Area, Icon, Symbol 2 / 24, Text 2 / 16, Trace 1 / 16, Pad 2.5 / 40); **Thinnest defect** (px, 2), **Match min** (0.55, below it NoMatch) and **Ink ratio** (0.80 to 1.20, outside it InkLow / InkHigh). Changing one writes it into the saved model's `model.json` at once (a teach after keeps it); Inspect, shown again, opens the model with it.
- **Teach** (left column, under the pipeline): **Teach** (now; it also teaches by itself half a second after the golden, the films, the regions or the groups change, and every teach saves the model to `models/<golden's name>`: `model.json`, `golden.png`, `inkprob.png`, `regions.png`); where the maps are cut from InkProb: **InkEver ≥** (6), **InkAlways lack ≤** (10: certain ink where 255 − InkProb is at most this, InkProb 245 and up) and **Thin stroke ≤** (1.5 px), kept in `model.json`; the views of the stage and what it measured.
- **Region info** (left column, at the bottom): click a region to see its box, ink, pieces and holes, its group and the regions most alike to it; right-click drops the pick.
- **Kept between runs** in `%LOCALAPPDATA%\LineCameraLab\LabTeach\settings.json`: the picture, the films, the merge, the grouping, the stage shown, the region picked, the model folder. The window's size and the part shown: `%LOCALAPPDATA%\LineCameraLab\Lab\settings.json`.

### Inspect

- **Model:** its groups' limits are set in Teach (shown on 0 · Model). **Load model** opens the model Teach saved last (named in `%LOCALAPPDATA%\LineCameraLab\model.txt`; Inspect opens it at start too, and again whenever it is shown after Teach saved it); the button brings it over at any time. Saving again over a model keeps each group's limits.
- **Frame:** **Open frame...** a picture: a line-scan frame, or a test case written by `tools/run_cases.py` to `inputs/cases/<case>.png`; **Inspect** runs it again.
- **Pipeline:**
  - **0 · Model:** the golden, its regions, InkProb; the groups and their limits.
  - **1 · Frame:** what is inspected.
  - **2 · Align:** the frame onto the golden: Coarse, Fine, Second pass, Before / after.
  - **3 · Local shifts:** every region matched again within ±8 px of where the alignment puts it; arrows 10× the shift.
  - **4 · Compare:** golden ink missing in the frame (red) and extra ink (blue), what is left beyond each region's tolerance band.
  - **5 · Blobs:** every blob, grey when dropped by the size limits, the rest named by what they do to the print.
  - **6 · Result:** PASS / FAIL, the regions that failed and why; the whole frame with every defect's own pixels painted by kind, one colour a kind (Open red, Short magenta, Missing blue, Void yellow, Spot orange; a region failed as a whole over its shape: NoMatch cyan, InkLow lavender, InkHigh brown), no box or name; the table's Defect column in the same colours; a table of every defect (#, defect, region, area, place): the regions failed as a whole (NoMatch, InkLow, InkHigh) first, then the blobs worst first; one kind or all (the list above it, with how many of each; **Whole frame** beside it puts the whole picture back); the row picked on the map, zoomed as golden | film | its own pixels (or its region's shape) in its kind's colour, drawn when picked.
- **Kept between runs** in `%LOCALAPPDATA%\LineCameraLab\LabInspect\settings.json`: the model, the frame, the stage shown; the next start inspects it again.

## Driving it without the mouse

In Debug builds (or with `LAB_AUTOMATION=1`) each part opens a named pipe that runs the same handlers as the mouse: open a picture, click a stage or a button, set a value, pick a region, run the window's own commands (teach, save the model, a test case...), wait for the backend, read the state, save a screenshot. Focus and screen are not needed. `python tools/ctl.py state`, `python tools/ctl.py --app inspect state`; the protocol is in [AUTOMATION.md](AUTOMATION.md).

## RPC

| Method | Returns |
|---|---|
| `load(path, merge=10, merge_y=None, mode='fixed', alpha=0.5, alpha_y=None, eps=0.5, eps_y=None, min_samples=3)` (mode fixed, graph, dbscan or none) | size, Otsu threshold, ink polarity, the merge used, the whole ink mask (`inkMask`, base64 PNG), with mode `graph` the piece count; per region: id, layer, box, ink px, pieces, holes, `hull` (convex hull, picture pixels), mask (base64 PNG cut to the box) |
| `group(similarity=0.5, turns=1, model='small', method='linkage', min_size=2, preference=0.5)` | the regions of the last load grouped (`model` small, base or fourier, `method` linkage, hdbscan or affinity): `model`, `method`, `minSize`, `preference`, `converged` (Affinity Propagation settled), `ids`, `sim` (how alike every pair of regions is by their pieces, rows and columns in the order of `ids`), `groups` (region ids, biggest group first, every region in one), `pieces` (region, box, ink: every 8-connected piece), `embedMs` (once a turn count and model), `ms` (the grouping) |

| `cases()` | the test cases: `name`, `film` (what each shows) |
| `teach(films)` | film 1 (the picture loaded) as the golden, its regions in the groups of the last `group`, every further film aligned and added: `width`, `height`, `threshold`, `inkIsDark`, `taught`, `regions`, `rois`, `films` (`path`, `role`, `message`), `align` (film 2: coarse, first fit, second fit, final, `used`, `tried`, `residual`, `score`), `maps` (pixel counts), `pictures` (`{name: path}`), `ms` |
| `limits(group, tolerance, min_area)` | `regions`: how many took that tolerance (px) and smallest defect (px) |
| `card(index)` | `picture`: defect `index` of the last inspection (worst first) zoomed, drawn now |
| `saveModel(folder)` / `openModel(folder)` | the folder and its files / the model: size, threshold, `taught`, `rois`, `groups` (`group`, `regions`, `kind`), `pictures` |
| `inspect(path)` | a frame from a file: `passed`, `located`, `summary`, `reason`, `align`, `failed` (region, code, match, ink ratio, shift, reason), `defects`, `blobs`, `cards`, `pictures` |

**Error codes:**
- The standard JSON-RPC codes.
- `-32001`: the picture cannot be read, or teaching / inspecting failed ( a film of another size...).
- `-32002`: a value of the right type but out of range (a mode other than fixed, graph, dbscan or none, eps or eps_y outside 0.05–5, min_samples outside 1–50, merge outside 2–200, merge_y outside 1–200, alpha or alpha_y outside 0.05–5, similarity outside 0–1, turns outside 1–8, a model other than small, base or fourier, a method other than linkage, hdbscan or affinity, min_size outside 2–50, preference outside 0–1, tolerance outside 0–10 or min_area outside 1–5000, a test case not in the list, film 1 not the picture loaded), or `group` / `teach` before any `load`.
- `-32003`: `group` without onnxruntime or without the file of the DINOv2 model asked for.

## Matches the lab

Teach and inspect are a port of the earlier Python lab (`src/lab/src/filmvision` at git `de43a25`, itself a port of the C# program) and give its numbers on the LG plate: film 2 aligned with 10/10 coarse anchors, the first fit on 7 anchors at 1.12 px, the second pass on 8/13 at 4.02 px; certain ink 313 540 and InkEver 736 427 px from panels 1 + 2, certain 94 526 once the faint panel 3 is added. Of the 11 test cases (`tools/run_cases.py`), 7 come out as expected with G1 at 16 px (open, short, missing, void, spot, wrong_text, not_found); faded_text is not caught since the match score reads the region's shape grown by its tolerance + 2 px (inside solid ink it read grain, NoMatch by chance; the C# program does the same since 1.4.1).


The fixed merge is a self-contained port of the earlier Python lab's `regions.build`, with the box shrunk to the ink: the same 29 regions on the lab's synthetic film 1 and the same 37 on LG panel 1 (cut from `inputs/LineScan_20261022_160558_721_F2.png`), before they are cut into 512 px cells. The programs ship no pictures of their own.

## History, 2026-10-31

The object clustering (12 features with weights, Fourier descriptor, DINOv2, cutting the tree by hand, naming groups, saving labels) was taken out when naming the kinds turned out not to be needed. Grouping came back the same day on top of the regions, with DINOv2 only: first whole regions with average linkage (it put the LG logo with the labels, by its letters), then two fixed groups by a look-alike rule on pieces (letters or not), then as above: regions compared by their pieces, as many groups as there are kinds. Nothing in the split depends on it.
