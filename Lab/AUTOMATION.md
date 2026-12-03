# Automation protocol

Both parts of the lab's window, **Teach** and **Inspect**, can be driven from outside without the mouse: a script, or Claude, opens a picture, clicks a stage, sets a value, picks a region, runs a window's own command (teach, save the model, a test case...), waits for the backend and reads back what the window shows.

**What it is, in short:**
- JSON-RPC 2.0 over a named pipe, with the same Content-Length framing as the Python worker.
- Every command runs on the UI thread through the handlers a click runs. So driving the window from the pipe does exactly what the mouse would.
- It needs neither focus nor the window on screen: a minimised window works, and a stray mouse click does not get in the way.

Code: `src/shared/AutomationServer.cs` (server and methods, shared by both), `ILabWindow` in `src/shared/LabWindow.cs` (what each window gives it), `tools/ctl.py` (client, standard library only).

## Turning it on

- **Debug builds:** always on.
- **Release builds:** on only with the environment variable `LAB_AUTOMATION=1`.

## Finding the window

**The pipe:**
- Name: `\\.\pipe\LabTeach.<pid>` (Teach) and `\\.\pipe\LabInspect.<pid>` (Inspect), both in the one LineCameraLab process; `do show` on either brings that part to the front.
- Only the current user can connect (`PipeOptions.CurrentUserOnly`).
- Several clients may connect at once.

**The discovery file:**
- On start, each part writes `%LOCALAPPDATA%\LineCameraLab\<part>\automation.json` (`LabTeach` or `LabInspect`):
  ```json
  {"pipe": "LabTeach.17208", "pid": 17208, "started": "2026-11-03T10:26:15"}
  ```
- When several windows of a program run, the file names the one started last.
- On closing, a window deletes the file if it still names its own pipe.

**How `ctl.py` picks a window:** `--app teach` (the default) or `--app inspect` picks the program, then, in this order:
1. `--pipe NAME` or `--pid N`, if given;
2. the pipe named in that program's discovery file, if it is still open;
3. the only pipe of that program, if there is just one.

## Framing

Each message is a header block and a UTF-8 JSON body, as in LSP:

```
Content-Length: 61\r\n
\r\n
{"jsonrpc":"2.0","id":1,"method":"stage","params":[3]}
```

**Params:** positional (an array) or named (an object); both work. Optional params may be left out.

**Method names:** camelCase on the wire.

**Errors:** a JSON-RPC error object. A message such as "no control named 'x'" or "stage 9: there are 7" comes back as `-32000`.

## Methods

Commands that start work (`click`, `set`, `open`, `stage`, `pick`, `do`) return as soon as the handler has started. The backend may still be splitting, grouping, teaching or inspecting. Call `waitIdle` before reading the result.

| Method | Params | Does | Returns |
|---|---|---|---|
| `state` | — | Nothing; reads the window. | The state object (below). |
| `controls` | — | Nothing; lists what can be driven. | `[{name, type, text, value, checked, enabled}]` |
| `click` | `name` | A button: `PerformClick()`, so its Click handler runs. A radio button: `Checked = true`, so its CheckedChanged handler runs. | `true` |
| `set` | `name, value` | A number box: `Value = value`, clamped to its range, so its ValueChanged handlers run (the merge or grouping is redone after the debounce). | The value set, after clamping. |
| `open` | `path` | Teach: what **Browse...** does once a file is picked (the dialog itself is not driven). Inspect: inspects that frame file. | `true` |
| `stage` | `index` | Clicks a pipeline stage (the stages of each program are below). | `true` |
| `do` | `action, arg=null` | A window's own command (below), as its button does without the dialog. | `true` |
| `pick` | `id, clear=false` | A left click on region `id` (`-1` is empty film, which drops the pick); `clear=true` is a right click. | `true` |
| `fit` | — | A double click on the map: fit the picture. | `true` |
| `waitIdle` | `timeoutMs=300000` | Waits until no backend call is under way and no change waits on its debounce timer. Errors on timeout. | The state object. |
| `screenshot` | `path, what="window"` | Saves a PNG of the whole window (`"window"`) or of the map alone (`"map"`), drawn by the controls themselves. A minimised window is opened off screen without being activated for the drawing, then minimised again: it never shows and never takes the focus. | The full path. |

### Teach

