# Automation protocol

Film Vision can be driven from outside without the mouse. A script, or Claude, can:
- change page;
- set a value and click a button;
- add films, run the pipeline, teach and pick a region;
- wait until the work is done;
- read back what the window shows, and save a screenshot.

**What it is, in short:**
- JSON-RPC 2.0 over a named pipe, framed with Content-Length headers (as LSP).
- Every command runs on the UI thread through the handlers a click runs: Click events, `RadioButton.IsChecked`, `TextBox.Text`. Driving the program from the pipe does exactly what the mouse would.
- It needs neither focus nor the window on screen. A minimised window works, and a stray mouse click does not get in the way.

**Code:**
- `FilmVision/Core/AutomationServer.cs`: the server and its methods. JSON-RPC is written by hand on `System.Text.Json`, so no package is added.
- `tools/fvctl.py`: the client, standard library only.

## Turning it on

- **Debug builds:** always on.
- **Release builds:** on only with the environment variable `FILMVISION_AUTOMATION=1`.

A second Film Vision started for testing also tries to open the camera. Close the production window first on a PC with the camera attached.

## Finding the window

**The pipe:**
- Name: `\\.\pipe\FilmVision.<pid>`, one per window.
- Only the current user can connect (`PipeOptions.CurrentUserOnly`).
- Several clients may connect at once.

**The discovery file:**
- On start, the window writes `%LOCALAPPDATA%\FilmVision\automation.json`, for example `{"pipe":"FilmVision.30384","pid":30384,"started":"..."}`.
- When several windows run, the file names the one started last.
- On closing, a window deletes the file if it still names its own pipe.

**How `fvctl.py` picks a window, in this order:**
1. `--pipe NAME` or `--pid N`, if given;
2. the pipe named in the discovery file, if it is still open;
3. the only `FilmVision.*` pipe, if there is just one.

## Framing

```
Content-Length: 58\r\n
\r\n
{"jsonrpc":"2.0","id":1,"method":"page","params":["model"]}
```

**Params:** positional (an array) or named (an object); both work. Optional params may be left out.

**Method names:** camelCase on the wire; the server does not care about case.

**Errors:**

| Code | When |
|---|---|
| `-32700` | the message is not JSON |
| `-32601` | unknown method |
| `-32602` | a required param is missing |
| `-32000` | everything else, with the message, e.g. "no control named 'x' on the window or the page shown (test)" |

## Methods

`click` and `teach` return as soon as the handler has started; finding the regions runs in the background. Call `waitIdle` before reading the result.

