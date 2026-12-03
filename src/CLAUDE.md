# Film Vision

WPF tool that scans printed film on a conveyor with a Hikrobot GigE line scan camera and judges the print
against a taught golden picture: text, icons, symbols and the printed conductor pattern. It finds missing
print, extra print, broken traces (Open) and ink bridging two traces (Short).

The camera, encoder, capture and settings layer is the one from the Line Scanner project
(`D:\Work\Line Scanner`), brought over on 2026-10-22 with the namespace changed and the PCB / Gerber /
solder-inspection half left behind. Fixes that belong to the camera layer should be carried BOTH ways.

## Tech Stack

- .NET 8 WPF (net8.0-windows), x64 only, C# nullable + unsafe enabled
- Hikrobot MVS SDK 4.3.2 - `MvCameraControl.Net.dll` (namespace `MvCameraControl`) referenced from `FilmVision\Lib\`
- Native runtime comes from the MVS client install via PATH: `C:\Program Files (x86)\Common Files\MVS\Runtime\Win64_x64`
- OpenCvSharp4 4.10.0.20241108 (+ `runtime.win`, `WpfExtensions`) for the print inspection
- System.Text.Json for settings and models
- Advantech Common Motion `AdvMotAPI.dll` 2.1.2.4 (namespace `Advantech.Motion`, AnyCPU) referenced from `FilmVision\Lib\`
  for the servo system (PCI-1203 EtherCAT card, 4 x Inovance SV630N); the native `ADVMOT.dll` is the one the
  Common Motion install puts in `C:\Windows\System32`
- FontAwesome.Sharp 6.6.0 (Apache-2.0, the Font Awesome Free fonts SIL OFL) for the small icon buttons (`fa:IconBlock`)
- Microsoft.ML.OnnxRuntime 1.20.1 (CPU) for DINOv2, telling which regions look alike; the models
  (`dinov2_small.onnx` 88.5 MB, `dinov2_base.onnx` 346.6 MB, onnx-community on Hugging Face, Apache-2.0) are
  NOT in git: put them in `FilmVision\Onnx\` and the build copies them to `<exe>\Onnx\`. Without them only the
  Fourier descriptor is offered

## Folder Structure

```
src/                              # the C# program (was "Film Vision Program/")
  FilmVision.sln                  # Solution (Debug|x64, Release|x64)
  ../Lab/                         # The lab: LineCameraLab, Teach + Inspect in one window (own LineCameraLab.sln), Python port of the inspection, every step a stage (Lab/README.md)
  AUTOMATION.md                   # The automation pipe: drive the program without the mouse (JSON-RPC over a named pipe)
  tools/fvctl.py                  # Its client, standard library only
  FilmVision/
    FilmVision.csproj
    App.xaml(.cs)                 # Global styles, startup: settings + last model + camera.Start()
    MainWindow.xaml(.cs)          # Header (status pills), left nav rail (pages, INFO, version), ContentControl page host
    AppInfoWindow.xaml(.cs)       # APP INFO: the Human and TNG Tech logos, TNG Tech, the version, the release day
    Pages/
      TestPage.xaml(.cs)          # Production: verdict, counters, region list, defect list, aligned picture
      ModelPage.xaml(.cs)         # Teach: films table (golden + films added), golden picture, pipeline, region / group config
      DevicePage.xaml(.cs)        # Two tabs: Camera System (PORTED: conveyor / encoder, photo sensor, camera) and Servo System
      ServoView.xaml(.cs)         # The Servo System tab: ServoPci1203's screens (Run, Model, 1-5 setting tabs, log)
      ManualPage.xaml(.cs)        # PORTED: live I/O, belt speed, Start/Stop Grab, capture test, Save Frame
      SystemLogPage.xaml(.cs)     # PORTED: diagnostic log list
      FoldersPage.xaml(.cs)       # Where the files are: each folder's place and an Open button
      DefectItem.cs               # Rows of the defect list and of the region list
    Inspection/
      Transform2D.cs              # The one affine map: golden pixels <-> camera pixels (from BoardTransform)
      PrintAligner.cs             # Finds the film in the frame with anchors; straightens it; local pull-back
      RegionBuilder.cs            # Regions as SHAPES in a label map: Build (split, group, cells), FromBox (a box selects the print inside it), Remove, Zone
      RegionSplitter.cs           # Step 1: pieces of ink -> regions by where they sit (None / Fixed / Graph alpha / DBSCAN)
      PieceDescriber.cs           # Step 2: every piece of every region as a vector (DINOv2 small / base via ONNX, or Fourier descriptor)
      RegionGrouper.cs            # Steps 2-3: regions alike through their pieces, grouped (average linkage / HDBSCAN / Affinity Propagation)
      GoldenTemplate.cs           # The taught picture + how sure the model is about each of its pixels (+ InkThin: the fine traces)
      PrintInspector.cs           # The inspection itself (see Architecture Rules)
      PrintResult.cs              # InspectionResult / RoiResult / Defect / DefectCode
      DefectOverlay.cs            # Draws regions and defects on the picture
    Models/
      PrintModel.cs               # One film: golden, regions (PrintRoi), limits (RoiLimits), RegionSettings, GroupSettings, groups (RoiGroup)
      PrintModelStore.cs          # <exe>\Models\<name>\ : model.json, golden.png, regions.png, films\ (one folder a model) + the result CSV
      CameraProfile.cs            # PORTED: saved camera setup (<exe>\Settings\camera_profile.json)
    Devices/                      # PORTED: LineScanCamera, ConveyorIo, CaptureMonitor
    Motion/                       # servo system, ported from ServoPci1203 (MotorControl/ServoPci1203_src): ServoSystem
                                  # (single owner of the card), Pci1203Master, ServoAxis, AxisPool, MotionModel (+ store,
                                  # <exe>\ServoModels\*.model.xml), ModelRunner, AxisCalibration (Settings\axis-units.txt), Sv630n
    Core/                         # PORTED: AppSettings, AppLog, IoTrace, EncoderMath; AutomationServer (new, see AUTOMATION.md)
    Util/                         # AppPaths, ImageTools, ViewOrientation (ported), AppState (new)
    Controls/ImageViewer.xaml(.cs)# PORTED: zoom/pan viewer, draw mode for adding a region
    Dialogs/ViewOrientationWindow # PORTED: turn the picture until it reads
    Assets/, Lib/
    Onnx/                         # NOT in git: dinov2_small.onnx, dinov2_base.onnx (copied beside the exe)