**Stages:** each film has its own pipeline, picked with `do film n` (a row of the Films list), and the ink merged of all of them is the last row (`do film all`); `stage` takes the index in the pipeline shown:
- film 1, the golden: 0 original, 1 ink mask, 2 regions, 3 groups;
- film 2, 3...: 0 original, 1 ink mask (by the golden's threshold; faint ink, by its own Otsu only, orange), 2 align (that film onto the golden);
- all (merged ink): 0 InkProb, 1 maps.

Groups groups the regions the first time; align, InkProb and maps teach the first time (grouping first if needed).

**`do` commands:**

| Action | Arg | Does |
|---|---|---|
| `show` | — | Brings Teach to the front of the lab's window. |
| `addFilm` | path | Adds a film (2, 3...). |
| `removeFilm` | `n` (optional) | Drops film n, or the film picked (not the golden); the next film is picked. |
| `clearFilms` | — | Drops films 2.. |
| `film` | `n` or `all` | Shows that film's pipeline (1 the golden, 2.. a film added) or the merged ink's, on the same step when it has one. |
| `deleteRegions` | `ids` | Deletes those regions (`"12,15,40"`), as the Regions list's right click: out of the map and the list, grouped again if they were grouped, taught again. |
| `teach` | — | Teaches now (it also does by itself after a change) and saves the model to `models/<golden's name>`: film 1 the golden, its regions in the groups of its 3 · Groups, every further film aligned and its ink added. |
| `limits` | `group=tolerance,smallest` | A group's tolerance and smallest defect, px (`1=2,16`), written into the saved model. Also the `limits.*` number boxes below (for the group picked in the Group list, `limits.group`). |
| `restart` | — | Stops this part's Python worker and starts it again (the bar's **Restart backend**). |

**Every config is shown on every stage** (Region config, Group config, Teach, Region info): its buttons, radios and number boxes work from any stage.

**What `click` takes:**
- A button by its text: `Browse...`, `Add film...`, `Remove film`, `Clear films`, `Find again`, `Group`, `Teach`. The ones with `...` open a dialog, so use `open` or `do` instead.
- A radio button by its name: `mode.none`, `mode.fixed`, `mode.graph`, `mode.dbscan` (merge), `model.small`, `model.base`, `model.fourier`, `method.linkage`, `method.hdbscan`, `method.affinity` (grouping), and `view.<name>`: the picture of the stage shown (align `coarse`, `fine`, `second`, `before_after`, of the film picked; InkProb `inkprob_2`, `inkprob_3`...; maps `certainty`, `thin`, `histogram`, `regions`).

**What `set` takes:** the number boxes, by name:

| Name | Range |
|---|---|
| `merge.x`, `merge.y` | 2–200 and 1–200 px |
| `eps.x`, `eps.y` | 0.1–3 (the DBSCAN merge) |
| `min.samples` | 1–50 (the DBSCAN merge) |
| `alpha.x`, `alpha.y` | 0.1–3 |
| `similarity` | 0.1–0.95 |
| `min.size` | 2–50 |
| `preference` | 0–1 |
| `turns` | 1–8 |
| `levels.ever` | 1–255: InkEver is InkProb ≥ this |
| `levels.alwaysLack` | 0–254: InkAlways is 255 − InkProb ≤ this (it may not go under InkEver: at most 255 − `levels.ever`) |
| `levels.thinCore` | 0–10 px |
| `limits.tolerance`, `limits.minArea`, `limits.minThickness` | 0–10, 1–5000, 0–50 px (the group picked) |
| `limits.matchMin`, `limits.inkMin`, `limits.inkMax` | −1–1, 0–10, 0–10 |

Setting a merge, alpha or eps / min samples value also selects its merge mode, and setting `similarity`, `min.size` or `preference` its grouping method (linkage, HDBSCAN or affinity), as typing into the box does.

**The state object:**

| Field | What it holds |
|---|---|
| `picture`, `width`, `height` | The picture loaded (null and 0 before one is loaded). |
| `stage`, `step` | The stage shown: its index in the pipeline shown, and its name (`Original`, `Ink`, `Regions`, `Groups`, `Align`, `InkProb`, `Maps`). |
| `stages` | `[{title, detail}]`, the pipeline boxes as shown. |
| `mode` | `none`, `fixed`, `graph` or `dbscan`. |
| `merge`, `alpha` | `[x, y]` |
| `eps`, `minSamples` | The DBSCAN merge: `[x, y]`, and the pieces a core needs. |
| `model`, `method` | `small`, `base` or `fourier`; `linkage`, `hdbscan` or `affinity`. |
| `similarity`, `minSize`, `preference`, `turns` | The grouping values. |
| `regions` | How many regions. |
| `groups` | Region ids by group, biggest first (null before grouping). |
| `picked` | The region picked, -1 for none. |
| `region`, `status` | The picked region's measures (the Regions list's tooltip) and the status line, as shown. |
| `imageInfo`, `groupInfo` | What the last split and grouping found (size, Otsu, regions, pieces; groups, timings): no longer in the side panel, the pipeline's boxes say the short of it. |
| `films`, `film`, `filmInfo` | Every film, film 1 first; whose pipeline is shown (1.., 0 the merged ink); the Films lines as shown. |
| `taught`, `teach` | Whether a model is taught; its `regions` summary, `rois`, `align` (`used`, `tried`, `residual` px of film 2) and `maps` (pixel counts: `golden_ink`, `certain`, `ink_always`, `ink_ever`, `ink_thin`, `core`, `rim`). |
| `views`, `view`, `teachInfo` | The pictures of the teach step shown, the one on the map, and its text. |
| `saved`, `limits` | The model folder saved last; its groups' limits (`{"G1": {tolerance, minArea, minThickness, matchMin, inkMin, inkMax}, ...}`). |
| `saved` | The folder the model was saved to last. |
| `busy` | Same as what `waitIdle` waits on. |
| `backend` | The worker is running. |