| Method | Params | Does | Returns |
|---|---|---|---|
| `state` | — | Nothing; reads the window. | The state object (below). |
| `controls` | — | Nothing; lists the window's and the shown page's buttons, radio buttons, check boxes, text boxes and combo boxes. | `[{name, type, text, isChecked, enabled, visible}]` |
| `page` | `name` | What a click on the left nav does: `test`, `manual`, `model`, `device`, `systemlog` or `folders` (`devicesetting`, `setting` and `log` still work). | `true` |
| `click` | `name` | A button by its x:Name or its text: its Click handlers run. A radio button: checked. A check box: toggled. A button that is hidden or disabled is an error. | `true` |
| `set` | `name, value` | A text box: its text. A combo box: the item with that text. A check box: `true` / `false`. | The value set. |
| `addFilm` | `path` | Waits until the page is idle, opens the Model page and adds the picture to its films table, as Add film or a drop does. Film 1 is the golden; nothing runs until a play button of the pipeline (`click FindButton`, `GroupButton`, `StageAlignRun`, `StageMaskRun`) or `teach`. | `true` |
| `teach` | `path=null` | What Teach does (after film 1's pipeline, if it still runs): runs the whole pipeline, learns from every film of the table. Film 1's regions and groups are found again when film 1 or the Region / Group config changed; otherwise they come out the same and are kept with their names and presets. Film 1 becomes the golden, every other film is aligned to it and its ink added. A new film 1 means new regions, found and grouped after it; the same film 1 keeps them. With a path, the picture is added first. | `true` |
| `deleteFilm` | `number` | What Delete film does on that row: the film leaves the table, the ones after it move up. The next `teach` learns without it. Deleting the golden's film leaves the new film 1 to be run (a play button, or `teach`). | `true` |
| `stage` | `index` | Opens the Model page and clicks a step of its pipeline: 0 original, 1 ink mask, 2 regions (Region config and the Regions table shown), 3 groups (Group config and the Groups table shown); 4, the learned mask over the Teach button; 5, align (a film after film 1, over the golden). 2 and 3 are open only while film 1 (the golden) is shown, 5 only for the other films, 4 once something is learned; a closed step is an error. | `true` |
| `film` | `number` | Opens the Model page and clicks that row of its films table: the picture shows that film, at full resolution. Film 1, the golden, opens the whole pipeline; any other only 0 original (as it was added) and 1 ink mask (aligned to the golden once taught, the golden's threshold). | `true` |
| `pick` | `name=null` | A click on the region of that name (`G2-03`) on the Model page; no name drops the pick. | `true` |
| `rename` | `name`, `newName` | What a rename in the Model page's Regions table does: region `name` is called `newName`. An empty name or one another region has is an error. | `true` |
| `renameGroup` | `name`, `newName` | What typing a preset in the Model page's Groups table (step 3) does: group `name` (its code G2, or its preset) takes the preset `newName`, its alias. An empty preset or one another group has is an error. | `true` |
| `moveRegion` | `name`, `group` | What picking a group in the Regions table (step 2) does: the region moves to that group (its colour, preset and limits); `""` takes it out of every group. | `true` |
| `config` | `stage` | What turning on the settings toggle (gear, beside the play button) of pipeline step 2 or 3 does: the step shown and its config (Region config / Group config) opened under it, so its options can be clicked and set; turned off (or a click elsewhere), it closes. | `true` |
| `newRegion` | | What + over the Regions table does: a new row to name and group (in the table), then `drawBox` gives it its print. Without it a dragged box does nothing. | `true` |
| `drawBox` | `x`, `y`, `width`, `height` | What dragging a box on the picture does after + (golden pixels; it presses + itself when no new row waits): the print inside it becomes the new row's region, film 1's golden built first when needed (`waitIdle`). | `true` |
| `addRegion` | `x`, `y`, `width`, `height`, `name=null`, `group=null` | What a box dragged on the picture, a name typed and Add do (box in golden pixels): the print inside it becomes a region, in that group (none: no group). | `true` |
| `addGroup` | | What + in the Groups table does: a new, empty group with the default limits. | its name |
| `deleteGroup` | `name` | What the bin of the Groups table does: the group goes, its regions are left in no group. | `true` |
| `waitIdle` | `timeoutMs=600000` | Waits until the Model page is not teaching, running a step or finding regions. Errors on timeout. | The state object. |
| `screenshot` | `path, what="window"` | Saves a PNG of the window (`window`), of the page shown (`page`) or of the Model page's picture (`picture`), drawn by WPF itself. A minimised window is opened off screen without being activated for the drawing, then minimised again. | The full path. |

**A config shows only with its step.** Region config shows with `stage 2`, Group config with `stage 3`. Their buttons (`Find regions`, `Group`) can only be clicked then; radio buttons and boxes can be set from any step.

**Typing in a box does not choose its option.** `set` only writes the text. A user typing into a box also chooses the box's option; through the pipe, click the option as well (`click FourierModel`).

### The Model page's names

| What | Names |
|---|---|
| Pipeline | `StageGolden` (0 · Original), `StageInk`, `StageRegions`, `StageGroups`, and `StageMask` (the learned mask, in the Films box) (radio buttons; `stage N` does the same) |
| Model | `ModelCombo` (the models saved), `ModelNameBox` (the name Save writes under: `set ModelNameBox NAME`, then `click Save`) |
| Buttons | `New`, `Save`, `Delete`; the run buttons on the pipeline steps (play icons, by name only; each runs the steps above it first when they have not run): `StageAlignRun` (a film after film 1: align it to the golden now, its ink added by Teach), `StageMaskRun` (on Learned mask: what Teach does), `FindButton` (step 2: find regions, then group), `GroupButton` (step 3); `TeachButton` (`TEACH`) in the top bar |
| Merge | `NoneMode`, `FixedMode`, `GraphMode`, `DbscanMode` |
| Merge values | `MergeBox`, `MergeYBox`, `AlphaBox`, `AlphaYBox`, `EpsBox`, `EpsYBox`, `MinSamplesBox` |
| Piece model | `DinoSmallModel`, `DinoBaseModel`, `FourierModel` |
| Grouping | `LinkageMethod`, `HdbscanMethod`, `AffinityMethod` |
| Grouping values | `SimilarityBox`, `MinGroupBox`, `PreferenceBox`, `TurnsBox` |
| Levels (under Learned mask) | `InkEverBox` (1-255: InkEver is InkProb >= it), `AlwaysLackBox` (0-254: InkAlways is 255 - InkProb <= it, at most 255 - InkEver), `ThinCoreBox` (0-10 px); `set` writes one, the maps are cut again 0.4 s later from the learned mask (nothing taught again), the model is changed until Save |
| Films | `FilmGrid` (rows by `film N`), `AddCameraFilmButton` (camera icon: the picture the Manual page shows), `AddFileFilmButton` (folder icon, by name only: a file dialog; use `addFilm PATH`), `DeleteFilmButton` (bin icon, by name only) |
| Regions, groups | `RegionGrid` (step 2: name, group picked in the table, size, ink; a row picks the region; `rename NAME NEW`, `moveRegion NAME G2`), `DeleteRegionButton` (bin over it: deletes the picked region), `GroupGrid` (step 3: code, preset (the group's alias, typed, one of a kind), regions, then its limits typed in it: tolerance, smallest area, thinnest defect (px), match min, ink min, ink max; a row picks the group; `renameGroup G2 NEW`) |
| Combos | `KindCombo` (the picked region's group preset), `ModelCombo` (open a saved model) |

The left nav is `NavTest`, `NavManual`, `NavModel`, `NavDevice`, `NavSystemLog`, `NavFolders`, `NavAppInfo` (a button: the App Info window). `controls` lists the rest.

### The state object

| Field | What it holds |
|---|---|
| `stage` | The Model page's step shown: 0–3 the pipeline, 4 the learned mask. |
| `page`, `version`, `camera` | The page shown, the program's version, the camera pill (`Searching`, `Connected`...). |
| `model`, `golden` | The model's name; `{width, height, taught}`, or null before a film is taught. |
| `films`, `film` | The films table, `[{number, source, state, align, note, kept}]`; `state` is `New` (not taught yet), `Golden`, `Added` or `Failed` (`note` says why). Then the number of the film shown. |
| `regions`, `groups` | How many region windows; `[{name, preset, windows}]`. |
| `regionSplit`, `grouping` | The model's settings, as saved in its JSON. |
| `picked` | `{name, group, preset, inkPx}`, or null. |
| `status` | The Model page's status line. |
| `busy` | What `waitIdle` waits on. |
| `inspecting` | The Test page is judging a film. |

## fvctl.py

```bash
python tools/fvctl.py state
python tools/fvctl.py page model
python tools/fvctl.py addFilm "D:/films/1.png"
python tools/fvctl.py addFilm "D:/films/2.png"
python tools/fvctl.py teach --wait
python tools/fvctl.py click FourierModel
python tools/fvctl.py set SimilarityBox 0.6
python tools/fvctl.py click Group --wait
python tools/fvctl.py pick G1-01
python tools/fvctl.py set KindCombo Text
python tools/fvctl.py screenshot C:/tmp/model.png page
```

- **Arguments:** sent as positional params and typed on the way: `12` is an int, `0.6` a float, `true` / `false` a bool, anything else a string.
- **`--wait`:** calls `waitIdle` after the command and prints its state.
- **Output:** every call prints JSON.
- **Errors:** an error exits with its code and message.

## A session, end to end

Run on a Debug build, minimised (`Start-Process FilmVision.exe -WindowStyle Minimized`):

```bash
python tools/fvctl.py teach "D:/tng/projects/_output/similar_shapes/LineScan_20261022_160558_721_F2 - Copy.png" --wait   # added, then taught
python tools/fvctl.py pick G1-01
python tools/fvctl.py set KindCombo Text
python tools/fvctl.py click FourierModel
python tools/fvctl.py click Group --wait
```

**What it gives:**
- **After `teach`:** 11 regions in 3 groups (G1 the 7 labels, G2 the LG logo and the power button, G3 two specks) with DINOv2-small, about 7 s.
- **After `set KindCombo Text`:** `G1 is now Text: 7 region windows take its limits`.
- **After `click Group` with Fourier:** 5 groups ("Program" in its frame alone) in 27 ms.