```

## Architecture Rules

- Pages (Test / Manual / Model / Device / System Log / Folders) as UserControls swapped in a ContentControl - no TabControl for the
  pages (the Setting page's own Camera System / Servo System tabs are a TabControl inside it, styled in App.xaml)
- All UI in XAML; code-behind only wires events and reads/writes controls
- `LineScanCamera.Instance` is the single camera owner; pages subscribe to its events and marshal to the Dispatcher
- `Motion.ServoSystem.Instance` is the single owner of the PCI-1203 card, the same way. It connects at start only when
  `AppSettings.Servo.AutoConnect` is on (off by default: the card serves one program at a time, and ServoPci1203 or
  Motion Utility may be using it). Models and axis-units.txt are in ServoPci1203's own formats, so they move between
  the two programs as they are. Slave 1..4 are X, Y, Z1, Z2 (the order of the EtherCAT chain)
- `AppState.Current` owns the open `PrintModel` and the film the Test page last judged
- **Everything the inspection does is in GOLDEN PICTURE PIXELS.** The frame is redrawn into the golden's own
  frame of reference first, so a region of the model is just a rectangle and a defect at golden (x, y) is at
  (x, y) on the screen. Camera pixels only appear inside `PrintAligner`
- Build: `"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" FilmVision.sln -restore -p:Configuration=Release -p:Platform=x64`
- Output: `FilmVision\bin\x64\Release\net8.0-windows\FilmVision.exe`

### UI conventions (the user's, 2026-11-04)

- **No explanation text on the screen.** What a box, a button or a picture means goes into its TOOLTIP, seen only
  when the mouse is over it; if it would not help the operator, leave it out altogether. No lines of notes under a
  picture or beside a button (user: "tooltip thôi", "tooltip chỉ khi rê chuột mới hiện đi, hoặc bỏ luôn nếu ko có ích")
- **Short labels**: a button says what it does in a word or two (`Capture`, not `Capture (Manual trigger)`); the
  detail is the tooltip's. Nav rail items are capitals without icons (`SYSTEM LOG`, `APP INFO`)
- **Dialogs end with OK, Cancel, Apply** (in that order from the left, at the right): OK applies and closes (accent,
  Enter), Cancel closes (Esc), Apply applies and stays
- **Show it in the program**: what the operator wants to look at opens in a window of its own (a table, a picture), never
  a text file to read
- **Buttons in the order they are used** (Manual page: View Live, Capture, Save Frame, Auto-save)
- **Lined up**: controls of one kind in a column have one width, and their texts one style, so a section reads straight
- **Names in the code follow the screen**: a page, window or button renamed on screen is renamed in the code too
  (class, file, x:Name, field, automation name): DEVICE is `DevicePage` / `NavDevice`
- **Sections are cards** (`GroupBox`: a square frame, a thin light title bar). Colour only where it carries meaning (the
  capture banner's phase); a warning in the footer is in the footer's own colour

### The inspection, in four steps (`PrintInspector.Inspect`)

1. **Align** (`PrintAligner.Align`). A dozen pieces of the golden that carry enough pattern are searched for
   in the frame; the map is fitted through the ones that were found, so a torn or smeared anchor drops out
   instead of dragging the map. Coarse pass on a small copy (finds the film anywhere, and its turn), fine
   pass at full resolution in a small window (reads a fraction of a pixel), then the film is straightened and
   the fine pass runs ONCE MORE on the straightened picture. With six anchors or more the fit is a full
   affine, so the film may be stretched differently along and across.
2. **Pull each region back** (`PrintAligner.LocalShift`). Film stretches; one map for the whole film is never
   right everywhere. Every region is matched to the golden again on its own and moved by what it finds.
3. **Compare with a tolerance** (not pixel by pixel). The ink of the film is grown by the tolerance and the
   ink of the golden is grown by the tolerance; only ink missing from the GROWN film, or present where the
   GROWN golden has none, is reported. Pixels the taught films disagreed about are left out as well.
4. **Name what is left.** Leftover pixels are grouped into blobs; a blob that CUTS the golden ink in two is an
   **Open**, one that JOINS two pieces of it is a **Short**, the rest are a **Void** or a **Spot**. Opens and
   shorts pass a far smaller size filter than spots do, because the size filter is there to throw dust away
   and dust does not cut a trace.

Two whole-region checks run beside the blobs: **match score** (a region printed with the wrong artwork breaks
nothing but matches badly) and **ink ratio** (a faded print is thinner everywhere rather than missing in one
place). The match score is skipped where the golden region is flat (nothing to match is not a mismatch).

Around the four steps:
- **A region is a SHAPE, not a box** (user rule 2026-10-22: "ZZZ를 읽어야 하면 ROI도 ZZZ 모양"). The model
  keeps a 16-bit LABEL MAP the size of the golden (`PrintModel.RegionMap`, saved as `regions.png`): each pixel
  holds the number of the region that owns it, 0 where none does. A region is EXACTLY the ink pixels found in
  the golden - nothing drawn around them (user: "찾은 픽셀 그 자체가 ROI"); the merge distance only decides
  which pixels belong together (the three letters of a word), it is not kept as a halo. `PrintRoi.X/Y/Width/
  Height` is only the window it is cut out in and `PrintRoi.Label` is its number. `InspectRegion` reads
  everything inside the shape only (`RegionBuilder.Zone` masks the missing / ink counts and the match score is
  a MASKED correlation - over the shape grown by its tolerance + 2 px, so its outline and holes count). Consequences: a region can only LOSE ink (missing, open, faded), because extra ink
  is by definition outside the print; every smear, splash and bridge lives on the blank film and is found by
  the SWEEP, which also runs the Open / Short naming, so a bridge is still a Short - under the background
  limits. The overlay TINTS the region's pixels in its colour (the reduced map grown by one pixel so a
  one-pixel stroke still shows), so a region on a word is the word, coloured.
- **Regions come from the golden by themselves, in three steps** (`RegionBuilder.Build`, since 1.1.0; run off
  the UI thread after the first film is taught and by Model page > Find regions / Group). The settings live in the
  model (`PrintModel.RegionSplit`, `PrintModel.Grouping`) and the Model page's right panel edits them. The panel
  opens with a **pipeline** of four steps (0 golden, 1 ink mask, 2 regions each in its own colour, 3 regions by
  group); a step shows itself on the picture and only its own config (Region config with 2, Group config with 3), so
  a wrong group can be told from a wrong merge, and a bad ink mask is seen before anything is built on it.
  1. **Pieces -> regions, by where they sit** (`RegionSplitter`). The pieces are the 8-connected components of the
     ink. Graph α (default 0.7 x 0.6): the blank film is shared out to the nearest ink (distance transform with
     labels), two pieces whose shares touch are neighbours, and they join when (gx/(αX·s))² + (gy/(αY·s))² <= 1,
     s the longer side of the SMALLER piece - big print may sit further apart, a speck does not stick to a
     letter. DBSCAN is the same rule with eps and a core needs Min pieces within it (Min 1 or 2 = Graph α; 3 drops
     short chains of dust). Fixed is the density split of 1.0.0 (dense ink grown by an X x Y ellipse); None keeps
     every piece apart. A region under 30 px of ink is dust.
  2. **Regions compared through their pieces** (`PieceDescriber`, `RegionGrouper.PieceSetSimilarity`). Every
     piece, however small, becomes a vector: DINOv2-small / -base (crop padded square, 224 px, CLS, turns
     averaged) or the Fourier descriptor of its outline (a fraction of a second; blind to holes). Each piece of A
     takes its best match in B among pieces at most 2x apart in size; weighted by ink; the similarity is the LOWER
     of A -> B and B -> A, so a trace with dots on it is not "like" a lone dot.
  3. **Alike regions grouped**, no kind named (`RegionGrouper`): average linkage cut at Similarity 0.5 (default;
     the only one that keeps 194 even pads in one group), HDBSCAN (Min group) or Affinity Propagation
     (Preference). Groups G1, G2... biggest first; the teacher gives a group a **limits preset** (`RoiKind` is now
     a preset) once and every region of it takes the limits (`PrintModel.SetGroupPreset`). A rebuild starts every
     group from `Defaults`.
  Every region is ONE window (user 2026-11-04: no cells; `PrintModel.CellPx` 0), pulled back by its best 256 px patch;
  `CellPx` > 0 would cut a region wider or taller than it into cells, each pulled back on its own and named `G2-03`
  (it was `AutoCellPx` 512 until 1.4.41). A window is never smaller than 24 px, so a dot can be matched. The golden
  view tints every region in its group's colour.
- **A box drawn by hand SELECTS**: `RegionBuilder.FromBox` makes the region the print inside the box (grown by
  the merge distance, kept inside the box). A box with no ink in it becomes a watch on that blank film.
  Delete takes the region's pixels out of the map; a model saved before the map existed, or a region added as
  a bare rectangle, is painted into the map as its box by `PrintModel.EnsureRegionMap`.
- **Fine traces are held to a tolerance of 1 px whatever region they fall in** (`GoldenTemplate.InkThin`,
  ink one to three pixels wide). A region's tolerance closes a gap of twice itself, and a fine trace running
  through a text box (tolerance 2) would have its 5 px break closed and never seen - measured, then fixed.
  Thin is decided per STROKE (fixed 2026-10-29): the old test "distance <= 1.5" per pixel is the rim of EVERY
  stroke, so InkAlways came out equal to the certain ink (nothing eroded) and every edge was held to 1 px. Now
  the core is the ink deeper than 1.5 px from its edge, the core grown by 2 px is thick ink, thin is the rest.
  Measured with the Python port (now Lab/src/backend/lab): InkThin on the LG plate 95k -> 27k px, InkAlways now smaller than certain.
- **The blank film is swept once per film** (`SweepBackground`, `PrintModel.CheckBackground`): extra ink over
  the whole picture with the regions blanked out. Only extra ink can exist there, so every blob is a Spot in
  the region called `Background`. Without it a splash between the regions would be seen by nothing.
- **Regions overlap** where a trace runs into a pad (77 % overlap on the test film), and a defect on an overlap
  is found by both; `DropDuplicates` keeps the first copy (same code, centres within 4 px) and returns a
  region left with nothing to PASS.

## Key Entry Points

- Startup: `App.OnStartup` -> `AppSettings.Load()` -> `AppState.LoadLastModelAsync()` -> `LineScanCamera.Start()`
- Teach, in two moves (since 1.2.0). **Add film**: the camera icon adds the picture the Manual page shows (its live
  window during View Live, else the last frame, `ManualPage.ShownGray`), the folder icon picture files (several at once,
  in Explorer's name order); or files dropped on the page puts films in the **Films** table at the top
  of the Model page's right panel (`PrintModel.Films`, `TaughtFilm`, state New), kept as they came (PNG in memory
  until Save, then `<model>\films\film_01.png`...). Film 1 is the golden from the start (1.3.0); nothing runs on adding.
  A play button on a step runs it, and first the steps above it that have not run (film 1's golden and ink are
  fast and have no button: `ModelPage.RunFilm1`, the other films New again), with a moving bar over the pipeline; 2 finds the regions and 3 groups them (both run split and group together; on another film, 1 Align
  aligns it to the golden without adding its ink; the one on Learned mask is Teach).
  **TEACH** (`ModelPage.TeachAll`, in the top bar; the play button of Learned mask does the same) runs everything: it learns from ALL of them from nothing:
  film 1 becomes the golden (`GoldenTemplate.FromFrame`), every other film is aligned to it and its ink added
  (`Accumulate`); its map (golden -> film) is kept in its row, so the film is shown aligned, and a film that cannot
  be used is marked Failed with why. The new golden is built apart and put in at the end, between two films of the
  Test page (Step by step, 1.2.0, is gone since 1.3.0: the Align step shows a film over the golden). A film 1 other than the last golden's
  (`PrintModel.GoldenFilm`), or a Region / Group config other than the one the regions were found with, means new
  regions, found and grouped again (`ModelPage.RebuildAsync` -> `RegionBuilder.Build`); otherwise they would come out
  the same, so they are kept with their names and presets. **Delete film** takes a row out;
  the next Teach learns without it. A click on a row shows that film at full resolution (a picture past 40 MP is
  reduced): film 1 opens the whole pipeline, any other 0 Original (as added), 1 Align (over the golden, cyan / red) and 2 Ink mask (aligned). A legend over the
  picture's bottom left says what the colours of the step shown mean (Align, Ink mask, Learned mask, Regions, Groups). **Learned mask** (beside the
  table) shows what Teach learned as the inspection uses it (`DefectOverlay.RenderLearned`, the lab notes' check map): InkAlways must be printed - white its core, grey the thick ink round the core - green InkThin (checked more strictly), yellow the rim of thick ink eroded off and orange ink only some films had (both not judged), black none (extra ink there is a defect).
  **Find regions** / **Group** split and group again with the right panel's settings (only the chosen option's values
  show); the **Regions** table under them (step 2) lists every region window with its group, picks it on a
  click, renames it on a double click (unique names) and moves it to another group (its group cell); a bin over it
  deletes the picked region. + over the Regions table adds a row (named R01..., a group to pick) and only then a box dragged on film 1
  (regions run or not: film 1's golden is built first) gives that row its print; Esc or the bin forgets the row.
  Region config / Group config show while the gear toggle beside the play button of step 2 / 3 is on, like a context menu. Groups are made (+) and deleted (bin) by
  hand in the Groups table; a deleted group's regions are left in none (a blank group); the **Groups** table (step 3) gives every group (code `RoiGroup.Id`, G1...) a **preset**: its alias, typed, one of a
  kind (`RoiGroup.Name`, its code until then), and its limits typed too (TOL, AREA, THICK px; MATCH MIN; INK MIN / MAX,
  `ModelPage.SetGroupLimit`, 1.4.2), given to every region of the group; a group's **Preset** sets its limits; draw boxes for more -> Save (`PrintModelStore.Save`, settings, groups and films in the JSON; no dialog: straight
  into `<exe>\Models\<name>\` - model.json with the pictures, one folder a model; a model saved before this kept its
  JSON beside the folder, read from there and moved in at its next Save - under the name typed in the Name box beside the model list (another name RENAMES it: saved
  under the new name, films' pictures with it, then the old name's folder goes; a name another model has is refused;
  empty, `Model_yyyyMMdd_HHmm`)). A model saved
  before 1.2.0 gets rows without pictures for its films, dropped at its next Teach
- Inspect: `TestPage.OnFrameReady` -> `AppState.CaptureGray` -> `PrintInspector.Inspect` -> overlay + verdict +
  `PrintModelStore.AppendResultLog`
- The judged film is handed to the Model page through `AppState.KeepInspected` (no copy; one full frame alive)

## Automation

The program can be driven without the mouse through `\\.\pipe\FilmVision.<pid>` (Debug builds always,
Release with `FILMVISION_AUTOMATION=1`): `python tools/fvctl.py state | page model | stage 0-5 | film N | addFilm PATH | teach [PATH] --wait | deleteFilm N | rename NAME NEW | renameGroup G2 NEW | moveRegion NAME G2 | addRegion X Y W H [NAME] [G2] | addGroup | deleteGroup G2 | click NAME |
set NAME VALUE | pick G2-03 | screenshot PATH [window|page|picture] | controls`. Every command runs on the UI thread
through the handlers a click runs, and a minimised window works. Check UI changes this way (a Debug build started
minimised), not with mouse clicks or UI Automation, which steal the operator's focus. Protocol: `AUTOMATION.md`.

## Gotchas

MEASURED on the user's own film pictures (`D:\HUMAN\Film Vision\A.jpg`, a 578 x 541 photo of a backlit printed
film, and `1.jpg` cropped to 2300 x 4032) with `scratchpad\filmcheck`, a console project that references this
one. 29 checks, all passing (2026-10-22, second round after a full review of the logic).

- **A blank region correlates with nothing.** OpenCV's normed correlation returns 0 for a flat template, so a
  region drawn on blank film - or an automatic one at the edge of the print - failed the match rule at 0.55
  while being perfectly blank. The match score is only read where the golden region has contrast (std >= 6);
  elsewhere it is 1 and the ink rules judge the region. Found by the review before any film ever hit it
- **Inside solid ink the match score read grain** (2026-11-03). Correlated over the region's own ink pixels, a
  solid region (logo, pad) leaves only grain - alike or not by chance: the LG logo printed right came out NoMatch
  at 0.40 on a real film. It is now read over the shape grown by its tolerance + 2 px (`MatchGrowPx`), the outline,
  holes and strokes in it; measured in the lab first (NoMatch 63 -> 29 regions on that film, wrong artwork still
  NoMatch)
- **`Math.Round(2.5)` is 2.** The Pad preset's tolerance of 2.5 px was being cut to 2, the same as the default.
  Tolerances now round UP (`Tolerance()`); 1.5 is granted as 2, 2.5 as 3
- **A piece of print that is gone entirely is `Missing`, not a void**: `Cuts()` now tells a cut (more pieces of
  golden ink after the blob is taken out) from a piece gone (fewer) from a dent (the same). A whole pad wiped
  off reads as Missing / InkLow / NoMatch, never as a 51 px void
- **The floor for a cut or a bridge is `max(3, MinDefectAreaPx / 6)`**, well under the spot limit. With a /4
  floor the Trace preset could not have both a 16 px dust limit and a 3 px break; with /6 it has both, and
  the 13 px speck beside a trace is ignored while the 5 px break in it is caught
- **A big region is pulled back by its best 256 px patch, not by the whole region** (`BestPatch`: the middle
  and the four quarters, the one with the most pattern). Matching a 1000 px region whole was fifty times the
  cost for the same shift
- **The anchor grid follows the picture's shape**: a 8192 x 3000 frame gets 7 x 3 anchors, not 4 x 4
- **Only the coarse pass finding the film is reported** (`InspectionResult.FineAlignment`, "COARSE ONLY" in the
  summary) instead of being inspected in silence a pixel or two out
- **The model is never replaced under a running inspection**: `AppState.Inspecting` is set by the Test page's
  worker, and New / Open / Clear Golden / Load Model refuse while it is up, because setting `AppState.Model`
  disposes the old golden the worker is still reading
- MEASURED for 1.1.0 (`scratchpad\regioncheck`, a console project referencing this one; the numbers match the
  Python demo's exactly): LG crop 4507 x 1148, Graph α 0.7 x 0.6 -> 11 regions of 582 pieces in 0.13 s; DINOv2-small
  + linkage 0.5 -> G1 the 7 labels, G2 the LG logo + the power button, G3 two specks (8.6 s); Fourier -> the same
  but "Program" in its frame alone (16 ms). 0-22.jpg (circuit) α 0.2 -> 205 regions; DINOv2 [194, 6, 4], Fourier
  [196, 5, 3]; HDBSCAN tears the 194 pads into dozens, Affinity halves them (112 + 82). Whole LG panel 9469 x 1692:
  240 regions of 17 450 pieces in 0.44 s, Fourier groups in 0.23 s. Golden against itself: PASS. Save and open
  again keeps settings, groups, presets
- **A code path that returns early skips what comes after its try / finally.** The first film's branch of
  `ModelPage.Teach` returns inside the try, so the call that finds the regions after teaching never ran when it
  stood after the finally: the golden was taught and stayed without regions. It is in the finally now. Found through
  the automation pipe the first time it taught a film
- (1.0.0, the density split) Auto Regions on the test photo as ink pixels: 59 regions (8 text, 12 pads, 35 traces, 4 symbols) in 20 ms,
  owning 54399 of the 54419 ink pixels and nothing else; on the 2300 x 4032 picture 56 regions in 190 ms,
  locate 400 ms + compare 110 ms, 0 false calls against itself. Scaled to a real 8192 x 3000 frame expect
  about 1.5 s a film. A splash on the blank film is found by the SWEEP (region `Background`), where the
  earlier boxes had swallowed the same spot into a text region; the bridge across a 14 px gap is still a
  Short, found by the sweep's Joins test
- **Regions are built from the taught picture's OWN ink** (`golden.Mask(golden.Gray)`), not from `InkEver`,
  the union over every taught film: a second film that was resampled (turned, or just sitting half a pixel
  over) fills the 2 px holes of a hatched pad with half-dark pixels, and the union then painted the whole pad
  solid. The user saw it at once ("거미줄처럼 되어있는데 다 칠해져있어"). The overlay also grows the map only by
  the screen reduction factor (max-pool), never by a fixed 3 x 3, so at full size the holes stay holes
- **First real line-scan frame taught 2026-10-22** (`D:\HUMAN\Film Vision\LineScan_20261022_160558_721_F2.png`,
  13500 x 8192, the LG washing-machine plate, BRIGHT print on a near-black plate): polarity read as bright ink
  by itself (threshold 61-65), 542 regions on the plate alone (163 text, 15 pads, 360 traces) in 1.3 s, PASS
  against itself in 0.9 s. Every logo, word, button and icon came out as its own shape. Two things the
  operator has to know: (1) the CLEAR film strips between the dark panels read as "print" in dark field
  (they are the light table seen through clear film) and become large Text regions - delete them or crop the
  golden to the printed panel; (2) the plate reads grey 5 of 255 with a noise std of 12.6, and 1.1 dust specks
  / fibres per cm2 sit on the film, every one of which is "print" in a golden taught from ONE film and reads
  as Missing on the next clean film. Teach 2-3 films (the specks drop out of `InkAlways`) and clean the film
  before teaching. The coloured speckle the operator saw is sensor noise and dust through the Bayer demosaic,
  NOT colour misregistration: R against B inside a speck is 0.18 px apart (measured). Mono8 would remove the
  colour of it; it would not remove the dust
- A sparse (trace) region has to hold 30 px of ink (`MinTraceInkPx`): on the real frame every noise pixel
  above the threshold grew into a tiny trace region otherwise (1287 traces, then 436). A morphological opening
  was tried for the same purpose and erases a two pixel trace with the dust - do not bring it back
- `Mat.Empty()` is a METHOD: `is { Empty: false }` does not compile against OpenCvSharp; write
  `is Mat m && !m.Empty()`. Three places fell for it in one patch
- `Cv2.Compare(labels, scalar, ...)` on a 32S / 16U picture is not the comparison it reads as; `InRange(m, v, v)`
  is the one-label mask that works. The first Open / Short tests silently never fired because of it

- **An anchor pinned against the edge of its search window is a guess, not a find.** The first version let the
  anchors near the picture edge be searched for in a window that had been cut short by the picture edge; their
  matches sat hard against the cut and the fit came out 1.5 % out in scale, which is 8 px at the far corner and
  lit up half the film. `Match` now reports `pinned` and those anchors are dropped. Residual went 2.79 px ->
  0.16 px. The fine patch is also sized to the picture (`min(128, shorter side / 6)`) so the window fits
- **This print REPEATS** - rows of identical pads - so a small patch can honestly match the pad next door. The
  coarse pass therefore takes the MIDDLE of what every PAIR of anchors says about the turn and the scale
  (`CoarseSimilarity`), not a fit through them: an anchor that jumped a repeat spoils the pairs it is in and
  leaves the other hundred alone. The fine pass then searches a window too small to jump a repeat at all
- **A turned film needs TWO passes.** Template matching reads a turned patch a little off - the patch itself is
  not turned, so its best place is a compromise. At 2.5 degrees that is about a pixel at the far corner. The
  film is straightened with the first map and the fine pass runs again on the straightened picture: 1.0 px ->
  **0.15 px**. Measured: 0.45 deg -> 0.21 px, 1.5 deg -> 0.18 px, -2.5 deg -> 0.15 px, all in under 90 ms on a
  578 px picture. Beyond about 5 degrees plain template matching stops finding the anchors at all
- **The warp is LINEAR, and that is a decision, not a default.** Nearest was tried because linear smoothing
  fattened the ink by a sixth on fine print (an ink ratio of 1.16 on a perfect film); but nearest DROPS a two
  pixel trace outright when it samples between two rows, which reads as a break that is not there. Blurring
  both pictures equally before reading the ink was tried too and is worse: a two pixel line blurred by 3 x 3
  rises above the ink threshold and vanishes, so every fine trace read as missing. Linear + a tolerance band
  is the combination that works
- **The ink ratio is weighed against ALL of the golden's ink** (`InkEver`), never against its core, which is
  eroded on purpose - weighing a whole print against the core reads as ten times the ink. It is a coarse guard
  against a faded or a flooded print, and its band is wide (0.80 .. 1.20) because a film that sits half a pixel
  over is resampled into the golden's grid and that alone moves it by 8 % on one pixel traces
- **What MUST be printed is the CORE of the print**, one pixel in from its edge, because the outermost pixel is
  the one that lands differently every time the film sits half a pixel further over. But a trace two pixels
  wide HAS no core: eroding it leaves nothing and a break in it becomes a break in nothing. So the ink is
  eroded only where it is thick enough to spare a pixel (`GoldenTemplate.ThinCore`) and anything thinner is
  kept whole
- **The tolerance decides the shortest break that can be seen.** Ink grown by t pixels from both ends closes a
  gap of 2t, so a break shorter than twice the tolerance is not there to find. On a 2 px trace with tolerance 1
  a 5 px break leaves 5 px of evidence and IS caught (0.11 mm); at tolerance 2 it leaves 1 px and is not. That
  is what the Trace preset (`RoiKind.Trace`, given to a group) is for (tolerance 1, smallest defect 6 px)
- **Resolution is a specification, not a preference.** A line one or two camera pixels wide cannot survive any
  sub-pixel resampling: its grey rises above the ink threshold and it disappears. The finest line of the print
  must be scanned at **3 to 4 pixels at least** - at 0.035 mm per pixel that is a 0.12 mm line. Below that the
  only thing that keeps good films passing is teaching several of them
- **Teaching more than one good film is what the certainty map is for.** On the test picture a turned film read
  as 3 broken traces against a golden taught from ONE film; after that same film was taught as a good one too,
  the pixels the two disagreed about stopped being ones that MUST be printed and it passed - while the first
  film still passed and a real 5 px break was still caught. Teach 3 to 5 good films at a new site
- **Teach from a frame that is FILM ONLY.** The ink threshold is Otsu over the whole picture and the polarity
  is decided by area (print covers less of a film than background does). A photo with a big black surround -
  like `samples/test.jpg` at the repo root - splits the surround from the light table instead of the ink from the
  film. A real line-scan frame is film edge to edge, so this only bites when teaching from a photograph
- **A defect's thickness is measured by a distance transform, not by the box around it**: a hair lying
  diagonally fills a large box and is still one pixel thick. The morphological opening that did this job before
  erased two pixel wide blobs altogether, which on a two pixel trace is the whole break
- Inspection cost on the 578 px test picture: locate 75-90 ms, compare 10-16 ms for 20 automatic regions. The
  locate time is dominated by the two full-picture warps; on a real 8192 x 3000 frame expect a few hundred ms
  for each warp
- **A level trigger has no start delay on this camera.** With TriggerActivation LevelLow / LevelHigh the
  TriggerDelay node is not accessible (0x80000106 even with the grab stopped); writing 0 there made every
  Stop Live / Apply report "Start delay 0 ms could not be set". A delay of 0 is not written in Level mode,
  and a delay above 0 there asks for Frame Mode Edge (`ConveyorIo`)
- The camera, encoder and capture layer is PORTED CODE. Its own gotchas - the 0.75 lines-per-count factor, the
  exposure capping the line rate at 1/exposure, `ReverseScanDirection` and the colour fringes, the belt scale
  calibrated from the picture - all live in `D:\Work\Line Scanner\CLAUDE.md` and all still apply here

## Version Log

| Version | Date | Summary of Changes |
|---------|------|-------------------|
| 1.4.44 | 2026-11-04 | Model page: the **Groups table picks several** too (Ctrl / Shift), the bin or a right click ("Delete 3 groups") deleting them all (`DeleteGroups`, their regions left in no group). Test page: **Defects is a card like the others** (`DefectCard`, a GroupBox with its title and count in the bar; was a title line in a plain card) |
| 1.4.43 | 2026-11-04 | Model page: the **Groups table's numbers and titles in the middle** of their columns (`GroupCenterHeader`, `GroupCenterText`); the **Regions table picks several** (Ctrl / Shift, `SelectionMode` Extended) and a **right click deletes** what is picked (`DeleteRegionsItem`, "Delete 5 regions"), as the Delete key and the bin do (`DeletePicked`: the table's picked rows, else the region picked on the picture) |
| 1.4.42 | 2026-11-04 | Model page, **Groups table scrolls sideways** with its first columns (colour, GROUP, PRESET) held (`FrozenColumnCount` 3, PRESET 90 px wide instead of the rest of the width; the other columns fixed and wider, their titles on one line: GROUP 64, REGIONS 72, TOL PX 68, AREA PX 78, THICK PX 84, MATCH MIN 92, INK MIN 76, INK MAX 80): its titles were cut where the panel is narrower than its ten columns |
| 1.4.41 | 2026-11-04 | **Regions are no longer cut into cells** (user): a region wider or taller than 512 px was cut into 512 px cells for the inspection (`AutoCellPx`), each pulled back on its own; now every region is one window (`PrintModel.CellPx`, 0 = whole; a new name so the 512 saved in models is not read). Regions found before keep their cells until the regions are found again (step 2's play, or a Teach with a new film 1) |
| 1.4.40 | 2026-11-04 | **The docs' fonts in the app**: Google Sans for the text, JetBrains Mono for logs, figures and the waveform (was Segoe UI / Consolas), built from `docs/assets/fonts` (woff2, which WPF does not read) as static TTF, latin + latin-ext + vietnamese merged, one file a weight (Google Sans is variable, 400 / 600 / 700 cut from it), in `Assets/Fonts` with their OFL licences, inside the exe (`UiFont`, `MonoFont`); every Window sets `FontFamily="{StaticResource UiFont}"` and the tooltip style too (overriding Control.FontFamily's metadata for Window did not take). The waveform's names column as wide as its longest name. APP INFO without a title bar: a small round red X closes it (or Esc), a drag moves it. Free Run says so (setup only in its tooltip). **Films added by two buttons** (user: + opened files when the camera had no new frame): a camera icon (what the Manual page shows: its live window during View Live, else the last frame, `ManualPage.ShownGray`) and a folder icon (files); the + that did either is gone. **A film of another size starts the model over** (user: a new golden is a new model): asked first, the films table is emptied and it becomes film 1; sizes are checked against the films in the table, not the golden taught before, so an empty table takes any size |
| 1.4.39 | 2026-11-04 | Learned mask legend: the rim eroded off and the ink only some films had read "ink or none, both fine" (was "not judged", which left open whether ink there is a defect: it is not, nor is its absence) |
| 1.4.38 | 2026-11-04 | Learned mask (the lab notes' **check map**: how each pixel is judged, not how certain it is) splits InkAlways into the **core** (white) and the **thick ink kept round it** (grey, #9a9a9a), as the notes' figures do; the core is cut as `GoldenTemplate.RebuildMasks` cuts it (distance > ThinCore + 0.5 on the certain ink, `DefectOverlay.CoreOf`). The distance transform costs: 67 ms for an 8192 x 1500 panel, 677 ms for the 13500 x 8192 frame (at 0.25). The lab's check map (`draw.certainty`) has the grey too |
| 1.4.37 | 2026-11-04 | **Learned mask in the lab notes' colours** (Model page, step 4; user: the C# program follows the colour convention of docs/vision_lab): it showed white for every pixel at InkProb >= the always level, i.e. the certain ink BEFORE the erosion, as "must be printed", and no fine traces. Now `DefectOverlay.RenderLearned(golden, scale)` draws what the inspection uses: white InkAlways, green InkThin (#3fbf6f), yellow the thick ink's rim eroded off (#e6c84a), orange InkEver only (#e8893a), black none; the legend says so. The maps nest (InkThin in InkAlways in the certain ink in InkEver), so each screen pixel is the mix of the five by the share of its golden pixels (area-reduced 8-bit masks, no full-size colour image): 204 ms at 0.25 for the 13500 x 8192 LG frame. The lab's `draw.certainty` / `thin_picture` use the same colours (`MAP_*`) |
| 1.4.36 | 2026-11-04 | Device page, 1. Capture Mode: the line rate beside Belt Speed has an **fx** like the other sums (= 233 Hz; the mouse over it shows = Belt Speed / Pixel Size = 50 / 0.215 = 233 Hz, the fx's tooltip the sum and the 1 / Exposure Time cap); hidden with Use Encoder on |
| 1.4.35 | 2026-11-04 | **Regions judged in parallel** (`PrintInspector.Inspect`, `Parallel.For`, results kept in the regions' order): `AppSettings.Vision.InspectionThreads` (0 = every core but one, the one left for the camera's frames and the screen; 1 = one by one; N), given to `PrintInspector.Threads` at start. Measured with a bench on the 13500 x 8192 LG frame as golden (1611 region windows, Fourier groups) and three films simulated from it (shifted, turned 0.25 - 0.6 deg, noise, 0 / 75 / 620 defects drawn), i5-11400H 6 cores / 12 threads: one film 1.64 - 1.73 s (max 1.78) -> **1.29 - 1.33 s (max 1.44)**, the same verdicts and defects; locate ~0.43 s, warp ~0.08 s, regions 0.78 -> ~0.24 s, background sweep ~0.44 s. OpenCV limited to one thread the whole film takes 2.9 s before, 2.1 s now |
| 1.4.34 | 2026-11-04 | **Fix: 1.4.33 crashed on the first defect** (ObjectDisposedException in `PrintInspector.Collect`): copying a blob's pixels disposed its mask when the mask was continuous, and the thickness was measured on it right after. Found by a timing bench on the 13500 x 8192 LG frame before any film hit it |
| 1.4.33 | 2026-11-04 | Test page: **defects painted as their own pixels, no boxes** (user: only the mask): a defect keeps its blob (`Defect.Pixels`, from `PrintInspector.Collect`) and `DefectOverlay.PaintDefects` paints it in its code's colour, grown by one screen pixel so a break of a few pixels shows on a reduced picture; the regions stay tinted green / red. **Regions is an icon** (LayerGroup, `ViewerToggle` style) left of the viewer's Fit / + / - (`ImageViewer.Tools`, a slot for a page's own buttons), no longer a check box in the model card |
| 1.4.32 | 2026-11-04 | Test page: **the model bar is in the right panel**, a card over the verdict (Model list, Regions, the golden's size / films / regions under it), so the film takes the left card's whole height; **the reason lines under the verdict are gone** (the Defects table lists every failed region): the reason is the verdict's tooltip, cleared while the banner follows the capture phase |
| 1.4.31 | 2026-11-04 | **Free Run frames are not judged** (user: Free Run is the default, why does it test as soon as the app opens?): the Test page judged every frame the camera sent but live view's, so with At Start: Free Run on it judged and counted the setup frames from the start (7 films, all FAIL, before any product). It now judges only a frame made for a product (`LineScanCamera.ProductMode`: sensor or Capture, `TestPage.OnFrameReady`); Inspect still judges the last frame by hand |
| 1.4.30 | 2026-11-04 | APP INFO without a Close button (the title bar's X, or Esc) and in the golden ratio, 454 x 281 (1.618), its lines in the middle |
| 1.4.29 | 2026-11-04 | APP INFO names the company by its full name, **T.N.G TECH Co., Ltd** (was TNG Tech) |
| 1.4.28 | 2026-11-04 | The camera's model, SN and IP are no longer written in the header beside the Camera pill: they are the pill's tooltip, one a line ("No camera" while disconnected or searching). In the code the pill is `CameraPill`, `CameraDot`, `CameraStateText` (were StatusPill / StatusDot / StatusText); `DeviceText` is gone |
| 1.4.27 | 2026-11-04 | The Encoder's sums as formulas, as Lines per Frame's (user: just the formula, no numbers, they show on hover): fx = mm per Revolution / Pulses per Revolution (or = Measured mm / count) and fx = mm per Count / Pixel Size / Line Factor in names, one line each; **the mouse over a formula (or its fx) turns it into its numbers** (= 200 / 1000, = 0.2 / 0.035 / 0.75, = 350 / 0.035 x (1 + 0.05)) and back when it leaves (`DevicePage.Formula`), for all three; 1.4.26's sums with the names under the numbers are gone |
| 1.4.26 | 2026-11-04 | **The Encoder's sums written out** on the Device page (user: see how these quantities relate): a row **mm per Count** (the value used: Measured when it is not 0, else mm per Revolution / Pulses per Revolution) and Lines per Count each followed by their sum with the numbers in the boxes, every number's name under it (`DevicePage.ShowSum`): = 200 / 1000 (mm per Rev, Pulses per Rev), = 0.2 / 0.035 / 0.75 (mm per Count, Pixel Size, Line Factor), ≈ where the camera's multiplier / dividers only come near it |
| 1.4.25 | 2026-11-04 | **Preview for the Line Factor too** (Device page, 4. Encoder, **Preview...** beside it), as for Pixel Size: one window for both, `Dialogs/ScalePreviewWindow` (was `PixelSizePreviewWindow`): the picture the Manual page shows stretched along the belt by the value it was scanned with over the one typed, squares in mm over it (for the Line Factor at the Pixel Size saved), OK / Cancel / Apply back into its box |
| 1.4.24 | 2026-11-04 | **Line Factor** on the Device page (4. Encoder, `ConveyorIoConfig.EncoderLineFactor`, default 0.75): the camera makes only that share of the lines per count it is set to (frame checks on 2026-11-04: 7.00 set, 5.22 - 5.29 made, 0.75 - the Line Scanner layer's "0.75 lines-per-count factor"), so with the encoder a line was Pixel Size / 0.75 of belt: the picture squeezed by a quarter, and the frame check called it LINES DROPPED 25 % and filled black lines in. The converter is now set to the lines wanted / Line Factor (`ConveyorIo.ApplyEncoderLineTrigger`), the frame check expects what the camera makes (`CaptureMonitor.Configure`) and logs what the factor would be for each frame; Lines per Count shows what the camera is set to, = mm per count / Pixel Size / Line Factor, its fx the sum |
| 1.4.23 | 2026-11-04 | DEVICE SETTING on the nav rail reads **DEVICE**; in the code `DevicePage`, `NavDevice`, `_devicePage`, automation page `device` (`devicesetting`, `setting` still accepted); texts say Device page, Device > ... |
| 1.4.22 | 2026-11-04 | **Names in the code as on the screen** (user: variables and classes consistent): `SettingPage` -> `DeviceSettingPage`, `LogPage` -> `SystemLogPage`, `AboutWindow` -> `AppInfoWindow` (title App Info), nav `NavDeviceSetting`, `NavSystemLog`, `NavAppInfo` (`AppInfo_Click`); texts and comments say Device Setting page / System Log page; automation pages `devicesetting`, `systemlog`, `folders` (`state.page` reports them; `setting`, `log` still accepted) |
| 1.4.21 | 2026-11-04 | The nav rail in the order used: TEST, MANUAL, MODEL, DEVICE SETTING, SYSTEM LOG, FOLDERS, APP INFO (MANUAL was after DEVICE SETTING) |
| 1.4.20 | 2026-11-04 | **FOLDERS is a page of its own** on the nav rail under SYSTEM LOG (`Pages/FoldersPage`, was the Setting page's Folders tab): each folder's place and an Open button (models, settings, saved frames, results, logs, servo models, DINOv2); what is in a folder is the tooltip of its name, not a line beside it. Automation: `page folders` |
| 1.4.19 | 2026-11-04 | The nav rail's SETTING reads DEVICE SETTING |
| 1.4.18 | 2026-11-04 | **Save Frame in View Live saves the whole window** (user: it did not save a whole frame): the camera's live chunks are put one under another at full resolution as they come (`ManualPage.SlideLiveFull`, on the grab thread, oldest lines dropped past Lines per Frame), and Save Frame writes that window (`LineScan_..._Live.png`, 8192 px across) instead of the last 0.2 s chunk, also after Stop Live while the window is still what is shown (until the next frame comes, 20 s at 233 Hz for 4884 lines: the first try saved a 32-line chunk there); once a frame replaced it, that frame as before |
| 1.4.17 | 2026-11-04 | **To scale without the encoder too** (user: View Live fitting itself, with the encoder or without): Use Encoder off now takes a **Belt Speed (mm/s)** (`ConveyorIoConfig.BeltSpeedMmS`, default 50) instead of an Internal Line Rate; the camera's line rate is Belt Speed / Pixel Size (`InternalLineRateHz` is worked out, shown beside the box), so a line is one Pixel Size of film at that speed, for frames and live view alike (live view sets it, chunks of 0.2 s, 16 .. 256 lines). An Internal Line Rate saved before is not read |
| 1.4.16 | 2026-11-04 | **View Live to scale with the encoder** (user: the live picture not stretched, as Pixel Size fixed the frames): with Use Encoder on, live view takes its lines from the encoder as a product frame does (`ConveyorIo.ApplyEncoderLineTrigger`, one line per Pixel Size of belt), so it is to scale and only moves while the belt does, in chunks of an eighth of the window (16 .. 256 lines); with it off, the internal line rate as before, not to scale. The banner says which (`ConveyorIo.LiveToScale`) |
| 1.4.15 | 2026-11-04 | **View Live's window is Lines per Frame** (user: the formula for View Live too): the sliding window holds Product Length / Pixel Size x (1 + Height Margin) lines, the product frame's own height, and a chunk is never longer than it; **Live View Window (s)** (1.4.11) is gone. Without the encoder the lines are not Pixel Size apart, so the window is that many lines, not that many mm |
| 1.4.14 | 2026-11-04 | **Frame Height rounded up to the camera's step** (`LineScanCamera.SetHeight`, used wherever Height is written: product frames, the Capture button, live view, a profile applied): Lines per Frame 2451 (Product Length 700 / Pixel Size 0.3 x 1.05) was refused with 0x80000102, the camera taking only multiples of its Height increment; now it gets the next multiple, kept in its range, and the log says so |
| 1.4.13 | 2026-11-04 | The Pixel Size preview checks what the Manual page shows now (its live window while View Live slides, `ManualPage.ShownPicture`), not the camera's last frame, which in View Live is one short chunk, a thin strip |
| 1.4.12 | 2026-11-04 | **Pixel Size preview** (Setting page, **Preview...** beside Pixel Size, `Dialogs/PixelSizePreviewWindow`): what the Manual page shows now (`ManualPage.ShownPicture`: the live window while View Live slides, else the last frame; a live chunk alone was a thin strip) stretched along the belt as the typed Pixel Size would scan it (scanned Pixel Size / typed, the encoder's lines per mm), turned as the view is, with squares of a size in mm (10 by default, a check box shows or hides them) drawn over it; a square printed on the film matching them means the value is right. **OK** / **Apply** put it back in the box (OK also closes, Cancel leaves it) (Apply To Camera makes it real). A frame scanned without the encoder is said not to be to scale (a tooltip on the line over the picture). The header's FILM VISION 30 pt (was 22) |
| 1.4.11 | 2026-11-04 | The Manual page's Conveyor I/O card reads **I/O Signals**. **View Live slides** (user: a sliding window, as wide as the number in Setting): the camera sends short frames (0.2 s, at least 256 lines, `ConveyorIo.LiveChunkSeconds`) and the Manual page puts each under what it shows, dropping the oldest lines once the window is full (`ManualPage.SlideLive`), so the film moves through the picture, the newest lines at the bottom. The window is **Live View Window (s)** on the Setting page (3. Frame, `ConveyorIoConfig.LiveWindowSeconds`, default 3, 0.5 - 20; it replaces 1.4.7's Live View Frame) |
| 1.4.10 | 2026-11-04 | **Camera Parameters** on the Setting page's toolbar (`Devices/CameraParameters`): every parameter the connected camera has, read from its own GenICam description (`LineScanCamera.TryGetGenICamXml`, the tree MVS shows), grouped by category, each with its access now (RW / RO / WO / NA / NI), level (Beginner / Expert / Guru), value and range or options, MVS's name and tooltip, shown in a window (`Dialogs/CameraParametersWindow`: a table grouped by category, a search over name, value, description, Expert / Guru on or off; no file, user: no text to read). Automation: `click CameraParamsButton` |
| 1.4.9 | 2026-11-04 | Setting page, 1. Capture Mode: the three check boxes (Use Encoder, Use Sensor, Free Run) one width and the "off: ..." texts beside them in one style, so they line up |
| 1.4.8 | 2026-11-04 | **At Start: Free Run** on the Setting page (1. Capture Mode, `ConveyorIoConfig.StartInFreeRun`, default on): whenever the camera connects (start, Reconnect) the saved setup is applied and then the triggers are turned off (`ConveyorIo.DisableAll`), so frames come one after another with no sensor and no Capture until Apply To Camera; off, it starts in the Frame Start mode (sensor or Capture button) as before |
| 1.4.7 | 2026-11-04 | **Live View Frame (s)** on the Setting page (3. Frame, `ConveyorIoConfig.LiveFrameSeconds`, default 0.5, 0.1 - 5): View Live makes a frame of that many seconds of lines at the line rate, at least 256 lines and at most the camera's largest Height (it was fixed at 0.5 s and 2048 lines in `ConveyorIo.StartLiveView`). The Capture Test's buttons in the order they are used: View Live, Capture (it read "Capture (Manual trigger)"), Save Frame (PNG), Auto-save every frame; the last capture / save message at the far right |
| 1.4.6 | 2026-11-04 | **INFO** on the nav rail under LOG (`NavActionButton`) opens the **About** window (`AboutWindow`, one at a time, not modal): only the Human logo (who it is for) beside TNG Tech's (the company that makes the software), its name, the version and the release day (the exe's build day); user: nothing more. The two logos are gone from the main window (header chip, foot of the rail). The rail's LOG reads SYSTEM LOG, INFO reads APP INFO, no icon |
| 1.4.5 | 2026-11-04 | The Manual page's phase banner **coloured by phase again** (grey, amber delay, green capturing, blue transfer / done / live, red aborted or paused; white text), as before 1.4.4; its warning stays in the footer, in the footer's own colour (not amber) |
| 1.4.4 | 2026-11-04 | **Manual page plainer**: the Capture Test is a card with a title bar like Conveyor I/O; the phase banner has no coloured background (title and detail on the panel); its warning (lines dropped, a product lost) moved to the window's footer (`MainWindow.ShowCaptureWarning`, cleared when the next capture is fine). **Dropped lines filled half above and half below** the frame (`LineScanCamera.Fill`), so the print stays in the middle instead of the black all under it |
| 1.4.3 | 2026-11-03 | As the Lab: **where the maps are cut is the model's own** (`PrintModel.InkEverLevel` 6, `InkAlwaysLack` 10, `ThinCorePx` 1.5; boxes InkEver ≥, InkAlways lack ≤, Thin stroke ≤ under Learned mask, `GoldenTemplate.SetLevels` cuts the masks again from InkProb without teaching); InkAlways is a **lack** from 255 (certain where 255 - InkProb <= lack); a model saved before reads lack 5, its old 250. **DINOv2 embeddings kept on disk** (`<exe>\Onnx\cache\dino_<model>.bin`, by the crop's pixels and the turn), only new pieces embedded; the embedding's progress over the pipeline. **Stop Live no longer fails** on Frame Mode Level: the camera has no TriggerDelay for a level trigger, and a delay of 0 is not written. **Capture (Manual trigger)** on the Manual page: one frame a press with no photo sensor (`ConveyorIo.StartManualTrigger`, now setting the frame height from Product Length + margin and product mode itself, the grab stopped while it does; the press goes through `CaptureMonitor.ProductDetected` like a sensor edge); a profile applied (Apply To Camera, Stop Live) ends it; the button is greyed while Use Sensor is on (it would take the frame trigger from the sensor). **Use Sensor** (Setting, `ConveyorIoConfig.UseSensor`, default on): off, every profile applied (Apply, start, Stop Live) sets Manual trigger (`ConveyorIo.ApplyManualFrameTrigger`; the frame trigger's activation goes to RisingEdge first, as the camera offers no Software source under a level activation), the sensor line is neither listened to nor shown (an open Line0 floats: thousands of edges, 7-line frames), and the banner reads WAITING FOR CAPTURE. **Setting page regrouped**: 1 Capture Mode (Use Encoder / internal line rate, Use Sensor / Capture button), 2 Camera, 3 Frame (what every mode uses), 4 Encoder, 5 Photo Sensor (one mode each, greyed when off); a setting the camera device holds (in its UserSet1 after Save) has a **CAM** tag, the rest Film Vision keeps (Settings\app.json) and has none; each sits in the section it belongs to (Pixel Size and Picture in Camera, Measure and Abort if belt stops in Encoder). The inputs of a formula are untagged and the value the camera gets is a CAM row with an *fx* tooltip: Lines per Frame (Height) from Product Length / Pixel Size x (1 + margin), Lines per Count (multiplier / dividers) from mm per count / Pixel Size; the page fits one screen. A **Folders** tab on the Setting page (models, settings, saved frames, results, logs, servo models, DINOv2: an Open button each, no path to edit). Frame shows **Lines per Frame** with an *fx* whose tooltip works the sum out with the boxes' numbers; Result / Live sits beside the Log, its lines one item each (as the Manual page's Acquisition). Manual page: Conveyor I/O polled every 50 ms whatever page is shown (the waveform keeps no gap) (a poll takes ~17 ms; IoTrace keeps one in four), the sensor tile set at once by the camera's edge events, and a **Waveform** in place of the tiles (the Values view is gone): `Controls/WaveformView` draws Line0/1/3/4 as square waves and the belt speed, ten divisions with a time / div of 1 s down to 2 ms (- / + over it; 11 s kept, so zooming out shows the past), and one line under it for the encoder counter / rate (or READ FAIL) and the sensor's meaning; the camera's edge events of every line are queued and drawn once a tick (one Dispatcher call a running encoder's edge, hundreds a second, froze the page), edges closer than a pixel as a band; with Use Sensor off a Line0 edge no longer reads four camera nodes and logs "Camera at sensor ON". Result / Live text short, one item a line. **Dropped lines filled in**: when the frame check finds the camera made fewer lines per count than set (LINES DROPPED, exposure too long for the belt), the frame gets set / measured times its lines (`LineScanCamera.FillNextFrame`): its own lines as they came and BLACK lines added under them for the dropped ones (user: no stretching, only black rows to make the height up), for the display, the inspection, the Model page and Save Frame The picture stays compressed along the belt; the inspection reads those black lines as print or gaps: a filled frame is for seeing, not for judging. The capture banner keeps one height (one line each, the warning's room kept) and says just enough. **One look for logs and cards** (light): every GroupBox and every log (Setting, Servo, Log page) is a square frame with a thin light bar on top, its title bold in the accent colour; a log's bar holds flat icons (auto-scroll toggle, copy, folder on the Log page, clear) and its lines are Consolas (`LogPanel`, `LogBar`, `LogTitle`, `LogBarButton`, `LogBarToggle`, `LogText` in App.xaml). Buttons in a row of boxes are the boxes' 28 px (`FieldButton`) |
| 1.4.2 | 2026-11-03 | **Every limit of a group typed in the Groups table** (step 3): besides the tolerance and the smallest defect, the thinnest defect (px), the smallest match score and the ink ratio range (`ModelPage.SetGroupLimit` over a table of `GroupLimit`s, each with its own check: ink min not above ink max...), given to every region of the group. Short two-line titles (TOL PX, AREA PX, THICK PX, MATCH MIN, INK MIN, INK MAX) so ten columns fit the side panel |
| 1.4.1 | 2026-11-03 | **Match score read on the region's shape grown by its tolerance + 2 px** (`PrintInspector`, `MatchGrowPx`): over the ink alone a solid region (a logo, a pad) only shows grain, alike or not by chance - the LG logo printed right came out NoMatch at 0.40 on a real film. Measured with the lab (LabInspect) on that film: NoMatch 63 -> 29 regions, the logo passes; wrong artwork (LG wrong_text) still NoMatch at 0.38; faded text (45 %), caught before at 0.50 by the grain, now passes (0.90) |
| 1.4.0 | 2026-11-03 | Setting page in two tabs, **Camera System** (as before) and **Servo System**: ServoPci1203 ported into `Motion/` and `Pages/ServoView` (card bar with Connect and an axis picker, Run = its MAIN with a live axes table, Model = its EDIT, 1. Ring / Slave, 2. Axis / Status, 3. Jog / PTP with the distance calibration, 4. Homing with the DI setup and Go Origin, a PPU typed on 2. Axis / Status kept as the calibration by Save as calibration, 5. SDO / PDO, log); `Settings.Servo` (Ring, Connect at start, Servo ON after connect); asks for Servo OFF on close; a **Servo** pill beside the Camera pill in the header (red / amber / green / blue, a click opens the tab) and the servo's last word in the footer; the Camera System tab has a log of the camera, I/O, capture and profile lines; the nav shows the real version (AssemblyVersion was left at 1.2.0.0); automation `click` selects a tab. Run on the machine with the PCI-1203 and the four SV630N on 2026-11-03: works (the user's test) |
| 1.3.0 | 2026-11-01 | Model page: film 1 is the golden from the start, its pipeline run by the play buttons on the steps, with a moving bar and the seconds over the pipeline; films added in name order; pictures at full resolution (0 Original as added); TEACH in the top bar (Step by step gone), the model bar (Model, Name, New, Save, TEACH) inside the picture's card as on the Test page, the right panel the whole height; Font Awesome icon buttons (FontAwesome.Sharp 6.6.0) for Fit / + / - and the films' + / bin; a box drawn named in the top bar, then Add; Region / Group config behind a gear toggle beside the step's play button; regions added by + then a box. Regions table (name editable, group colour, size, ink; automation `rename`) and Groups table (group names, `renameGroup`); a play button on each pipeline step instead of Find regions / Group; Align step for the films after film 1; Teach finds the regions again when the config changed; Learned mask over Teach; both configs one height; only the chosen option's value boxes show; the films table without its ADDED column; boxes drawn by hand named before Add; groups made and deleted by hand; thin scroll bars everywhere; the right panel never scrolls (pipeline steps on one line each, the regions table takes what is left and scrolls inside itself). Test page: counters and Start / Stop / Reset on one grid |
| 1.2.0 | 2026-11-01 | Model page: a **Films** table; **Add film** / **Delete film** only change the table and **Teach** learns from all of it (film 1 the golden, the others aligned and added; new regions only for a new film 1), with **Step by step** (Next / Stop) showing each alignment and the ink added; **Learned mask** beside the table; a row shows its film (the golden's opens the whole pipeline, others Original and Ink mask); films kept as `films\film_NN.png` with their maps; automation `addFilm`, `teach [PATH]`, `deleteFilm`, `film N`, `stage 4` |
| 1.1.0 | 2026-11-01 | Automation pipe (`Core/AutomationServer.cs`, `tools/fvctl.py`, `AUTOMATION.md`); square button corners; the version in the nav read from the assembly. Regions found by pieces and grouped (as the Python demo measured it): Graph α / DBSCAN / Fixed / None merge, pieces compared by DINOv2 (ONNX Runtime) or Fourier descriptor, average linkage / HDBSCAN / Affinity Propagation groups, limits preset per group; Model page panel for all of it. The density + 4 kinds split is gone (Fixed keeps its density part) |
| 1.0.0 | 2026-10-22 | New project: camera / encoder / capture layer ported from Line Scanner, golden template print inspection with anchor alignment, rotation correction, open / short / void / missing / spot detection, regions as shapes (label map) built from the golden, blank-film sweep, teach and test pages |

## Current Problems

### 🟡 [P1] Not yet run on the real camera
- **Status:** In Progress
- **Related Files:** `Pages/TestPage.xaml.cs`, `Pages/ModelPage.xaml.cs`, `Devices/LineScanCamera.cs`
- **Description:** The whole inspection chain is verified on a still picture of a real film through
  `scratchpad\filmcheck` (15 checks). Nothing has yet been taught from a line-scan FRAME. 2026-11-03: the
  camera (MV-CL084-B1NC, SN DB2535577, static IP 192.168.10.100 / 24) connects through the PC's Ethernet set to
  192.168.10.10 / 24 (with the NIC on 169.254.x it was found but Open failed, 0x80000215), and Free Run / View
  Live frames come in without lost packets; the first frames were black until the light was set. Packet size
  1500 (Jumbo Packet off on the NIC)
- **Next Steps:** Scan a good film, teach it, scan it again and check the verdict; then teach 3 to 5 good
  films; then scan a film with a known defect. Check the locate time on a full 8192 px frame
- **Added:** 2026-10-22

### 🟡 [P2] The inspection is grey only
- **Status:** Open
- **Description:** Everything is done on the grey picture. Printing in two colours, or a colour that is right
  but wrong in shade, is not judged. The camera is a colour one, so the data is there
- **Next Steps:** Decide with the user whether colour matters for this product before building it
- **Added:** 2026-10-22