### Inspect

**Stages:** 0 model (golden, regions, InkProb), 1 frame, 2 align, 3 local shifts, 4 compare, 5 blobs, 6 result.

**`do` commands:**

| Action | Arg | Does |
|---|---|---|
| `show` | — | Brings Inspect to the front of the lab's window (and opens the model Teach saved since). |
| `loadModel` | — | Load model: opens the model Teach saved last (and inspects the frame again). |
| `openModel` | folder | Opens that model folder instead. |
| `frame` | path | Inspects a frame file. |
| `inspect` | — | Inspects the frame again. |
| `view` | name | Shows a view of the stage shown (`coarse`, `compare`...), or on 6 · Result a row of its table (`result`, `card_00`...; a defect's card is drawn when picked). |
| `kind` | `all` or a defect | 6 · Result's table shows one kind of defect (`Spot`) or all. |
| `restart` | — | Stops this part's Python worker and starts it again (the bar's **Restart backend**). |

**What `click` takes:** the buttons `Load model`, `Open frame...`, `Inspect`; the radios `view.<name>` (stage 0 `golden`, `regions`, `inkprob`; 1 `frame`; 2 `coarse`, `fine`, `second`, `before_after`; 3 `shifts`; 4 `compare`; 5 `blobs`). On 6 · Result a table holds the whole frame and every defect card, worst first: pick a row with `do view result`, `do view card_00`, `do view card_01`...

**The state object:** `model`, `limits` (`{"G1": {tolerance, minArea, minThickness, matchMin, inkMin, inkMax}, ...}`, as the model holds them: they are set in Teach), `frame`; `stage`, `stages`, `views`, `view`, `info` (the stage's text); `result` (`passed`, `located`, `summary`; how many `failed` regions, `defects`, `cards`), or null before an inspection; `status`, `busy`, `backend`.

## ctl.py

```bash
python tools/ctl.py state
python tools/ctl.py open "E:/pictures/film.png" --wait
python tools/ctl.py click mode.none --wait
python tools/ctl.py set similarity 0.6 --wait
python tools/ctl.py stage 3 --wait
python tools/ctl.py pick 12
python tools/ctl.py screenshot C:/tmp/map.png map
python tools/ctl.py controls
python tools/ctl.py do teach --wait
python tools/ctl.py --app inspect do frame inputs/cases/open.png --wait
```

- **Arguments:** sent as positional params and typed on the way: `12` is an int, `0.6` a float, `true` / `false` a bool, anything else a string; `do` takes strings only.
- **`--app teach|inspect`:** the program (Teach by default).
- **`--wait`:** calls `waitIdle` after the command and prints its state instead of the command's own result.
- **Output:** every call prints JSON.
- **Errors:** an error exits with its code and message.

## Sessions, end to end

**Regions and groups (Teach):**

```bash
python tools/ctl.py open "D:/tng/projects/_output/similar_shapes/LineScan_20261022_160558_721_F2 - Copy.png"
python tools/ctl.py set alpha.x 0.7
python tools/ctl.py set alpha.y 0.6 --wait
python tools/ctl.py set similarity 0.5 --wait
python tools/ctl.py stage 3 --wait
python tools/ctl.py pick 0
python tools/ctl.py screenshot C:/tmp/lg_groups.png
```

**What it gives:**
- The `state` after the last `--wait` shows `"groups": [[2, 3, 6, 7, 8, 4, 5], [0, 1], [9, 10]]`: G1 the seven labels, G2 the LG logo and the power button, G3 two specks.
- After `pick 0`, `region` reads `G2 · 2 regions · ... most alike: #1 0.59, ...`.
- The screenshot shows the heat map of similarity to region 0.

**Teach, inspect** (the LG plate cut by `tools/cut_plate.py` in `inputs/`, run from `Lab/`; as Bước 3 and 4 of the lab notes' Cách chạy; Teach teaches and saves `models/lg_panel_1` by itself):

```bash
python tools/ctl.py click mode.graph
python tools/ctl.py set alpha.x 0.7
python tools/ctl.py set alpha.y 0.6
python tools/ctl.py click model.fourier --wait
python tools/ctl.py open inputs/lg_panel_1.png --wait
python tools/ctl.py do clearFilms
python tools/ctl.py do addFilm inputs/lg_panel_2.png --wait
python tools/ctl.py do film all --wait
python tools/ctl.py do limits 1=2,16 --wait
python tools/ctl.py --app inspect do loadModel --wait
python tools/run_cases.py short
python tools/ctl.py --app inspect do frame inputs/cases/short.png --wait
```

**What it gives:** the merged ink's maps read `certain 313,540 · InkEver 736,427 px`, film 2's align `8/13 anchors, residual 4.02 px`; the `short` case FAILs as expected, the Short found at its place.

All of it ran with the windows minimised.
