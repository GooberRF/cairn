# Cairn usage guide

Cairn is a Windows editor for Red Faction modders. It opens the game's animated textures, animations, meshes,
effects, packfiles, tables, fonts, bitmaps, sounds and levels in tabs of one window, checks every file against what
the game will do with it, and converts between the game's formats and those of other tools. Cairn targets [Alpine Faction](https://alpinefaction.com), the patch practically every player
runs, and shows the Alpine Faction version a feature needs where it matters (for example "Alpine Faction 1.1+").

![Cairn with several documents open](screenshot.png)

## Start here

1. **Run Cairn.** It needs Windows 10 or 11 (64-bit). The portable build is a single program with nothing to
   install; the smaller build needs the .NET 9 Desktop Runtime.
2. **First start.** If you used ATX Workbench or RFA Workbench, Cairn takes over their theme, game folder, search
   folders, recent files and retarget profiles. The old apps keep working.
3. **Check the game folder.** Cairn finds Red Faction through Alpine Faction's settings. If it did not, set it under
   **Tools › Settings… › General** (see [Game folder and search folders](#game-folder-and-search-folders)). Without
   it the libraries stay empty and stock files cannot be found.
4. **Try a sample** from the `samples` folder, and [associate file types](#file-associations) if you want
   double-clicking in Explorer to open Cairn.

## I want to…

| I want to… | Go to |
|---|---|
| Understand how the game finds my files and how to ship a mod | [How the game finds your files](#how-the-game-finds-your-files), [Release a mod in a packfile](#release-a-mod-in-a-packfile) |
| Add a custom texture to a level | [Add a custom texture to a level](#add-a-custom-texture-to-a-level) |
| Make an animated texture | [Make a new animated texture](#make-a-new-animated-texture), [Make an animated texture for a level or mesh](#make-an-animated-texture-for-a-level-or-mesh) |
| Turn an old animated `.vbm` into an `.atx` | [Convert an old animated VBM](#convert-an-old-animated-vbm) |
| Make or edit a `.vbm` | [Make a new bitmap from images](#make-a-new-bitmap-from-images) |
| Convert textures to DDS | [Convert images to DDS](#convert-images-to-dds) |
| Look inside a packfile, or change a file in it | [Open a packfile and find files in it](#open-a-packfile-and-find-files-in-it), [Edit a file and put it back](#edit-a-file-and-put-it-back) |
| Check a level for missing files | [Read a level's details](#read-a-levels-details) |
| Find which tables or levels use a file | [Find what uses a file](#find-what-uses-a-file) |
| Edit `weapons.tbl` or `entity.tbl` without breaking the game | [Edit the game's tables safely](#edit-the-games-tables-safely), [Compare a modded table with the stock one](#compare-a-modded-table-with-the-stock-one) |
| Watch an animation on a character | [Preview a clip on a character](#preview-a-clip-on-a-character) |
| Make a new animation | [Make a new animation](#make-a-new-animation) |
| Move animations to another character | [Retarget animations to another character](#retarget-animations-to-another-character) |
| Edit a character mesh | [Edit a character mesh](#edit-a-character-mesh) |
| Work in Blender | [Import and export glTF](#import-and-export-gltf), [Build an effect from a glTF file](#build-an-effect-from-a-gltf-file) |
| Edit an effect | [Open and inspect a stock effect](#open-and-inspect-a-stock-effect) |
| Change a font's characters | [Replace a glyph with a picture](#replace-a-glyph-with-a-picture), [Edit the whole font in an image editor](#edit-the-whole-font-in-an-image-editor) |
| Get a sound out as WAV or Ogg | [Convert a sound to WAV or Ogg Vorbis](#convert-a-sound-to-wav-or-ogg-vorbis), [Convert many sounds in a packfile](#convert-many-sounds-in-a-packfile) |
| Use the PlayStation 2 version's content | [Convert the PlayStation 2 version](#convert-the-playstation-2-version), [Convert the PS2 version's textures for the PC game](#convert-the-ps2-versions-textures-for-the-pc-game), [Convert exporter and PS2 meshes](#convert-exporter-and-ps2-meshes) |
| See every conversion Cairn offers for a file | [Convert a file to another format](#convert-a-file-to-another-format) |
| Look at a level in 3D, or check its textures | [Open a level or group file](#open-a-level-or-group-file), [Look around a level](#look-around-a-level) |
| Take a level into Blender or another 3D tool | [Convert a level to glTF, OBJ or a static mesh](#convert-a-level-to-gltf-obj-or-a-static-mesh) |
| Turn a model into brushes for the level editor | [Make a group file from a model](#make-a-group-file-from-a-model) |
| Use OBJ files | [Import and export OBJ](#import-and-export-obj) |
| Use Red Faction II's levels, meshes, animations and packfiles | [Use Red Faction II content](#use-red-faction-ii-content) |
| Use Red Faction for N-Gage's levels, models, characters and music | [Use Red Faction for N-Gage content](#use-red-faction-for-n-gage-content) |
| Turn a Cube, AssaultCube, Sauerbraten or Tesseract map into a group file | [Convert a Cube engine map](#convert-a-cube-engine-map) |
| Check, convert or pack files from a script or with an AI agent | [Command line (cairn-cli)](#command-line-cairn-cli) |
| Fix something that does not work | [Troubleshooting and FAQ](#troubleshooting-and-faq) |

## Contents

- [The Cairn window](#the-cairn-window)
  - [Tabs, panes and menus](#tabs-panes-and-menus) ·
    [The start page and the Packfiles browser](#the-start-page-and-the-packfiles-browser) ·
    [Open, save and close](#open-save-and-close) ·
    [Convert a file to another format](#convert-a-file-to-another-format) ·
    [Game folder and search folders](#game-folder-and-search-folders) ·
    [File associations](#file-associations) · [Themes](#themes) ·
    [Recovery and files changed outside Cairn](#recovery-and-files-changed-outside-cairn) ·
    [Help and keyboard shortcuts](#help-and-keyboard-shortcuts) ·
    [Coming from ATX Workbench or RFA Workbench](#coming-from-atx-workbench-or-rfa-workbench)
- [Making a mod](#making-a-mod)
  - [How the game finds your files](#how-the-game-finds-your-files) ·
    [Release a mod in a packfile](#release-a-mod-in-a-packfile) ·
    [Add a custom texture to a level](#add-a-custom-texture-to-a-level) ·
    [Make an animated texture for a level or mesh](#make-an-animated-texture-for-a-level-or-mesh) ·
    [Find what uses a file](#find-what-uses-a-file) ·
    [Convert the PlayStation 2 version](#convert-the-playstation-2-version) ·
    [Use Red Faction II content](#use-red-faction-ii-content) ·
    [Use Red Faction for N-Gage content](#use-red-faction-for-n-gage-content) ·
    [Edit the game's tables safely](#edit-the-games-tables-safely)
- [Animated textures (ATX)](#animated-textures-atx)
  - [Try the ATX samples](#try-the-atx-samples) · [Make a new animated texture](#make-a-new-animated-texture) ·
    [Change the timing of many frames](#change-the-timing-of-many-frames) ·
    [Play frames in a random order](#play-frames-in-a-random-order) ·
    [Set how the texture is drawn](#set-how-the-texture-is-drawn) ·
    [Convert an old animated VBM](#convert-an-old-animated-vbm) ·
    [Fix a frame whose image cannot be found](#fix-a-frame-whose-image-cannot-be-found) ·
    [Check a texture for seams and alpha](#check-a-texture-for-seams-and-alpha) ·
    [Good to know (animated textures)](#good-to-know-animated-textures) ·
    [Limitations (animated textures)](#limitations-animated-textures)
- [Animations and meshes (RFA, V3C, V3M)](#animations-and-meshes-rfa-v3c-v3m)
  - [What you can do](#what-you-can-do) · [Try it with the samples](#try-it-with-the-samples) ·
    [Browse the Animations library](#browse-the-animations-library) ·
    [Preview a clip on a character](#preview-a-clip-on-a-character) · [Edit poses and keys](#edit-poses-and-keys) ·
    [Use the clip tools](#use-the-clip-tools) ·
    [Check how an action blends over a state](#check-how-an-action-blends-over-a-state) ·
    [Make a new animation](#make-a-new-animation) ·
    [Retarget animations to another character](#retarget-animations-to-another-character) ·
    [Edit a character mesh](#edit-a-character-mesh) · [Import and export glTF](#import-and-export-gltf) ·
    [Import and export OBJ](#import-and-export-obj) ·
    [Convert exporter and PS2 meshes](#convert-exporter-and-ps2-meshes) ·
    [Convert Red Faction II animations](#convert-red-faction-ii-animations) ·
    [Convert Red Faction for N-Gage models and characters](#convert-red-faction-for-n-gage-models-and-characters) ·
    [See which table lines play a clip](#see-which-table-lines-play-a-clip) ·
    [Fix the problems Cairn reports](#fix-the-problems-cairn-reports) ·
    [Get your work into the game](#get-your-work-into-the-game) · [Good to know](#good-to-know) ·
    [Limitations](#limitations)
- [Effects (VFX)](#effects-vfx)
  - [Open and inspect a stock effect](#open-and-inspect-a-stock-effect) ·
    [Change a material's opacity and texture](#change-a-materials-opacity-and-texture) ·
    [Retime an object](#retime-an-object) · [Add a facing quad that glows](#add-a-facing-quad-that-glows) ·
    [Start from a template](#start-from-a-template) ·
    [Build an effect from a glTF file](#build-an-effect-from-a-gltf-file) ·
    [Reuse geometry from a mesh or another effect](#reuse-geometry-from-a-mesh-or-another-effect) ·
    [Edit the vertices of a morph frame](#edit-the-vertices-of-a-morph-frame) ·
    [Rotate or scale around a different point](#rotate-or-scale-around-a-different-point) ·
    [Fix effect problems](#fix-effect-problems) ·
    [Round-trip an effect through Blender or REDUX](#round-trip-an-effect-through-blender-or-redux) ·
    [Edit an older effect](#edit-an-older-effect) · [Convert Red Faction II effects](#convert-red-faction-ii-effects) ·
    [Good to know (effects)](#good-to-know-effects) ·
    [Limitations (effects)](#limitations-effects)
- [Packfiles (VPP)](#packfiles-vpp)
  - [Open a packfile and find files in it](#open-a-packfile-and-find-files-in-it) ·
    [Preview what is inside](#preview-what-is-inside) · [Read a level's details](#read-a-levels-details) ·
    [Extract files](#extract-files) · [Edit a file and put it back](#edit-a-file-and-put-it-back) ·
    [Add files and folders](#add-files-and-folders) ·
    [Rename, replace and remove entries](#rename-replace-and-remove-entries) ·
    [Convert images to DDS](#convert-images-to-dds) · [Create a new packfile](#create-a-new-packfile) ·
    [Save a packfile safely](#save-a-packfile-safely) ·
    [Convert the PS2 version's textures for the PC game](#convert-the-ps2-versions-textures-for-the-pc-game) ·
    [Open a PEG texture pack on its own](#open-a-peg-texture-pack-on-its-own) ·
    [Open a Red Faction II packfile group](#open-a-red-faction-ii-packfile-group) ·
    [Look inside an Alpine Faction cache pack](#look-inside-an-alpine-faction-cache-pack) ·
    [Open the Red Faction for N-Gage archive](#open-the-red-faction-for-n-gage-archive) ·
    [Good to know (packfiles)](#good-to-know-packfiles) · [Limitations (packfiles)](#limitations-packfiles)
- [Tables (TBL)](#tables-tbl)
  - [Open a table](#open-a-table) · [Find your way around a table](#find-your-way-around-a-table) ·
    [Fix problems with quick fixes](#fix-problems-with-quick-fixes) ·
    [Use completion and hover](#use-completion-and-hover) ·
    [Preview a file the table names](#preview-a-file-the-table-names) ·
    [Go to definition and find usages](#go-to-definition-and-find-usages) ·
    [Compare a modded table with the stock one](#compare-a-modded-table-with-the-stock-one) ·
    [Save a table safely](#save-a-table-safely) · [Good to know (tables)](#good-to-know-tables) ·
    [Limitations (tables)](#limitations-tables)
- [Fonts (VF)](#fonts-vf)
  - [Open a font](#open-a-font) · [See how text will look in the game](#see-how-text-will-look-in-the-game) ·
    [Inspect a glyph](#inspect-a-glyph) · [Edit a font and save it](#edit-a-font-and-save-it) ·
    [Change a glyph's width and spacing](#change-a-glyphs-width-and-spacing) ·
    [Paint a glyph's pixels](#paint-a-glyphs-pixels) ·
    [Replace a glyph with a picture](#replace-a-glyph-with-a-picture) · [Edit kerning](#edit-kerning) ·
    [Add or remove characters, change the height or the format](#add-or-remove-characters-change-the-height-or-the-format) ·
    [Edit the whole font in an image editor](#edit-the-whole-font-in-an-image-editor) ·
    [Good to know (fonts)](#good-to-know-fonts) · [Limitations (fonts)](#limitations-fonts)
- [Volition bitmaps (VBM)](#volition-bitmaps-vbm)
  - [Open a bitmap](#open-a-bitmap) · [Look at the frames](#look-at-the-frames) ·
    [Change the frame rate](#change-the-frame-rate) · [Replace a frame with an image](#replace-a-frame-with-an-image) ·
    [Fit images of another size](#fit-images-of-another-size) ·
    [Add, remove and reorder frames](#add-remove-and-reorder-frames) ·
    [Make a new bitmap from images](#make-a-new-bitmap-from-images) ·
    [Export frames as images](#export-frames-as-images) ·
    [Convert a bitmap to an animated texture](#convert-a-bitmap-to-an-animated-texture) ·
    [Good to know (bitmaps)](#good-to-know-bitmaps) · [Limitations (bitmaps)](#limitations-bitmaps)
- [Sounds (VSE, VMU, WAV, OGG)](#sounds-vse-vmu-wav-ogg)
  - [Open a sound](#open-a-sound) · [Play a sound and its loop](#play-a-sound-and-its-loop) ·
    [Zoom into the waveform](#zoom-into-the-waveform) ·
    [Convert a sound to WAV or Ogg Vorbis](#convert-a-sound-to-wav-or-ogg-vorbis) ·
    [Convert many sounds in a packfile](#convert-many-sounds-in-a-packfile) ·
    [Play and convert XM music](#play-and-convert-xm-music) ·
    [Good to know (sounds)](#good-to-know-sounds) · [Limitations (sounds)](#limitations-sounds)
- [Levels and groups (RFL, RFG)](#levels-and-groups-rfl-rfg)
  - [Open a level or group file](#open-a-level-or-group-file) · [Look around a level](#look-around-a-level) ·
    [Find out what a face or object is](#find-out-what-a-face-or-object-is) ·
    [Convert a level to glTF, OBJ or a static mesh](#convert-a-level-to-gltf-obj-or-a-static-mesh) ·
    [Make a group file from a level](#make-a-group-file-from-a-level) ·
    [Make a group file from a model](#make-a-group-file-from-a-model) ·
    [Convert a Red Faction II level](#convert-a-red-faction-ii-level) ·
    [Convert a Red Faction for N-Gage level](#convert-a-red-faction-for-n-gage-level) ·
    [Convert a Cube engine map](#convert-a-cube-engine-map) ·
    [Convert many levels in a packfile](#convert-many-levels-in-a-packfile) ·
    [Good to know (levels)](#good-to-know-levels) · [Limitations (levels)](#limitations-levels)
- [Command line (cairn-cli)](#command-line-cairn-cli)
  - [Run cairn-cli](#run-cairn-cli) · [Look at a file or folder](#look-at-a-file-or-folder) ·
    [Check files from the command line](#check-files-from-the-command-line) ·
    [See which copy the game uses](#see-which-copy-the-game-uses) ·
    [Convert files from the command line](#convert-files-from-the-command-line) ·
    [Extract entries](#extract-entries) · [Change a table or animated texture](#change-a-table-or-animated-texture) ·
    [Apply repairs](#apply-repairs) · [Build or change a packfile](#build-or-change-a-packfile) ·
    [Options for every command](#options-for-every-command) ·
    [How cairn-cli protects your files](#how-cairn-cli-protects-your-files) ·
    [Limitations (command line)](#limitations-command-line)
- [Troubleshooting and FAQ](#troubleshooting-and-faq)
  - [Game folder and libraries](#game-folder-and-libraries) ·
    [Missing files and textures](#missing-files-and-textures) · [Opening and saving](#opening-and-saving) ·
    [Sounds and previews](#sounds-and-previews) · [Animations and meshes](#animations-and-meshes) ·
    [Levels and group files](#levels-and-group-files) ·
    [Cairn itself](#cairn-itself) · [Where Cairn keeps its files](#where-cairn-keeps-its-files)
- [Glossary](#glossary)
- [Keyboard shortcuts](#keyboard-shortcuts)

Each chapter lists what you can do, walks through the common tasks, and ends with what is good to know and what
Cairn does not do. Full tables of menus, columns, problem codes and format limits are in the
[reference](REFERENCE.md).

## The Cairn window

Cairn is one window with a module per kind of file. Every file you open becomes a tab, and tabs of any type sit side
by side; the menus and panes change to suit the tab in front.

### Tabs, panes and menus

- **Tabs.** One per open file. An asterisk marks unsaved changes; the tooltip shows the full path, or the packfile a
  file came from. Opening a file that is already open switches to its tab. **Ctrl+Tab** and **Ctrl+Shift+Tab** (or
  **Ctrl+PageDown** and **Ctrl+PageUp**) move between tabs. When more tabs are open than fit the window, the strip
  scrolls: use the arrows at its ends or the mouse wheel over it; the tab in front is always in sight. To see every
  tab at once instead, choose **Tools › Settings… › General › Document tabs › Several rows**. The button beside **+**
  at the end of the strip lists every open tab: choose one to bring it to the front. Right-click a tab for **Close**,
  **Close Others**, **Close Tabs to the Right** and **Close All**; a middle-click closes it.
- **Left pane.** Belongs to the tab in front: the **Animations** library for clips and meshes, the **Effects**
  library for effects, the **File types** panel and **Packfiles** browser for a packfile, the **Outline** for a
  table. Other types have no left pane. **Ctrl+Shift+L** shows or hides it.
- **Bottom pane.** Panels for the tab in front, such as a timeline or the **Problems** list. **Ctrl+Shift+M** shows
  or hides it. Pane sizes and visibility are remembered.
- **Status bar.** Facts about the tab in front, such as its frame count or problem count. Click a problem count to
  open the problems.
- **Menus.** **File**, **Edit**, then the menu of the tab in front (**Frames**, **Clip**, **Mesh**, **Effect**,
  **Packfile**, **Table**, **Font**, **Bitmap**, **Sound** or **Level**), **View**, **Tools** and **Help**. **File ›
  New** has an entry per kind of file Cairn creates; importers and exporters are under **File › Import** and **File ›
  Export**, and **File › Convert to** lists every conversion for the tab in front.

### The start page and the Packfiles browser

With no tab open, Cairn shows the start page: recent files and buttons to create or open a file. A file you opened
from inside a packfile is listed as "packfile › file"; clicking it opens the packfile and that file again. The left
pane then shows every library for browsing, with the **Packfiles** browser first.

The **Packfiles** browser lists every `.vpp` Cairn can see, grouped by folder: the game folder, its `user_maps`
folders, each folder of the game's `mods` folder, and your search folders. Hover a heading or a file for its full
path.

- Type in the filter box to find a packfile or folder by name.
- Click a heading's arrow (or select it and press **Left** or **Right**) to collapse or expand it.
- Double-click a packfile, or press **Enter**, to open it. Right-click for **Open**, **Show in Explorer** and
  **Copy path**.
- The refresh button lists the folders again; changing the game folder or search folders does the same.

### Open, save and close

- **Open.** **File › Open…** (**Ctrl+O**) takes any type Cairn knows, several at once. You can also drop files on the
  window or double-click them in Explorer once types are associated. A file opened from Explorer while Cairn runs
  opens as a new tab in the running window.
- **Files from packfiles.** A file opened from inside a `.vpp` (from a library, for example) is read-only in place:
  **Save** asks where to write a copy. To change the files inside a packfile, open the packfile itself and use
  **Open in Cairn** on the entry; see [Edit a file and put it back](#edit-a-file-and-put-it-back).
- **Save** (**Ctrl+S**), **Save As…** (**Ctrl+Shift+S**) and **Save All** write through a temporary file, so a failed
  save never leaves a half-written file. Cairn never changes what you did not edit: open a file and save it unchanged
  and you get the same bytes back.
- **Save As never starts in the game folder.** That folder holds the game's own files (and the game does not load
  loose files anyway; assets go in packfiles), so when the file's own folder (or an export's last folder) is the
  game folder or inside it, the dialog starts in the last folder you saved to elsewhere, or in Documents. You can
  still choose the game folder yourself.
- **Files with errors.** When the Problems list has errors, Cairn asks before saving; a packfile with errors is not
  saved until they are fixed.
- **Close.** **Close Tab** (**Ctrl+W** or **Ctrl+F4**) asks before discarding changes (**Save**, **Don't Save**,
  **Cancel**); closing the window asks once for every unsaved file. **Reopen Closed Tab** (**Ctrl+Shift+T**) brings back the last tab you closed, unsaved changes
  included.
- **Undo and redo** (**Ctrl+Z**, **Ctrl+Y** or **Ctrl+Shift+Z**) belong to each tab; the **Edit** menu names the step
  they will undo or redo.

### Convert a file to another format

**File › Convert to** lists every format the file in front converts to, whichever module does the work, grouped by
module. A conversion that loses something on the way (an animation's frame rate, a level's objects, a mesh's bones) is
marked **(lossy)**; the window it opens, or its report, says what. The submenu is hidden when the file in front
converts to nothing.

In a packfile, right-click a single entry for the same **Convert to** submenu, without opening the entry first. For a
file opened from a packfile, the conversion can go back into that packfile as a new entry (one undo step; save the
packfile to keep it). Several entries at once convert with the packfile's batch commands: **Convert images to DDS…**,
**Convert to .tga…**, **Convert meshes and animations…**, **Convert sounds…** and **Convert levels…**.

| From | Converts to |
|---|---|
| Animated VBM (`.vbm`) | Animated texture (`.atx`), frames as `.tga` or `.png` |
| Clip, mesh (`.rfa`, `.v3m`, `.v3c`) | glTF (`.gltf` or `.glb`); meshes also OBJ and a group file (`.rfg`) |
| Exporter, PS2 and Red Faction II meshes (`.v3d`, `.vcm`, `.rfm`, `.rfc`) | `.v3m` or `.v3c`, glTF |
| Red Faction II animation (`.rfa`) | Red Faction clip (`.rfa` version 8), glTF |
| Red Faction II effect (`.rfe`) | Red Faction effect (`.vfx`) |
| Red Faction for N-Gage model or character (`.xff`) | `.v3m`, or `.v3c` with its walk loop (`.rfa`); glTF, OBJ |
| Red Faction for N-Gage level (`.xff`) | glTF, OBJ, static mesh (`.v3m`), group file (`.rfg`) |
| OBJ (`.obj`) | `.v3m`, `.v3c`, glTF, group file (`.rfg`) |
| glTF (`.gltf`, `.glb`) | OBJ, group file (`.rfg`); **File › Import** builds a clip, mesh or effect from it |
| Effect (`.vfx`) | glTF |
| Font (`.vf`) | Image sheet (`.png` with a `.json`) |
| Sound, XM music (`.xm`) | WAV, Ogg Vorbis |
| Image (`.tga`, `.png`, `.jpg`, `.pcx`) | DDS |
| PEG texture pack (`.peg`) | `.tga` files |
| Level (`.rfl`) | glTF, OBJ, static mesh (`.v3m`), group file (`.rfg`) |
| Group file (`.rfg`) | glTF, OBJ, static mesh (`.v3m`) |
| Cube engine map (`.ogz`, `.cgz`) | Group file (`.rfg`), with **File › Import › Group file from Cube engine map…** |

OBJ and glTF files do not open in tabs of their own: convert a loose one with **File › Import** (a mesh, a clip, an
effect or a group file), or an entry of a packfile with its **Convert to** submenu. Cube engine maps do not open in
tabs either: **File › Import › Group file from Cube engine map…** converts one on disk (see
[Convert a Cube engine map](#convert-a-cube-engine-map)). The **File › Export** commands each
module had before are still there.

### Game folder and search folders

**Tools › Settings… › General** holds the settings every module shares:

- **Red Faction folder**: the game install. **Auto-detect** finds it from Alpine Faction's settings; **Browse…**
  picks it yourself. The page says whether the folder looks like an install.
- **Search folders**: extra folders where Cairn looks for the textures, meshes, clips and tables your files name,
  such as your mod's work folder. **Add…**, **Remove**, **Move up** and **Move down** set them and their order.
- **3D viewport mouse**: **Invert horizontal** and **Invert vertical** for **Orbit** (left-drag in every 3D preview)
  and, separately, for **Fly mode** (mouse look in the level preview). Panning always follows the cursor.

For previews and checks, Cairn finds files by name, as the game does. It looks in the open file's own folder (or
packfile) first, then in your search folders (loose files before any `.vpp` in the same folder), then in the game: its packfiles and
its `user_maps` folders. Of several copies in the game's packfiles it takes the one the game loads last, as the game does.
The *game* never uses your own folder or search folders, and it also loads `client_mods` and mods, where Cairn does not
look; see [How the game finds your files](#how-the-game-finds-your-files).

### File associations

**Tools › File Associations…** (also a page of **Tools › Settings…**) has a row per type Cairn opens. Tick **Open with
Cairn** to have double-clicking that type in Explorer open Cairn; untick it to give the type back to the program
Cairn replaced. **Opens now with** shows the current program. Nothing changes until you press **OK**, and changes
apply to your Windows account only.

If you chose a default for a type yourself in Windows, Windows protects it: Cairn adds itself to the type's **Open
with** list, and **Choose default…** opens Windows' chooser. More detail is in the
[reference](REFERENCE.md#file-associations-in-detail).

### Themes

**View › Theme** offers **System** (follow Windows), **Light** and **Dark**; the same choice is under **Tools ›
Settings… › General › Appearance** as **Follow Windows**, **Light** and **Dark**. The theme changes as you pick it.

### Recovery and files changed outside Cairn

- **Recovery.** Every 30 seconds Cairn keeps a copy of each file with unsaved changes. If Cairn closes with unsaved
  work, the next start offers **Recover unsaved work**: **Restore selected** opens the ticked files as unsaved tabs
  and deletes the rest, **Not now** keeps every copy for next time, **Discard all** deletes them.
- **Crashes.** If something goes wrong, Cairn shows the details and writes them to a crash log (see
  [Where Cairn keeps its files](#where-cairn-keeps-its-files)).
- **Changed on disk.** When an open file changes on disk, its tab says so. Choose **Reload** to take the file on
  disk, or **Keep mine**. If the file is deleted or moved, the tab keeps its contents and says so; **Save** writes it
  back.

### Help and keyboard shortcuts

**F1** opens the help topic for the tab in front, or the keyboard shortcut list when no tab is open. The **Help** menu
has each module's topics (format summaries and limits) and **Keyboard Shortcuts**, which lists every shortcut grouped
by document type.

Shortcuts belong to a document type: a key such as **Space** or **Ctrl+T** can mean one thing in an animated texture
and another in a clip, and the tab in front decides. Single keys without **Ctrl**, **Alt** or **Shift** are ignored
while you type in a text box. See [Keyboard shortcuts](#keyboard-shortcuts).

### Coming from ATX Workbench or RFA Workbench

Cairn replaces both apps. Their menus (**Frames**, **Clip**, **Mesh**) appear when a file of their type is in front,
and all settings are in **Tools › Settings…**. See [what moved](REFERENCE.md#coming-from-the-workbenches).

## Making a mod

This chapter covers the jobs that use several modules: getting files into the game, adding textures to a level,
finding what uses a file, converting the PlayStation 2 version and editing tables.

### How the game finds your files

- **By name only.** The game asks for a file by its bare name (`lava.tga`, `ult2_walk.rfa`), ignoring upper and lower
  case. Folders do not matter, and a packfile has no folders inside it. Two different files with the same name
  cannot both be used.
- **Spellings in tables and levels.** Tables name clips `.mvf` and the game loads the `.rfa`; a `.v3d` or `.vcm` name
  loads the `.v3m` or `.v3c`.
- **Texture names find other formats.** When a level or mesh asks for `lava.tga`, the game takes `lava.atx`,
  `lava.dds`, `lava.png`, `lava.jpg` or `lava.vbm` first if one exists (in that order; PNG and JPG need Alpine
  Faction 1.4.0+). So you can replace a texture with an animated texture or a DDS without touching the level or
  mesh, as long as the replacement is allowed to replace files (below).
- **Where the game loads packfiles from**, in this order: the stock packfiles in the game folder; then the packfiles
  directly inside `user_maps\projects` (Alpine Faction 1.1.0+), `user_maps\single` and `user_maps\multi`; then
  `client_mods`; then `mods\<name>` when the game is started with `-mod <name>` (the launcher's mod choice does
  this). Sub-folders are not searched. When two packfiles hold the same name, the one loaded later wins if it may
  replace files.
- **Who may replace a stock file.**
  - A mod in `mods\<name>` may replace anything, tables included. This is how total conversions work.
  - `client_mods` packfiles may replace stock files, but of the tables only `strings.tbl`, `hud.tbl`,
    `hud_personas.tbl`, `personas.tbl`, `credits.tbl`, `endgame.tbl`, `ponr.tbl` and HUD message files
    (`*_text.tbl`).
  - Level packfiles in `user_maps` may replace each other's files, but not the game's, unless the player turns on
    **Allow clientside mods in legacy directories** in the Alpine Faction launcher's options; even then, only the
    tables `client_mods` may replace. Give a level's own textures, sounds and meshes **new names**.
  - Packfiles added after the game has started (such as levels downloaded while playing) cannot replace anything
    already loaded.
- **Only packfiles count.** The game loads textures, meshes, clips, sounds and other assets from packfiles, never
  from loose files, so put everything you make into a `.vpp` in one of the folders above. (Cairn also never offers
  the game folder as a save location, so you don't overwrite the game's own files by accident.)

The game's own limits on names and sizes are in the [reference](REFERENCE.md#packfile-limits).

### Release a mod in a packfile

1. Choose **File › New › Packfile…** and drag your files onto it (see
   [Create a new packfile](#create-a-new-packfile)). A level packfile holds the `.rfl` and every custom file it
   uses; a mod packfile holds the files it replaces or adds.
2. Check the problems (click the count in the status bar). Cairn warns about types the game does not load (`.psd`,
   PlayStation 2 files), texture, sound and font names longer than 31 characters (the game cuts them off), and
   names that clash.
3. Keep the packfile's own file name to 31 characters including `.vpp`, or the game does not load it.
4. Save it outside the game folder, then copy it where it belongs:
   - a single-player level: `user_maps\single`; a multiplayer level: `user_maps\multi`;
   - a mod: `mods\<ModName>\`, started with `-mod <ModName>`;
   - a client-side replacement (textures, sounds, HUD text): `client_mods`.
5. For a level, select the `.rfl` in the packfile and read its references (see
   [Read a level's details](#read-a-levels-details)): nothing should be **missing**.

### Add a custom texture to a level

1. **Make the image.** Any of `.tga`, `.dds`, `.png` or `.jpg`. Textures on level geometry should have sides that are
   powers of two (64, 128, 256…). Use a 32-bit `.tga` (or a `.dds` with alpha) when it needs transparency.
2. **Name it.** At most 31 characters including the extension, and not the name of a stock texture.
3. **Use it in the level editor.** Put it in the game's `user_maps\textures` folder while you build the level;
   Cairn looks there too, so the level's previews and checks find it.
4. **Ship it.** Add the image to the level's packfile next to the `.rfl`. Select the `.rfl` and check its
   **References** group: each texture should say **in this packfile** or **in the game data**. Anything **missing**
   is listed first.
5. **Optional: convert to DDS.** Select the images in the packfile and choose **Packfile › Convert images to DDS…**
   (**Ctrl+Shift+D**). DDS files are smaller and carry mipmaps, and the game loads `name.dds` in place of a requested
   `name.tga`, so the level needs no change. See [Convert images to DDS](#convert-images-to-dds).

A packfile's previews take textures from the same packfile first, so a mesh or effect in your level packfile shows
its custom textures before the packfile is anywhere near the game.

### Make an animated texture for a level or mesh

Animated textures (`.atx`, Alpine Faction 1.4.0+) list frame images and their timing.

1. Make the frames as images, numbered (`lava_00.tga`, `lava_01.tga`…).
2. Choose **File › New › Animated texture…**, add the frames and set the timing (see
   [Make a new animated texture](#make-a-new-animated-texture)). Save the `.atx` next to the frames.
3. **Name the `.atx` after the texture the faces use.** If the level applies `lava.tga`, save `lava.atx`: the game
   takes the `.atx` first and plays it. Nothing in the level or mesh needs to change.
4. Add the `.atx` and every frame (and its alpha mask, if any) to the packfile. The packfile's preview plays the
   animation using frames from that packfile, so a missing frame shows before you ship.

An old animated `.vbm` converts in one step; see [Convert an old animated VBM](#convert-an-old-animated-vbm).

### Find what uses a file

- **Tables.** In a table tab, put the caret on a file name or an entry name and press **Shift+F12** (**Table › Find
  Usages**): the **Usages** panel lists every use in every table Cairn knows. Clicking a file name in a table also
  shows, below its preview, which tables use it. See
  [Go to definition and find usages](#go-to-definition-and-find-usages).
- **Levels.** Select a `.rfl` in a packfile, or open it in a tab: the **References** group lists every texture, mesh,
  clip, effect, sound and music file it names, and where each was found. In the 3D preview, click a face to see its
  texture (see [Find out what a face or object is](#find-out-what-a-face-or-object-is)).
- **Animations.** The **Animations** library and a clip's **Table usage** panel show which characters and table
  entries play each clip (see [See which table lines play a clip](#see-which-table-lines-play-a-clip)).
- **Effects.** The **Effects** library lists the tables that use each effect; type a table's name in its filter.

### Convert the PlayStation 2 version

The PS2 version's packfiles open in Cairn like any other, but most of what they hold is in PS2 formats the PC game
does not load. Open the PS2 `.vpp`; a bar above the list says what can be converted. Work through it in this order:

1. **Textures.** Select the `.peg` texture packs and choose **Convert to .tga…**. See
   [Convert the PS2 version's textures for the PC game](#convert-the-ps2-versions-textures-for-the-pc-game).
2. **Meshes.** Select the `.rfm` and `.rfc` meshes and choose **Convert meshes and animations…**; they become `.v3m`
   and `.v3c`, using the `.tga` names from step 1. See [Convert exporter and PS2 meshes](#convert-exporter-and-ps2-meshes).
3. **Sounds.** Select the `.vse` and `.vmu` sounds and choose **Convert sounds…**; they become `.wav` or `.ogg`. See
   [Convert many sounds in a packfile](#convert-many-sounds-in-a-packfile).
4. **Save As** a new packfile, so the original stays as it was.

PS2 levels cannot be converted: the PC game cannot use them.

### Use Red Faction II content

Cairn reads Red Faction II's PC files but never writes them: it previews them, extracts them and converts what Red
Faction can use. Nothing in your Red Faction II install is changed.

1. **Open the packfile group.** Red Faction II keeps its files in packfile groups: open a `.toc_group` from the
   game's `pc_media` folder with **File › Open…**. It opens as a read-only packfile tab (see
   [Open a Red Faction II packfile group](#open-a-red-faction-ii-packfile-group)).
2. **Levels.** Select a `.rfl` to see it in 3D, or **Open in Cairn**. Convert it to a group file (`.rfg`) for Alpine
   Faction's level editor, or to glTF, OBJ or a static mesh (see
   [Convert a Red Faction II level](#convert-a-red-faction-ii-level)).
3. **Meshes.** Select a `.rfm` or `.rfc` and use **Convert to** (or select several and choose **Convert meshes and
   animations…**); they become `.v3m` and `.v3c` (see [Convert exporter and PS2 meshes](#convert-exporter-and-ps2-meshes)).
4. **Animations.** Select a `.rfa` to watch it play on a Red Faction II character, and use **Convert to › Red Faction
   clip (.rfa)** (or select several and choose **Convert meshes and animations…**); they become clips Red Faction
   plays on the converted characters (see [Convert Red Faction II animations](#convert-red-faction-ii-animations)).
5. **Effects.** Select a `.rfe` to watch it play, or **Open in Cairn** for its facts; **Convert to › Red Faction
   effect (.vfx)** (or **Convert effects…** for several) makes a Red Faction effect (see
   [Convert Red Faction II effects](#convert-red-faction-ii-effects)).
6. **Textures.** Red Faction II keeps its textures in `.peg` packs. Conversions translate the texture names to Red
   Faction textures by default; you can keep the Red Faction II names and have Cairn write the textures from the packs
   beside the converted file instead.
7. **Put the results in a packfile** for Alpine Faction, as for anything else you make (see
   [Release a mod in a packfile](#release-a-mod-in-a-packfile)).

Red Faction II's other types Cairn does not read can only be extracted.

### Use Red Faction for N-Gage content

Red Faction for N-Gage keeps every asset in one archive, `redfaction.cfl` (in the game's `system\apps\6r09` folder).
Cairn reads it and the formats inside but never writes them: it previews them, extracts them and converts what Red
Faction can use.

1. **Open the archive.** Choose **File › Open…** and pick the `.cfl`. It opens as a read-only packfile tab (see
   [Open the Red Faction for N-Gage archive](#open-the-red-faction-for-n-gage-archive)).
2. **Levels.** Select a `level_*.xff` to see it in 3D, or **Open in Cairn**. Convert it to a group file (`.rfg`) for
   Alpine Faction's level editor, or to glTF, OBJ or a static mesh (see
   [Convert a Red Faction for N-Gage level](#convert-a-red-faction-for-n-gage-level)).
3. **Models and characters.** Select another `.xff` (props, items, weapons, enemies) and use **Convert to** (or
   select several and choose **Convert meshes and animations…**); models become `.v3m`, characters `.v3c` with their
   walk loop as an `.rfa` (see
   [Convert Red Faction for N-Gage models and characters](#convert-red-faction-for-n-gage-models-and-characters)).
4. **Textures.** The conversions copy the textures they use beside the output (an option in the Convert window). A
   converted mesh, static mesh or group file names each `.pcx` texture as `.tga`, as Red Faction's editor and tools
   take `.tga`, and the copy is written as that `.tga`; the `.tga` textures are copied as they are.
5. **Sounds and music.** The `.wav` sounds need no conversion either: they are plain 8-bit mono PCM, almost all at
   11,025 Hz. The songs (`song1.xm` and the rest) play in Cairn and convert to WAV or Ogg Vorbis (see
   [Play and convert XM music](#play-and-convert-xm-music)).
6. **Put the results in a packfile** for Alpine Faction, as for anything else you make (see
   [Release a mod in a packfile](#release-a-mod-in-a-packfile)).

The archive's text files (cutscene scripts and dialogue) preview as text; Red Faction has no use for them. Particle
systems (`.pr3`) show their facts but do not convert.

### Edit the game's tables safely

Tables (`weapons.tbl`, `entity.tbl` and the rest) decide what weapons, characters and items are. The game reads them
strictly: a misplaced field stops it with an error box.

1. **Start from a copy.** Open the stock table from its packfile (`tables.vpp`) with **Open in Cairn**, or with **Go
   to Definition** from another table, then **File › Save As…** into your mod's work folder. Never change the stock
   packfiles.
2. **Edit with the checks on.** Cairn checks every line as you type, with quick fixes for most problems (see
   [Fix problems with quick fixes](#fix-problems-with-quick-fixes)). Clear every error before you test.
3. **See what you changed.** **Table › Compare with Stock** lists every entry and field you added, removed or
   changed (see [Compare a modded table with the stock one](#compare-a-modded-table-with-the-stock-one)).
4. **Ship it where the game reads it.** A table replaces the stock one completely; there is no merging.
   `weapons.tbl`, `entity.tbl` and most others work only from a mod (`mods\<name>`). `strings.tbl`, `hud.tbl` and
   the other tables listed under [How the game finds your files](#how-the-game-finds-your-files) also work from
   `client_mods`. A table with a new name, such as a level's own `<level>_info.tbl`, needs no permission: put it in
   the level's packfile.

The animation module writes ready-made table lines for new clips; paste them into your copy of `entity.tbl` in a
table tab (see [Get your work into the game](#get-your-work-into-the-game)). The full rules the game follows are in the
[reference](REFERENCE.md#how-the-game-reads-tables).

## Animated textures (ATX)

An `.atx` file is Alpine Faction's animated texture (1.4.0+): a short text file that lists frame images, their timing
and options such as an alpha mask.

An animated texture tab has three parts that always agree: the **frames list** with thumbnails, the **preview**, and
the **source editor** with the `.atx` text. A change in any of them shows in the others at once, your comments and
formatting are kept, and one undo history covers all three. The **Problems** panel sits inside the tab.

**What you can do**

- Build an animated texture from images on disk or in the game's packfiles.
- Reorder frames and change the timing of one frame or many at once.
- Turn an old animated `.vbm` into an `.atx` with its frames.
- Play the frames in a random order, or start on a random one.
- Make the texture scroll, glow in the dark, cut out holes, keep sharp pixels or carry a fine detail texture.
- Give it bumps, pulsing lamps, shiny parts and depth with a map for each.
- Preview it the way the game plays it, tiled to check seams, or as alpha only.
- Edit the text directly, with completion, hover help and quick fixes.
- Find and fix missing frames and other problems before the game does.

### Try the ATX samples

1. Open `samples/atx/hazard_strip.atx` (**File › Open…**). The preview plays the strip; the frames list shows its
   eight frames.
2. Open `samples/atx/hazard_flicker.atx` and press **Space**. Its frames come in a random order while the texture
   scrolls; turn **Light** down to see its self-illumination, and press **Start over** for another first frame.
3. Open `samples/atx/lamp_panel.atx` and drag on the picture: the light moves over the bumps and the shiny tiles. Press
   **Space** to see the lamps pulse, and turn **Light** down to see them glow in the dark.
4. Open `samples/atx/broken_example.atx`. The Problems panel lists what is wrong with it and how to fix each one.

### Make a new animated texture

1. Choose **File › New › Animated texture…**.
2. Add frames:
   - **Frames › Add Frames › Browse…** (**Insert**) picks images on disk;
   - **Frames › Add Frames › From VPP…** (**Ctrl+Shift+V**) picks images from the game's packfiles, with a preview;
   - **Frames › Add Sequence…** finds a numbered run of images from any one of them (**From files**), or makes the
     names from a pattern (**From pattern**).
3. Put the frames in order: drag them, or use **Move Up** / **Move Down** (**Alt+Up** / **Alt+Down**), **Reverse
   Selection** and **Sort Selection by Name**.
4. Set the timing (next section) and watch the preview.
5. Clear the Problems panel and save (**Ctrl+S**). Save the `.atx` next to its images, or make sure the images are in
   a search folder.

To use it in a level or on a mesh, see
[Make an animated texture for a level or mesh](#make-an-animated-texture-for-a-level-or-mesh).

### Change the timing of many frames

1. Select the frames (**Ctrl+A** selects all).
2. Choose **Frames › Bulk Frame Timing…** (**Ctrl+T**).
3. Set, clear, scale, offset, distribute or ramp the timing. The dialog shows the timing before and after; **OK**
   applies it as one undo step.

For one frame, right-click it › **Edit frame time…**.

### Play frames in a random order

These are in Alpine Faction 1.6.0 and later.

- **Mode › Random** shows a frame picked at random each time, never the same one twice in a row. Use it for flicker,
  static or sparks.
- **First frame › Pick at random** picks the frame the texture starts on. With **Mode › Static** the texture keeps that
  frame, so a sign or a stain can look different each time the level loads. It does nothing with **Play Once**.

### Set how the texture is drawn

Open **Rendering** or **Detail texture** under the other settings in the form. Only what you change is written to the
file, and the reset button beside a setting puts it back to its default. Hover a setting for what it does.

| To | Set (**Rendering**, Alpine Faction 1.6.0 and later) |
|---|---|
| Make a texture flow, such as a conveyor belt or a waterfall | **Scroll left** and **Scroll up**, in tiles per second; a negative number goes the other way |
| Stop the opposite edge from bleeding in at a seam, as on a skybox | **Wrap across** and **Wrap down**: **Clamp** |
| Hide the seams of a texture that does not tile | **Wrap across** and **Wrap down**: **Mirror** |
| Keep a screen or a lamp visible in the dark | **Self-illum.**: 1 is full brightness everywhere. It lights nothing around it |
| Cut hard-edged holes, as in a grate | **Alpha cutoff**, such as 0.5, on frames with an alpha channel or an alpha mask |
| Keep pixel art sharp up close | **Filter**: **Nearest** |
| Colour or darken the texture without a second image | **Tint**: six hexadecimal digits, two each for red, green and blue |

**Detail texture** (Alpine Faction 1.5.0 and later) lays a small greyscale image finely over the texture when it is seen up
close. Pick the image, then set **Scale** (how often it repeats across the texture) and **Strength**. Clear **Enabled**
to have no detail at all, not even the one the game would add by itself. Put the image in the packfile too.

### Add bumps, glow, highlights or depth

Each of these takes one more image, a *map*, laid over every frame (Alpine Faction 1.6.0 and later, Direct3D 11
renderer). One still frame is enough. Open the group in the settings form, pick the image under **Texture**, then set the rest.

| Group | The map | Then set |
|---|---|---|
| **Normal map**: bumps that light brings out | A tangent-space normal map with green up (OpenGL) | **Strength**; 0 is flat |
| **Glow map**: parts that show in the dark | Black where nothing glows | **Strength**, **Colour**; for a pulse, **Pulse speed** and the **Pulse colour** it goes to and back from |
| **Specular highlights**: shine under lights | White where it shines. Leave it empty to have the whole surface shine | **Strength** (start from 0.3 to 0.7), **Gloss** (higher is smaller and sharper) |
| **Height map**: a carved look | White is the surface, black the deepest | **Depth**; above 0.1, layers can show |

- For even highlights without a map, tick **The file has a [specular] section**. Clearing it removes the section with
  everything in it.
- Clear **Enabled** to turn a map off and keep its settings. For **Normal map** this also turns off the bumps the game
  would add by itself.
- Give a map a name that no `.atx` has, such as `wall_n.tga` beside `wall.atx`, and put it in the packfile too.
- Liquids, decals, terrain and see-through brushes show only some of them. **Help › Animated textures › ATX format
  reference** lists where each one shows.

To judge the result, drag on the preview to move the light (see
[Check a texture for seams and alpha](#check-a-texture-for-seams-and-alpha)), then look at it in the game.

### Convert an old animated VBM

1. Choose **File › Import › Import VBM…** (**Ctrl+Shift+I**) for a `.vbm` on disk, or **File › Import › Import VBM
   from VPP…** for one in the game's packfiles.
2. Pick the folder and names. Cairn writes the frames as images and opens a ready-to-use `.atx` that lists them.
   Check the timing and save it.

A `.vbm` open in its own tab has **Convert to ATX…**, which does the same for the bitmap as it is in the tab (see
[Convert a bitmap to an animated texture](#convert-a-bitmap-to-an-animated-texture)).

### Fix a frame whose image cannot be found

The frames list marks the frame and the Problems panel names the missing file. Put the image in the `.atx` file's
folder or a search folder, or select the frame and choose **Frames › Locate File…** to pick it.

### Check a texture for seams and alpha

**Space** plays and pauses. The buttons above the preview change what it shows:

- **Tile**: a face three tiles across and down, with the file's wrapping and scroll, to reveal seams. A dashed outline
  marks the texture itself. It is on by itself when the file sets a wrap or scroll key.
- **Alpha**: the alpha channel alone, to check the mask.
- **Format**: a simulation of the game's texture format, to show roughly what it does to the colours.
- **Detail**: the detail texture, when the file has one.

**Light**, below the picture, darkens the surface as a dark place in a level does. **Start over** begins again as when a
level loads.

With bumps or highlights the picture is lit by a lamp in front of it. Drag on the picture to move the lamp, with the
right mouse button when the picture is larger than the pane; **Reset light** puts it back.

### Good to know (animated textures)

- Frames are stored as bare file names, never paths. Cairn finds them in the `.atx` file's folder, your search
  folders, the game's packfiles and its `user_maps` folders (see
  [Game folder and search folders](#game-folder-and-search-folders)).
- Every frame should match the first frame's size; the Problems panel says when one does not.
- Most problems have a one-click fix: right-click the underlined text, or use the button in the Problems panel.
- **Tools › Settings… › Animated textures** chooses whether new files start minimal or with an explanatory comment
  above each setting, and what the preview shows behind a frame (checkerboard, black, white or a colour of yours).
- Hover a keyword in the source editor for what it does. **Ctrl+E** moves the focus to the source editor.
- To ship the `.atx`, put it and all its images in a packfile (see
  [Release a mod in a packfile](#release-a-mod-in-a-packfile)). An `.atx` inside a packfile previews with frames from
  the same packfile, so you can check the set is complete.
- **Help › Animated textures › ATX format reference** (or **F1**) has the full `.atx` format. The frames list and menu commands are listed in
  the [reference](REFERENCE.md#atx-frames-list-and-menus).

### Limitations (animated textures)

- The format simulation approximates the game's texture conversion; the game is the final check.
- The preview always enlarges with sharp pixels, so **Filter** makes no difference in it. It shows the detail texture at
  full strength, as up close; in the game it fades with distance.
- The preview does not draw the height map: its depth only shows at an angle. One white lamp stands in for the lights of
  a level, so bumps and highlights look different in the game.
- Cairn does not paint or edit frame images; edit them in an image editor.

## Animations and meshes (RFA, V3C, V3M)

Watch, fix, make and retarget character animations (`.rfa`), edit character meshes (`.v3c`) and static meshes
(`.v3m`), and swap both with Blender through glTF or OBJ.

### What you can do

- [Preview any clip on any character](#preview-a-clip-on-a-character) as the game plays it, and see which clips the
  game's tables give each character.
- [Pose bones and edit keys](#edit-poses-and-keys), and [trim, retime, loop, mirror or tidy a clip](#use-the-clip-tools).
- [Check how an action blends over a state](#check-how-an-action-blends-over-a-state), such as a reload over a walk.
- [Make a new animation](#make-a-new-animation), in Cairn or in Blender.
- [Retarget animations to another character](#retarget-animations-to-another-character), one clip or a whole set.
- [Edit a character mesh](#edit-a-character-mesh): collision spheres, prop points, textures, levels of detail and
  bones. Static meshes edit the same way, without bones.
- [Import and export glTF](#import-and-export-gltf) to animate or model in Blender, including
  [rigging a new mesh to a stock skeleton](#rig-a-new-mesh-to-a-stock-skeleton).
- [Import and export OBJ](#import-and-export-obj) for modelling tools that prefer it.
- [Convert exporter, PS2 and Red Faction II meshes](#convert-exporter-and-ps2-meshes) (`.v3d`, `.vcm`, `.rfm`,
  `.rfc`) to `.v3m`/`.v3c`, and [Red Faction II animations](#convert-red-faction-ii-animations) to Red Faction clips.
- [Convert Red Faction for N-Gage models and characters](#convert-red-faction-for-n-gage-models-and-characters)
  (`.xff`) to `.v3m`, or `.v3c` with their walk loop.
- Turn a mesh into brushes for the level editor (see
  [Make a group file from a model](#make-a-group-file-from-a-model)).
- [See which table lines play a clip](#see-which-table-lines-play-a-clip) and copy ready-made `+State:` and
  `+Action:` lines.
- [Fix the problems Cairn reports](#fix-the-problems-cairn-reports) before you start the game.

This module doesn't change tables: it writes lines for you to paste, and the
[Tables](#tables-tbl) module edits them. Packing files into a `.vpp` is done in [Packfiles](#packfiles-vpp).

**How clips and meshes fit together.**

- A **clip** (`.rfa`) is one animation: a walk, a reload, a death, a seated driver. The tables spell clips `.mvf`.
- A **character mesh** (`.v3c`, spelt `.vcm` in the tables) has a skeleton of up to 50 bones, each with a number.
  A clip stores one track per bone *number*, not per name, so it only plays correctly on meshes with the same bones
  in the same order. Meshes that share a skeleton form a **skeleton family**; any clip made for one plays on all of
  them. Cairn shows bone names by borrowing them from the mesh you preview a clip on.
- Clips store **keys**: a **rotation key** turns a bone relative to its parent, a **position key** places it (and so
  sets its length). A bone with no position keys collapses onto its parent's joint.
- Time is shown in **frames**, 30 per second; stock clips start at frame 1. Click the time readout under the
  viewport to switch to seconds or ticks (4800 per second).
- The tables give each character **states** and **actions**. A state is a base animation that loops (stand, walk,
  crouch, seated in a jeep). An action plays once on top of it (fire, reload, flinch, death). Each bone of an action
  has a **weight** from 0 to 10: 10 replaces the state on that bone, 5 shares it, 0 leaves it to the state. **Ramp
  in** and **ramp out** fade the action in and out. States ignore ramps.

More terms (ease, control points, bind pose, LOD, prop point, collision sphere, morph data, IK) are in the
[concepts list](REFERENCE.md#clip-and-mesh-concepts).

### Try it with the samples

The `samples\rfa` folder that comes with Cairn holds a small 15-bone figure (`sample_figure.v3c`) with its texture,
three clean clips (`sample_figure_idle.rfa`, `sample_figure_walk.rfa`, `sample_figure_wave.rfa`) and a deliberately
broken one (`sample_figure_broken.rfa`). You can follow most of this chapter with them, without the game.

1. Choose **Tools › Settings…**, and on the **General** page under **SEARCH FOLDERS** press **Add…** and pick the
   `samples\rfa` folder. Press **OK**. The library now lists the figure and its clips.
2. Open `sample_figure_walk.rfa` (double-click it in the library's **Clips** tab, or **File › Open…**).
3. In the viewport header, check that **Preview mesh** shows `sample_figure.v3c`. If another 15-bone mesh was
   picked, choose `sample_figure.v3c` from the box; Cairn remembers your pick for that clip.
4. Click the viewport and press **Space** to play.

Retargeting needs two different skeletons, so its walk-through uses stock characters.

### Browse the Animations library

The **Animations** pane on the left lists every clip and mesh Cairn can find in the open file's folder, your search
folders and the game (see [The Cairn window](#the-cairn-window) for the game folder and search order). If it is
empty, set the game folder or add a search folder there.

- The **Meshes** tab groups characters by skeleton family ("miner family (9)", with the bone count). Expand a
  character to see the clips the tables give it, grouped by class and table, each with its slot ("state stand",
  "action fire (12mm)"). A clip a table names but no folder has is shown in grey italics. Static and unreadable
  meshes are under **Static meshes**.
- The **Clips** tab lists every clip with its length, bone count and a **morph** badge for clips with vertex
  animation. **Compatible with the active mesh** shows only clips that fit the tab in front.
- The filter box takes part of a name or a wildcard such as `ult2_*.rfa`.
- **Double-click** (or **Enter**) previews on the tab in front where it can: a clip plays on the mesh tab in front,
  a mesh becomes the preview mesh of the clip tab in front. Otherwise it opens a new tab. The line under the
  library says what double-click will do right now.
- **Ctrl+double-click**, **Ctrl+Enter** or a **middle-click** always opens a new tab. To make double-click always
  open a tab, choose **Always open in a new tab** under **Tools › Settings… › Animations and meshes › LIBRARY**.
- Drag an entry onto the viewport to preview it there.
- Right-click an entry for **Open in new tab**, **Preview on this mesh** / **Preview this clip**, **Open containing
  folder**, **Extract to…**, **Copy name**, **Retarget…** (clips) and **New Clip for This Mesh…** (characters).
- After copying new files in, press the library's ⟳ button or choose **Tools › Refresh Library**.
- **Every packfile open in Cairn** (a `.vpp`, a PS2 packfile, a Red Faction II `.toc_group`) gets its own group at
  the top of both tabs, named after it with its counts ("All_Levels.toc_group · 319 meshes · 60 clips"). Its
  characters are grouped into skeleton families the same way (Red Faction II `.rfc` characters too), and its clips
  list with their facts (Red Faction II clips show version 9). The group appears when the packfile's tab opens,
  follows its changes and goes when it closes; it needs no game folder. Double-click, preview, **Copy name** and
  **Extract to…** work as for the library; **Ctrl+double-click** opens the entry through the packfile's **Open in
  Cairn**, so the tab stays linked to it.
- A clip and a mesh of different games never play together: a clip stores bone indices only, so a Red Faction II
  clip on a Red Faction mesh (or the reverse) would play mangled. Double-click then opens a new tab and the status
  bar says why.

### Preview a clip on a character

*You want to see how a stock clip moves, or which clips a character has.*

1. In the library's **Meshes** tab, double-click a character, for example `ult2_guard.v3c`. It opens posed in a
   suitable clip (one the tables give it, or a stand clip); the **Preview clip** box in the viewport header shows
   which.
2. Click the viewport and press **Space** to play. Step with **Left**/**Right**, or drag along the time bar.
3. Expand the character in the library: under it are the clips the tables give it. Double-click one to play it on
   the mesh tab in front.
4. To edit a clip, open it in its own tab: **Ctrl+double-click** it, middle-click it, or right-click › **Open in
   new tab**.

A clip tab plays on a **preview mesh** you pick in the viewport header (or with **Clip › Choose Preview Mesh…**).
The list starts with the clip's own packfile (for a tab opened with **Open in Cairn**), then the other open
packfiles, then the library, each under its own heading. From the library it offers the meshes the tables play the
clip on first, then meshes with the same bone count, then the rest marked "does not fit". Cairn remembers your pick
for each clip. If the bone counts differ, the viewport says so: the
game would play the clip just as wrongly on that mesh. A mesh tab's **Preview clip** box works the same way and has
a **Bind pose** entry for no clip. Neither choice is saved into the file.

Useful while looking:

- **Camera**: left-drag orbits, middle-drag (or **Shift**+left-drag) pans, the wheel zooms. **F** frames the
  selected bones or everything; **1**, **3** and **7** give front, side and top views; **5** switches perspective.
  To reverse the orbit along either axis, see **Tools › Settings… › General › 3D viewport mouse**.
- The viewport toolbar shows or hides the skeleton, bone names (**Aa**), the grid, collision spheres, prop points
  and the root's path, and switches between the clip and the bind pose. The eye button picks textured, flat,
  wireframe or hidden mesh, edges on the mesh, full bright, the background and **Statistics** (the counts of the LOD
  shown: submeshes, vertices, triangles, textures, bones, collision spheres and prop points).
- The speed box under the viewport plays from 0.1× to 4×.
- **Clip › Compare With…** (**Ctrl+Alt+G**) plays a second clip as a ghost skeleton in step with this one, for
  example a stock original beside your edit. The chip in the viewport header hides it or stops comparing.
- The **Table usage** tab in the bottom panel lists every table line that plays the clip; see
  [See which table lines play a clip](#see-which-table-lines-play-a-clip).

Every control is described in the reference: [viewport](REFERENCE.md#animation-viewport),
[transport](REFERENCE.md#transport-and-layered-preview) and [library](REFERENCE.md#animations-library).

### Edit poses and keys

Every edit is one step in the tab's undo history (**Ctrl+Z**, **Ctrl+Y**), and the **Edit** menu names the step it
will undo. Nothing is written until you save. A clip opened from inside a `.vpp` asks where to save a copy.

Pose editing needs a preview mesh that fits the clip, because it needs the bone names and hierarchy.

#### Pose bones in the viewport

*An elbow clips through the body, the head looks the wrong way, a hand misses the weapon.*

1. Click the joint of the bone to change (**Ctrl+click** adds more bones). Its row comes into view in the timeline.
2. Press **E** for the rotate tool, or **W** for the move tool (only the root and bones whose position is animated
   can move). Choose the axes in the space box next to the tools: **Local**, **Parent** or **Model**.
3. Decide how the change applies with the **Key** toggle in the viewport toolbar:
   - **Key on** (auto-key, the default): the change is written as a key at the playhead, for the selected bones
     only. The rest of the motion stays as it was. Use it to fix one moment.
   - **Key off** (layer edit): the same change is added to *every* key of the bone, so the whole animation shifts.
     Use it for something wrong throughout, like a head tilted the whole time. The small arrow next to **Key**
     limits the change to a time range that fades in and out.
4. Drag a ring (rotate) or an arrow (move). Hold **Ctrl** to snap to 5° or 1 cm; **Esc** cancels the drag. Each
   drag is one undo step.
5. For hands and feet, turn on **IK**, choose the move tool and drag the hand or foot itself: the arm or leg bends
   to follow while the shoulder or hip stays put. IK writes keys, so it needs **Key** on.

The badge at the bottom left of the viewport always says what a drag will do ("Auto-key — keys hand-l at the
playhead (12 f)") or why there is no gizmo: no fitting preview mesh, the bind pose showing, a clip tool open, no
bone selected, or a bone that cannot move. IK works on the stock humanoid rigs and on any skeleton whose bone names
say upper arm, forearm, hand, thigh, shin and foot on each side.

For an exact offset typed as numbers, use **Clip › Offset Bone…** (**Ctrl+Alt+F**): it does the same as a layer
edit. Tool details are in [pose editing tools](REFERENCE.md#pose-editing-tools).

#### Work with keys in the timeline

The **Timeline** tab of the bottom panel shows every key of every bone: rotation keys as diamonds, position keys as
squares, the bone's weight at the right of its row and a coloured dot on bones with a problem.

- **Select** keys by clicking (**Ctrl** toggles, **Shift** adds) or by dragging a box on empty space. Click a mark
  in the **All keys** row to select every key at that time; double-click a row name for all keys of a bone.
- **Move** selected keys by dragging (they snap to frames; hold **Alt** for free). **Ctrl+drag** copies them.
  Drag a grip on the ruler to scale the selection in time about the playhead.
- **Delete** with **Del**. **Copy**, **cut** and **paste at the playhead** with **Ctrl+C**, **Ctrl+X**, **Ctrl+V**;
  keys paste into any clip in any tab, matched by bone name. **Ctrl+Shift+V** pastes mirrored onto the left/right
  partner bones.
- **K** keys the selected bones where they are at the playhead, to hold a pose or give you keys to edit.
- Drag the start and end triangles on the ruler to change where the clip starts and ends.
- Double-click a key to open it in the **Key** inspector on the right.

Deleting every position key of a bone makes it collapse onto its parent; the status bar and Problems tab warn you.
All mouse actions and keys are listed under [timeline](REFERENCE.md#animation-timeline).

#### Fine-tune a key

The **Key** inspector edits the keys selected in the timeline:

- **ROTATION**: angles in degrees (or the quaternion), relative to the parent bone.
- **EASES**: **Ease in** and **Ease out** make the bone arrive or leave gently, from 0 % (even speed) to 100 %. A
  small curve shows the effect.
- **POSITION** and **CONTROL POINTS** for position keys: the control points shape the path between keys.
  **Auto (linear)** gives straight segments at even speed; **Auto (smooth)** passes smoothly through each key.

The **Bone** inspector sets the selected bones' weight (**0**, **5**, **10**, or to the **Upper body**, **Lower
body** or **All bones**) and shows whether the clip's bone length differs from the mesh. The **Clip** inspector
holds the start, end, ramps and version. Every field has a tooltip saying what the game does with it; all fields
are listed under [inspectors](REFERENCE.md#clip-bone-and-key-inspectors).

#### Clean up a pop

*A bone jumps at one moment, often at the end of a clip or where two halves were joined.*

1. Play slowly (set the speed to 0.25×, or step with **Left**/**Right**) and click the joint that jumps.
2. Look at the **Problems** tab first: a pop is often a reported problem with a one-click fix (a lone rotation key,
   a segment the game snaps instead of turning, control points left at zero, a key outside the clip).
3. Otherwise pick the fix that suits the cause:
   - A stray key: select it in the timeline and press **Del**, or drag it to a better time.
   - A key with the wrong pose: double-click it and correct it in the **Key** inspector, or pose the bone with
     **Key** on.
   - A sudden jump at a key: in the **Key** inspector's **EASES**, a negative ease is shown in orange; set it to 0 %.
   - The end does not match the start of a looping clip: [make it loop](#make-a-clip-loop).
   - Many messy keys: **Clip › Reduce Keys…** or **Clip › Resample (Bake)…**.
4. Turn on **Ghost of the saved clip** (viewport eye button) to compare your edit with the version on disk.

### Use the clip tools

The **Clip** menu's tools each open a dialog that previews the result live in the main viewport (a **Preview**
badge shows in its header) and lists **WHAT WILL CHANGE**. Nothing changes until you press **OK**, which applies it
as one undo step.

#### Trim a clip

1. Optionally select keys in the timeline that span the part to keep.
2. Choose **Clip › Trim / Crop to Range…** (**Ctrl+Alt+T**).
3. Set **From** and **To**. **From playhead** and **To playhead** copy the playhead's time; **Whole clip** and
   **Selected keys** reset them.
4. Press **OK**. What stays plays exactly as before, and ramps that no longer fit are shortened.

#### Make a clip faster or slower

1. Choose **Clip › Retime…** (**Ctrl+Alt+R**).
2. **Scale by** a percentage (200 % is twice as long, half the speed) or **Set length to** an exact duration.
3. Under **SCALE ABOUT**, choose what stays put: **Start**, **Playhead** or **End**. Press **OK**.

To move a clip in time without changing its speed, use **Clip › Shift in Time…** (**Ctrl+Alt+H**); **Start at
1 f** lines it up with frame 1, as stock clips are.

#### Make a clip loop

*A walk or idle hitches when it starts again.*

1. Choose **Clip › Make Loopable…**.
2. Under **BLEND**, choose **The end blends into the first pose** (the usual choice) or **The start blends out of
   the last pose**, and set the **Window**: how long the cross-fade lasts.
3. For a walk or run that travels, keep the root's travel on the axis it moves along (**Keep Z (forward)** is
   ticked for you when the root travels forward), so the character does not slide back.
4. The summary shows the seam (the largest jump from the last pose to the first) before and after. Press **OK**.

The root travel options need a fitting preview mesh; the blend works without one.

#### Other clip tools

| Tool | Use it to |
|---|---|
| **Reverse…** (**Ctrl+Alt+V**) | Play the clip backwards. |
| **Recompute Start/End…** | Set start and end to the first and last key after edits. |
| **Resample (Bake)…** (**Ctrl+Alt+B**) | Replace messy keys with evenly spaced ones, for example after an import. |
| **Reduce Keys…** (**Ctrl+Alt+D**) | Drop keys the motion does not need, within a tolerance. Makes baked clips easier to edit. |
| **Mirror Left/Right…** | Make a left-handed version: every bone takes its partner's motion, reflected. |
| **Offset Bone…** (**Ctrl+Alt+F**) | Add a typed rotation or move to every key of the selected bones, over the clip or a range. |
| **Remove / Scale Root Motion…** | Make the clip play in place, or change how far it travels. |
| **Set Bone Lengths…** | Stop a clip stretching the character, using the stand clip's bone lengths (problem RFA023). |
| **Conform to Skeleton…** | Re-lay a clip out for a mesh with the same bones in a different order, or a few extra or missing bones. For a really different rig, retarget. |
| **Set Weights…** | Set how strongly an action drives each bone (all, upper body, lower body, selected). |
| **Normalise…** | Repair structural problems in clips from other tools, clearing several Problems at once. |
| **Convert to Version 7 / 8**, **Strip Morph Data** | Change the format version, or remove vertex animation that only fits one mesh. |

Every tool's options are in [clip tools](REFERENCE.md#clip-tools) and
[versions and morph data](REFERENCE.md#versions-and-morph-data).

### Check how an action blends over a state

*An upper-body action looks right on its own but wrong in game over a walk, or a new action snaps in.*

The game plays an action on top of the current state using the action's bone weights and ramps. The layered
preview plays that same blend.

1. Open the action clip. With the samples, open `sample_figure_wave.rfa` (its arm bones have weight 10, the rest 0).
2. Under the viewport, press **Play as action over state** and pick the state in the box beside it. The preview
   mesh's own table states come first, then every clip with the same bone count (with the samples, pick
   `sample_figure_idle.rfa`).
3. Play. A badge over the viewport says the layered preview is on; the ramps are the shaded ends of the time bar.
4. Adjust and watch:
   - Bones the action should own need weight 10; bones that should keep the state need 0. Change weights in the
     **Bone** inspector or with **Clip › Set Weights…**. The timeline shows each bone's weight.
   - If the action snaps in or out, lengthen **Ramp in** or **Ramp out** in the **Clip** inspector.

Only the preview changes. Clip tool previews also play layered while this is on. If nothing seems to change, the
weights may all be 0, or the ramps longer than the clip (problem RFA022).

### Make a new animation

*Your character needs a motion no stock clip has: a gesture, a taunt, a different idle.*

Cairn suits short and derivative work: a variant of a stock motion, a pose fix, a short new gesture. It is also
where every clip gets its game-specific finishing: weights and ramps, the layered preview, looping, key reduction,
the Problems list, a unique name and a table line. A substantial new motion is easier to animate in Blender, since
Cairn has no curve editor, no onion skinning, no constraints, and IK only on arms and legs. You can mix the two:
block a motion out in Blender and finish it here, or start here and move to Blender when it outgrows the tools.

**In Cairn**

1. Choose **File › New › Animation clip…** (**Ctrl+N**), or right-click the character in the library › **New Clip
   for This Mesh…**.
2. Under **CHARACTER MESH**, check the mesh (the tab in front is picked for you; **Browse…** takes a `.v3c`).
3. Under **KIND AND LENGTH**, choose **State (loops)** or **Action (plays once)** and set the **Length**.
4. Under **STARTING POSE**, keep **A reference clip's pose**: the character's stand clip is picked for you, so the
   new clip has the same bone lengths as the character's other clips. Use **The mesh's bind pose** only when the
   character has no stand clip.
5. Enter a new **NAME** (at most 59 characters) and press **Create**. The clip opens in a new, unsaved tab with
   every bone holding the starting pose.
6. Pose it: move the playhead, click a joint, press **E** and drag with **Key** on; each drag writes a key. Use
   **W** with **IK** on to place a hand or foot. **K** in the timeline holds the selected bones' pose. See
   [Edit poses and keys](#edit-poses-and-keys).
7. Shape the timing by dragging keys in the timeline and setting eases in the **Key** inspector.
8. For a state, use **Clip › Make Loopable…**. For an action, set the bone weights and ramps and check it with
   [Play as action over state](#check-how-an-action-blends-over-a-state).
9. Clear the Problems tab, then **File › Save** (**Ctrl+S**); it asks where to write the new file.
10. In the **Table usage** tab, press **Copy table line** and add it to your class (see
    [Get your work into the game](#get-your-work-into-the-game)).

**Through Blender**

1. Open the character (or a related clip playing on it) and choose **File › Export › glTF…** (**Ctrl+E**). Under
   **ANIMATIONS**, tick a stock clip close to what you want, at least its stand clip.
2. In Blender, animate that armature. Pose bones only; never move bones in Edit Mode, and keep the bone names.
   Every clip of a character must carry the same bone lengths, and the clip takes them from the animation.
3. Export glTF 2.0 with the armature and its animation, then in Cairn choose **File › Import › Animation from
   glTF…** (**Ctrl+I**) with the character as the **TARGET MESH**. For an action, set **Ramp in** and **Ramp out**.
4. Finish it as in steps 6 to 10 above: weights and ramps, looping, **Clip › Reduce Keys…** for a densely baked
   motion, the Problems list, a new name and the table line.

Every New Clip option is in the [New Clip dialog](REFERENCE.md#new-clip-dialog) reference.

### Retarget animations to another character

Clips only fit the skeleton they were made for. **Retarget** moves a clip onto another skeleton bone by bone,
matched by name, giving it the target's proportions while keeping what matters in place: hands on the wheel, feet
on the floor.

#### Retarget one clip

*Your female miner needs the jeep-driving pose only the male rig has, or your custom character has to sit in the
jeep.*

1. Open the clip (for example `park_jeep_driver.rfa`), playing on the mesh it was made for, and choose **Clip ›
   Retarget…** (**Ctrl+R**). You can also right-click a clip in the library › **Retarget…**.
2. On the **Source & target** tab, check **KIND OF CLIP (PRESET)**. Cairn suggests one and says why:

   | Preset | Use it for | What it keeps in place |
   |---|---|---|
   | **Seated / fixed controls** | Drivers, gunners, turret operators. | Hips on the seat; hands and feet where the source's were. |
   | **Standing / locomotion** | Standing, walking, running, crouching, jumping, dying; almost everything else. | The target's hips at its own height, feet on its own ground; a two-handed weapon stays gripped. |
   | **Rotation only** | Swimming and anything with no contact with the ground or a control. | Nothing: every joint turns as the source's. |

3. Under **TARGET RIG**, choose the **Target mesh**: the character that should get the clip. The rest of the rig
   settings fill in by themselves for the four stock humanoid rigs.
4. Under **OUTPUT**, check the **File name** (such as `af_female_jeep_driver.rfa`) and the **Save folder**.
5. Watch the preview: the target mesh plays the result, with the source as a thin coloured skeleton in step.
   **Side by side** shows the source mesh beside it instead.
6. If the target is not a stock rig, check the **Bone map** tab: each target bone lists the source bone that drives
   it. Rows with errors stop the retarget; **Auto-map** pairs everything again.
7. Read the **Report** tab. The **OUTPUT CHECKLIST** should be all ticked. **PINNED CONTACTS** should show about
   0 cm for each held hand or foot; more means the limb was "fully stretched" and could not reach. Differences in
   **HANDS, FEET AND HEAD** are proportions, not errors (a shorter character's head sits lower).
8. Press **Retarget** to open the result in a new, unsaved tab where you can fine-tune it, or **Save as…** to write
   it now.

If the character floats or sinks, use **Standing / locomotion** rather than Seated for anything that stands, and
check both rigs have a stand clip as **Reference clip**. If a limb is fully stretched (often deaths lying flat),
try another preset or fix that moment afterwards with IK. Every option is described under
[Retarget dialog](REFERENCE.md#retarget-dialog).

#### Retarget a whole character's set

*You built a new character type and want every clip the miner has.*

1. Choose **Tools › Batch Retarget…**.
2. On the **Rigs** tab, set the source and target meshes.
3. On the **Clips & output** tab, leave the preset on **Automatic (per clip)**: each clip gets the preset the single
   dialog would suggest.
4. Fill the queue: pick a class under **Every clip the tables give** (for example `miner1`) and press **Add class**
   for every state, action and weapon-specific clip it has; or tick clips under **ADD CLIPS FROM THE LIBRARY** and
   press **Add checked**; or **Add files…**.
5. Check **QUEUE AND OUTPUT NAMES**: a warning marks a name that is too long, taken by another clip or used twice.
6. Set the output **Folder** and **Name pattern**, then press **Run**. If any output exists, Cairn asks once whether
   to replace. **Stop** stops after the clip in progress; what is done stays written.
7. The **RESULTS** list shows each clip's status, preset and pinned contacts. Double-click one to open it on the
   target mesh.
8. Press **Copy table lines** for `entity.tbl` lines that give the new clips the same states and actions as their
   sources, ready for your new class. **Save report…** keeps a record.

Name pattern tokens and the other options are under [Batch retarget](REFERENCE.md#batch-retarget).

### Edit a character mesh

Open a `.v3c` (or a static mesh, `.v3m`) and use the inspector's **Structure** tab. Select a node in the tree (or click a joint, collision
sphere or prop point in the viewport) and edit it in the pane below the tree, or drag it in the viewport with the
move (**W**) and rotate (**E**) tools. Turn on **Spheres** and **Prop points** in the viewport toolbar to see and
click them; if a joint wins the click, click the same spot again.

- **Collision sphere too small or in the wrong place**: select the sphere, then with **W** drag the arrows to place
  it and drag its outline (or the round grip) to change the radius. Or type **CENTRE** and **Radius**, and change
  **Bone**. Spheres have no rotation.
- **New hit sphere**: select a bone and choose **Mesh › Add Collision Sphere**. Name it as the tables expect
  (`head`, `torso`…). A static mesh has no bones, so its spheres and prop points belong to the whole model.
- **Weapon held in the wrong spot**: select the prop point and drag it with **W** and **E**, or type its
  **POSITION** and **ORIENTATION**. Pick a preview clip that holds the weapon so you place it in the pose that
  matters; it follows its bone in every other pose. Edits apply to every level of detail.
- **A joint in the wrong place in the rest pose**: select the joint and drag it. While you do, the viewport shows the
  bind pose and the skin stays still (the preview clip comes back when you press **Q** or select something else).
  The **Children** toggle decides whether the bones below come along.
- **Wrong texture**: select the material under **Materials** and type a **Texture** name, or press **Browse…** to
  pick from every texture the game and your folders provide.
- **Level of detail switches too early**: select the LOD and change its **Distance**.
- **Bone named wrong or on the wrong parent**: select it and change **Name** or **Parent**. Renaming changes no
  clip, since clips use bone numbers.
- **Bones in the wrong order**: **Mesh › Reorder Bones…**. Every clip made for the mesh then needs conforming; the
  dialog offers to conform the open clip tabs that preview this mesh in the same step. Clips that are not open:
  open each and use **Clip › Conform to Skeleton…** with the saved mesh.

**F2** renames the selected node, **Del** removes the selected sphere or prop point. Each change is one undo step.
Save the mesh under a new name and point your class's `$V3D Filename:` at it (spelt `.vcm`). Every editor and the
**Mesh** menu are described under [mesh editing](REFERENCE.md#mesh-editing).

### Import and export glTF

Cairn reads and writes glTF 2.0 with the same conventions as REDUX, so files move between Cairn, REDUX, Blender and
other glTF tools. A clip exported and imported back unchanged comes back exactly; if another tool re-saved it, the
motion comes back very closely but timing, ramps and weights take the import's defaults. Morph (vertex) animation is
never exported.

#### Send a clip or mesh to Blender

1. Open the mesh, or a clip playing on the mesh you want.
2. Choose **File › Export › glTF…** (**Ctrl+E**).
3. Under **INCLUDE**, pick the levels of detail, collision spheres, prop points and **Textures as** PNG or TGA, or
   **Skeleton only (no geometry)**. PNG is shown by every glTF reader; TGA keeps the game's texture files for Red
   Faction work (Blender and Cairn read it, most viewers don't).
4. Under **ANIMATIONS**, tick other clips of the same skeleton to put in the same file.
5. Under **FORMAT**, choose **.gltf + .bin + textures** (the only one REDUX reads) or **Single .glb** (one
   file with PNG textures inside, fine for Blender).
6. Leave **Write RF key extras (rf_keys)** on so a clip comes back exactly if you import it unchanged.
7. Choose the output path and press **Export**. The dialog lists what was written and any warnings.

#### Bring an animation in from Blender

1. In Blender, export glTF 2.0 (`.gltf` or `.glb`) with the armature and its animations. Name the bones like the
   target character's; Cairn matches exact names first, then the stock rigs' naming, then body part and side.
2. In Cairn choose **File › Import › Animation from glTF…** (**Ctrl+I**), or drop the file on the window (a file
   with both animations and meshes asks which to import).
3. Tick the **ANIMATIONS** to import and choose the **TARGET MESH**.
4. On the **Bone map** tab, fix any bone paired with the wrong node. Bones with no node hold the reference clip's
   pose and do not move.
5. Check **OPTIONS** if the file did not come from Cairn or REDUX: **Start at** (stock clips start at frame 1),
   **Bone weight**, **Ramp in**/**Ramp out** for actions, **Reduce keys**.
6. Press **Import**. Each animation opens as a new, unsaved clip tab on the target mesh. Fix anything in the
   Problems tab, then save.

#### Build or re-skin a character mesh

*You modelled a new character, or a new outfit for an existing skeleton.*

1. To keep an existing character's skeleton, collision spheres and prop points (so all its clips keep working),
   open that character first.
2. Choose **File › Import › Mesh from glTF…**.
3. Under **BUILD**, choose **Character (.v3c)** or **Static mesh (.v3m)**. To re-skin, tick **Replace the geometry
   but keep the skeleton, spheres and prop points of** and pick the open character.
4. Check **OPTIONS**: **Scale** (0.01 for a file in centimetres), **Texture names** (**Name them .tga** is
   recommended) and the LOD distances.
5. Read the **PRE-FLIGHT** list: everything that breaks a limit, or was converted or assumed, with a fix hint.
   Errors disable **Import**.
6. Press **Import**. The mesh opens in a new, unsaved tab; save it.

Name objects `_LOD0`, `_LOD1`, `_LOD2` in Blender to set the levels of detail. Collision spheres and prop points
come from nodes named `rf_csphere::name` and `rf_prop::name` under their bones. A static mesh's submesh pivots on
its object's origin in Blender (an object left at the origin pivots on the centre of its bounding box).

#### Rig a new mesh to a stock skeleton

*You want your new model to play every clip a stock character has.*

Rigging (giving every vertex its bone weights) happens in Blender; Cairn has no modelling or weight painting. Cairn
gives Blender the skeleton and takes the result back onto the very same skeleton, so every clip for it plays on
your mesh.

1. **Export the skeleton.** Open a character with that skeleton and export glTF (**Ctrl+E**), with a stand clip
   and a walk if you want to test in Blender. Prefer a character whose bind pose is a T-pose: `merc_grunt.v3c`
   rather than `merc_com.v3c`, `ult2_guard.v3c` rather than `riot_guard.v3c`.
2. **Fit and weight in Blender.** Move, rotate and scale your mesh over the armature, apply the mesh's transforms,
   parent it to the armature (for example **With Automatic Weights**) and paint weights until the joints bend
   well. Leave the stock mesh out of the export.
3. **Export glTF 2.0** with your mesh and the armature.
4. **Import onto the skeleton.** With the same character open, choose **File › Import › Mesh from glTF…**,
   **Character (.v3c)**, tick **Replace the geometry but keep the skeleton, spheres and prop points of** and pick
   it. Read the pre-flight list and press **Import**.
5. **Test with stock clips.** With the new tab in front, double-click the character's clips in the library. Check
   elbows, shoulders, knees and neck in a walk, a run and a crouch; fix the weights in Blender and import again.
6. **Finish** in the **Structure** tab (fit the collision spheres, place prop points, check textures and LOD
   distances) and save under a new name.

Rules on the Blender side:

- **Don't change the armature's rest pose**, its scale or its bones. Move the mesh to fit the skeleton, never the
  bones in Edit Mode; Cairn keeps the stock bind pose, so a moved bone would make the skin distort in every clip.
  Use **Scale** 0.01 in the import dialog rather than scaling objects.
- **Don't add, rename or delete bones.** Joints are matched by name; a joint that matches no bone (MI011) hands its
  vertices to its parent. A new bone means a new skeleton, and no stock clip fits a new skeleton.
- **Weight every vertex** (an unweighted one won't bend, MI006), **at most 4 bones per vertex** (Blender:
  **Weights › Limit Total**, 4; more are cut to the strongest 4, MI007).
- **At most 3 levels of detail, 7 textures each.** Object names hold 23 characters and texture names 31, in plain
  Latin letters.
- **A character (`.v3c`) must be one submesh.** The game keeps only the last submesh of a `.v3c`, so join your objects
  before exporting (MI028 warns if you don't, and V3C028 offers a fix). A static mesh (`.v3m`) may have many.
- **Textures are names, not files.** The mesh stores only each texture's file name; ship the textures with your mod.
  The game also finds a `.png` or `.dds` with the same name as the `.tga`.

All dialog options and pre-flight codes are under
[glTF options for clips and meshes](REFERENCE.md#gltf-options-for-clips-and-meshes).

### Import and export OBJ

Wavefront OBJ is the plainest 3D exchange format: geometry, texture coordinates and materials, with no bones,
weights or animation. Use it for tools that read OBJ better than glTF; for characters, glTF is the better choice.

**Export a mesh as OBJ**

1. Open the `.v3m` or `.v3c` and choose **File › Export › OBJ…** (or **File › Convert to › Wavefront OBJ**).
2. Pick the **Level of detail** (LOD 0 alone is usually what you want to edit; 3D tools show every object at once).
3. Leave **Textures (as PNG beside the .obj)** on to get the textures as images the `.mtl` points to.
4. Leave **Write Cairn's metadata lines** on: they are comment lines other tools ignore, and they let Cairn rebuild
   the submeshes, LODs, render flags, double-sided faces and prop points when the file comes back.
5. Choose the output and press **Export**. A character is written in its bind pose, without its skeleton.

**Import an OBJ as a mesh**

1. Choose **File › Import › Mesh from OBJ…** and pick the `.obj`; keep its `.mtl` beside it.
2. Under **BUILD**, choose **Static mesh (.v3m)** or **Character (.v3c)**. OBJ has no bones: for a character, tick
   **Use the skeleton, spheres and prop points of** an open character mesh, and every vertex follows its nearest bone.
   For real skinning, weight the mesh in Blender and import glTF instead.
3. **Restore from Cairn's metadata lines** appears for a file Cairn exported: leave it on to get the mesh back as it
   was.
4. Check **OPTIONS**: **Scale** (0.01 for centimetres), **The file is Z-up** (off for Blender, Maya and 3ds Max's
   default export), **Texture names** (**Name them .tga** is recommended) and the LOD distances (objects named
   `_LOD0`, `_LOD1`, `_LOD2` become levels of detail).
5. Read the **PRE-FLIGHT** list: polygons that were triangulated, materials without a texture, a missing `.mtl`, and
   anything over the game's limits. Errors disable **Import**.
6. Press **Import**. The mesh opens in a new, unsaved tab; save it.

Texture names come from each material's image (`map_Kd`), else from the material's name; faces without a material get
`default.tga`. The pre-flight codes are listed under
[OBJ mesh import findings](REFERENCE.md#obj-mesh-import-findings).

### Convert exporter and PS2 meshes

Cairn reads mesh formats the PC game does not load, shows them in 3D and converts them to `.v3m`/`.v3c`. It never
saves them in their own format.

| Format | What it is | Converts to |
|---|---|---|
| `.v3d` | The 3ds Max exporter's static mesh (the source a `.v3m` was made from) | `.v3m` |
| `.vcm` | The exporter's character mesh, with skeleton, collision spheres, prop points and weights | `.v3c` |
| `.rfm` | Red Faction's PlayStation 2 static mesh, or Red Faction II's static mesh | `.v3m` |
| `.rfc` | Red Faction's PlayStation 2 character mesh, or Red Faction II's character mesh | `.v3c` |
| `.xff` | Red Faction for N-Gage's model or character (its levels open in the Levels module) | `.v3m`, or `.v3c` and `.rfa` |

(The tables also use `.vcm` and `.v3d` as spellings of `.v3c` and `.v3m`; those are the PC meshes, not these source
files.)

1. **Open one** like any file, or select it in a packfile and use **Open in Cairn**. The tab shows the converted
   mesh, read-only, with a banner and a **Convert…** button. A character plays preview clips like a `.v3c`.
   **Problems** lists, as information, what converting approximates.
2. **Convert** with **Convert…** on the banner or **File › Export › Convert to .v3m/.v3c…**. Choose where the file
   goes: next to the source, into a folder, or into the packfile it came from as a new entry (save the packfile to
   keep it). A taken name gets a free one (`box (2).v3m`) unless you tick **Replace**. The window lists what the
   conversion changed.
3. **Many at once**: in a packfile, select the meshes and choose **Convert meshes and animations…** (right-click, or
   the Packfile menu). You get one report of what could not be converted and what was approximated.

PS2 meshes lost some detail in the PS2 build. When the exporter mesh with the same name is beside a `.rfm`/`.rfc`
(same packfile or folder), Cairn converts that instead and says so. Texture names are kept; they name `.tga` files,
which the packfile's **Convert to .tga…** makes from the PS2 texture packs (see [Packfiles](#packfiles-vpp)). Damaged
files open with the reason in Problems and cannot be converted. The whole PS2 conversion route is in
[Making a mod](#making-a-mod); conversion details are under
[exporter and PS2 mesh conversion](REFERENCE.md#exporter-and-ps2-mesh-conversion).

**Red Faction II meshes** (the PC game's `.rfm` and `.rfc`) open the same way. Their textures come from the `.peg`
packs beside them (in their folder, or in the same packfile group). Converting translates the texture names to Red
Faction textures, using REDUX's tables; in the Convert window, **Keep the Red Faction II texture names** writes the
textures from the packs beside the converted mesh as `.tga` files instead. They also convert to glTF (**File ›
Convert to**), keeping their own texture names, with the textures as PNG. The report lists what is approximated, such
as material settings Red Faction has no place for. Early prototype versions open with the reason in Problems. See
[Use Red Faction II content](#use-red-faction-ii-content).

A Red Faction II character always converts to one submesh, because the game keeps only the last submesh of a `.v3c`.
Many of them use more than 7 textures, so Cairn combines the fewest it can into an atlas (`<mesh>_atlas.tga`) and
writes it beside the converted mesh, whichever texture option you choose, so ship that file with your mod. It needs the
`.peg` packs beside the source mesh. Tiling textures and textures with different material settings stay separate, and
if too few can be combined the conversion stops and names them.

### Convert Red Faction II animations

Red Faction II's animations are `.rfa` files too, but in their own version (9), which Red Faction cannot play. Cairn
plays them and converts them to Red Faction clips (version 8); it never writes them in their own version.

1. **Open one** like any file, or select it in a packfile group and use **Open in Cairn**. It opens in a clip tab,
   read-only (**Save** is off), with a banner and a **Convert…** button. **Problems** lists, as information, what
   converting approximates.
2. **Watch it play.** A clip stores no bone names, so Cairn picks the Red Faction II character that fits it best,
   converted on the fly: one beside the clip (in its packfile group or folder) or, failing that, one of the Red Faction
   II install the clip comes from. The name decides first (`mech_bash` plays on `mech_suit`, `tang_hudtalk60` on
   `tangier_hudhead`), then the character whose skeleton the clip was made on. A selected `.rfa` in a packfile group
   previews the same way, on a character of the group. **Preview mesh** lists the Red Faction II characters of the
   clip's own packfile group first, then of the other open packfiles, best first (name, then fit, shown in mm);
   pick another to watch it on that one: your pick wins over Cairn's and is remembered. Red Faction meshes are left
   out (the clip would play mangled on them); tick **Other game** to list the library's anyway. With no character
   found, the viewport says so: open a Red Faction II packfile group, or pick a mesh from **Preview mesh**.
   A Red Faction II character's tab works the other way round: its **Preview clip** lists the Red Faction II clips of
   the open packfiles with its bone count, best fit first.
3. **Convert** with **Convert…** on the banner or **File › Convert to › Red Faction clip (.rfa)**. Choose where the clip
   goes: next to the source, into a folder, or into a packfile you can change. The clip keeps its name; a taken name
   gets a free one (`medm_talk (2).rfa`), and a Red Faction II clip (the source or another, a file or a packfile
   entry) is never replaced, even with **Replace**. Every key is kept.
4. **Many at once**: in a packfile group, select the animations (and meshes) and choose **Convert meshes and
   animations…**. Red Faction clips among the selection are left alone.

The converted clip plays on a mesh with the same bones in the same order: a Red Faction II character converted to
`.v3c` (see [Convert exporter and PS2 meshes](#convert-exporter-and-ps2-meshes)). Red Faction II stores no eases or
control points, so the converted clip moves in straight lines between keys (they are 1/60 s apart in most clips). A
clip with vertex (face) animation moves the vertices of the Red Faction II mesh it was made for, so it plays as made
only on the character converted from that mesh. See
[Red Faction II animation conversion](REFERENCE.md#red-faction-ii-animation-conversion).

### Convert Red Faction for N-Gage models and characters

Red Faction for N-Gage's scenes are `.xff` files in its `redfaction.cfl` archive. Models (props, items, ammunition,
weapons, doors, vehicles) and characters (the enemies and the player) open here; levels open in the Levels module.
Cairn tells them apart by what the file holds, not by its name. Cairn never writes `.xff` files.

1. **Open one** from the archive (see [Open the Red Faction for N-Gage archive](#open-the-red-faction-for-n-gage-archive)):
   select it to see it in the preview, or use **Open in Cairn**. A loose `.xff` opens with **File › Open…**; keep the
   textures beside it. The tab shows the mesh read-only, with a banner that counts its nodes, meshes, triangles,
   textures and animation tracks, and a **Convert…** button. **Problems** lists, as information, what converting
   changes.
2. **Watch a character walk.** Each N-Gage character has one animation, a walk loop (the game plays it faster or
   slower with the character's speed). The tab plays it at once: it is the entry under **This file** in **Preview
   clip**. No other clip is offered, because none fits the character's skeleton.
3. **Convert** with **Convert…** on the banner, **File › Convert to** or the archive entry's **Convert to**. A model
   becomes a `.v3m`, a character a `.v3c` and its loop `<name>_walk.rfa` (`enemy_ug.xff` gives `enemy_ug.v3c` and
   `enemy_ug_walk.rfa`); both also convert to glTF and OBJ. The archive is read only, so the files go next to it or
   into a folder.
4. **Many at once**: in the archive, select the `.xff` entries and choose **Convert meshes and animations…**. Levels
   in the selection are listed as converted by the Levels module, and left out.

The Convert window adds a **Red Faction for N-Gage** section:

- **Scale** (metres per N-Gage unit): 2.35 by default, which makes the N-Gage player as tall as Red Faction's. The
  files do not say how big they are; the value was measured from the game's sizes. Any value from 0.01 to 100 works,
  as in the Levels module.
- **Write the textures the meshes name beside them** (on by default): copies each texture from the same archive or
  folder next to the converted mesh, under the name the mesh uses. The mesh names each `.pcx` texture as `.tga`, and
  the copy is written as that `.tga`.

Both choices are remembered, and also used when a conversion runs without the window, as in the Levels module.

What converting does:

- **Kept:** the shape, the UVs and the texture names. The front faces are turned to Red Faction's side.
- **Characters:** every animated part becomes a bone, weighted fully to it (the N-Gage characters are rigid parts,
  not skinned); parts that never move hang from an added bone `root`, and animated helpers without geometry are left
  out. The bind pose is the pose at the start of the walk loop. These are new characters: Red Faction's stock
  animations do not play on them, and their own clip plays only on them. Opened in Cairn, the converted `.v3c` plays
  the `<name>_walk.rfa` beside it (under **Beside this file** in **Preview clip**); without it, it starts in the bind
  pose. The bosses' nano shield (`g_nanoshield`), a sphere the game draws round them only while the shield is up, is
  left out, as a `.v3c` cannot hide a part.
- **Approximated:** the material blends. See-through materials become alpha-blended, additive ones (lasers, glows)
  additive, and the darkening blend, which a Red Faction mesh cannot hold, alpha-blended. Every face is single-sided.
- **Dropped:** the baked vertex lighting (Red Faction lights the mesh itself) and material settings whose meaning is
  unknown. Parts drawn only in their vertex colours get a solid colour each from a small generated texture,
  `<name>_colours.tga`, written beside the mesh. Collision shapes, helper points, lights, sprites and particle
  emitters are not converted.
- **Changed names:** a `.pcx` texture is named and written as `.tga`. Texture names longer than 31 characters are
  shortened, and the copy is written under the new name. 16-bit `.tga` textures that declare an alpha bit no pixel sets are copied with "no alpha" in their header (the
  pixels are the same), so they draw opaque, as in the N-Gage game.
- **Missing textures** are named in the report. Five textures are missing from the game's own archive too.

See [Red Faction for N-Gage model conversion](REFERENCE.md#red-faction-for-n-gage-model-conversion).

### See which table lines play a clip

The **Table usage** tab of the bottom panel reads the game's `entity.tbl`, `weapons.tbl`, `pc_multi.tbl` and
`fpgun.tbl` (your mod's copy wins if it comes first in the search order).

- **For a clip** it lists every table line naming it (table, class, state or action, weapon block, line number) and
  the meshes that play it, with a warning when a mesh's bone count differs. Double-click a mesh to preview the clip
  on it.
- **For a mesh** it lists each class that uses it, with its clips. Double-click a clip to open it, or right-click ›
  **Preview on this mesh**.

**Copy table line** (or **Ctrl+C** on a row) copies the line, a whole list for a group row, or a new `+State:`
line for a clip no table uses. Choose **Layout** **entity.tbl** or **weapons.tbl** to match the table you paste
into. Clips are written as `.mvf`:

```
	+State:                 "stand"                 "af_female_stand.mvf"
```

To add the line, open your mod's copy of `entity.tbl` (or `weapons.tbl`) in the [Tables](#tables-tbl) module and
paste it into the class block. There, **Go to Definition** finds the class and **Compare with Stock** shows what you
changed. A clip no table names is never played: "as it stands this clip is never used". The panel is described
in full under [table usage panel](REFERENCE.md#table-usage-panel).

### Fix the problems Cairn reports

Cairn checks the open clip or mesh after every change against what the game does. Open `sample_figure_broken.rfa`
from the samples to see it.

1. Click the error or warning count in the status bar, or the **Problems** tab.
2. Each row says what is wrong, why it matters in game, and how to fix it. Click the grey location link to select
   that bone, jump to that time or focus that field.
3. Many rows have one-click fixes, such as **Hold the rotation with a key at the start and the end** or **Set the
   ramps to 2400 in, 2400 out**; each is one undo step. Some open a dialog: **Choose another preview mesh…**,
   **Conform to skeleton…**, **Locate the file…** for a missing texture, **Save as…** for a name problem.
4. The filter buttons show or hide errors, warnings and suggestions.

Errors mean the game will misbehave; warnings mean the file loads but probably not as intended; suggestions are
harmless tidy-ups. You can save a file with errors, but Cairn asks first. Every code is listed under
[problem codes](REFERENCE.md#clip-and-mesh-problem-codes).

### Get your work into the game

Cairn writes `.rfa`, `.v3c` and `.v3m` files and gives you table lines. Before you package them:

1. **Name each clip uniquely.** The game knows a clip by its file name alone, across the whole game. A clip that
   shares a stock clip's name either replaces it everywhere or is never loaded (RFA024). Give new clips new names
   unless replacing a stock clip is the point.
2. **Keep names to 59 characters**, including `.rfa`; longer names can crash the game (RFA014).
3. **Match the bone count.** A clip must have exactly the bones of every mesh it plays on (RFA002, RFA013).
4. **Add table lines.** The game only plays clips a table names. Copy them from
   [Table usage](#see-which-table-lines-play-a-clip) or after a batch retarget, and paste them in the
   [Tables](#tables-tbl) module. Remember the spellings: `.mvf` is `.rfa`, `.vcm` is `.v3c`, `.v3d` is `.v3m`.
5. **Clear the errors** in each file's Problems tab.
6. **Package the files** with your mod or level, for example in a `.vpp`; see [Making a mod](#making-a-mod). The game
   only loads clips and meshes from packfiles, not from loose files.

### Good to know

- **A clip fits one skeleton.** Bone count and order must match the mesh. To move a clip to another character,
  retarget it; for the same bones in another order, conform it.
- **Clip names are global** and at most 59 characters. Two clips with the same name cannot both be loaded.
- **Bone lengths come from the clip.** Every clip of a character should carry the same lengths, or the character
  stretches (RFA023). Starting new clips from the stand clip's pose avoids this.
- **Morph (vertex) animation** fits only the one mesh it was made for and plays on the most detailed LOD. Retarget,
  glTF export and conforming to another mesh drop it; strip it when a clip plays on several meshes.
- **Files from inside a `.vpp`** open as copies: Save asks where to write. To change a file inside a packfile, open
  the packfile and use **Open in Cairn** on the entry.
- **Saving** rules are under [saving clips and meshes](REFERENCE.md#saving-clips-and-meshes).
- **Settings** for this module are under **Tools › Settings… › Animations and meshes**: what library double-click
  does, the viewport display and the time unit ([settings](REFERENCE.md#animations-and-meshes-settings)).
- **Help**: **F1** in a clip or mesh tab opens the **RFA & V3C format reference** (every stored field and what the
  game does with it). **Help › Exporter and PS2 meshes** covers the converted formats, and **Help › Keyboard
  Shortcuts** lists every key ([full table](REFERENCE.md#animations-and-meshes-keyboard-shortcuts)).
- Keys such as **Space**, **E**, **W**, **K** and the arrows work in the area that has focus: click the viewport or
  timeline first. **Ctrl+Shift+P** plays or pauses from anywhere.

### Limitations

- Cairn is not a full animation suite: no curve editor (eases are per-key sliders), no onion skinning (one ghost
  clip at a time), no constraints, and IK only on two-bone arms and legs.
- No modelling or weight painting: meshes are built in another tool and imported through glTF.
- Morph (vertex) animation cannot be edited, retargeted or exported; it can only be kept or stripped. Converting
  version 8 to 7 can move a talking mouth by a few millimetres, and reversing a version 7 clip with morph data makes
  the morph run one step early.
- Reordering a mesh's bones and then undoing in the mesh tab (or undoing the conform in a clip tab) leaves the
  conformed clip and its preview out of step; the two tabs' histories are not linked.
- The mesh gizmos move one collision sphere or prop point at a time.
- **Shift+Left**/**Shift+Right** step ten frames only on the time bar.
- The Help, Reorder Bones, Texture Browser and clip tool windows do not remember their size.
- A glTF import started while another dialog is open is not queued.
- Red Faction for N-Gage characters have one walk loop each and no other animations; their collision shapes, helper
  points, lights, sprites and particles are not converted.

## Effects (VFX)

A `.vfx` file is one of the game's effects: an explosion, muzzle flash, glow, spark or debris, made of animated
meshes, particle systems, dummies, lights, spacewarps and their materials.

An effect tab shows the **outliner** (the object list) on the left, the **viewport** with its play controls in the
middle, and the **Effect**, **Object** and **Material** inspector tabs on the right (a **Keys** tab appears when keys
are selected, a **Vertices** tab in vertex mode). The **Timeline** and **Problems** are in the bottom pane, and the
**Effects** library is in the left pane.

**What you can do**

- Browse every stock effect, see which tables use it, and play it as a loop, once, or holding the last frame.
- Change materials, textures, opacity and glow over time.
- Move, rotate and scale objects and key them over time; retime objects.
- Add primitives (planes, facing quads, rings, spheres…), particle systems, lights and more, or start from a template.
- Edit the vertices of morph meshes frame by frame.
- Build effects from glTF files made in Blender or REDUX, and export them back.
- Find what the game would get wrong, with quick fixes.

### Open and inspect a stock effect

1. In the **Effects** library, type part of a name, a source packfile or a table into the filter. Each effect shows
   where it comes from, the tables that use it, its frame count, object count and format version. The library is
   empty until the game folder is set.
2. Double-click an effect to open it. An effect from a packfile opens read-only; **Save As** writes a copy.
3. Press play. Choose **Effect › Loop**, **Effect › One-shot** or **Effect › Hold last frame** to see how it plays for
   each kind of caller; the file itself does not say which the game uses. Drag the time bar to step through frames.
4. Click an object in the outliner or the viewport; the **Object** tab shows its values. The **Effect** tab shows the
   format version, end frame, length and what the effect contains.

You can also open the samples in `samples/vfx`: the templates and one effect per primitive.

### Change a material's opacity and texture

1. Select the material under **Materials** in the outliner (or a mesh that uses it) and open the **Material** tab.
2. To change the texture, type a name in **Texture 1** or press **…** beside it: the picker searches the game's
   packfiles and your folders, with a preview. Animated `.vbm` textures play in it.
3. The **Opacity** and **Self-illumination** tracks (and **Mix** for a two-texture material) are curves over time;
   type the value at the playhead in **At playhead**. Values run from 0 to 1.
4. Turn on **Additive** for glows and flashes that should brighten what is behind them.

### Retime an object

Timing is set per object, on the **Object** tab under **Timing**: **Frame rate**, **Start time** and **Frame count**.
**Lengthen by** chooses how new frames are filled: hold the last frame, loop from the start, or stretch the animation.
Move keys in the **Timeline**, or type exact times on the **Keys** tab. Then check **End frame** on the **Effect**
tab; the Problems tab warns when it no longer matches the longest object.

### Add a facing quad that glows

1. Choose **Effect › Add › Material**; on the **Material** tab pick its texture and turn on **Additive**.
2. Choose **Effect › Add › Primitive…** (also on the toolbar and the outliner's right-click menu) and pick the facing
   quad, choosing the new material in the dialog. A facing quad always turns to the camera, like a sprite.
3. Its size is **Width** and **Height** under **Facing (at the playhead)** on the **Object** tab, set per frame. Move
   the playhead and type a value at each frame you want to change, or drag the scale gizmo (**R**).
   **Apply size to all frames** copies the current size to every frame.
4. Play the effect. To change the material later, use **Material slots** on the **Object** tab.

### Start from a template

**Effect › New from template** offers **Additive flash**, **Scrolling beam**, **Ring shockwave** and **Particle
fountain**: small animated effects to build on. An empty effect comes from **File › New › Effect**.

### Build an effect from a glTF file

1. Model and animate in Blender (or another tool) and export glTF 2.0.
2. Choose **File › Import › Effect › glTF as effect…**, or open or drop the `.gltf` or `.glb` on the window. A file
   exported as an effect by Cairn or REDUX comes back exactly; any other glTF becomes new objects, with node animation
   sampled at 15 frames a second and morph targets as morph frames.
3. Check the Problems tab, then **Save As** a `.vfx`.

### Reuse geometry from a mesh or another effect

- **File › Import › Effect › Geometry from mesh (V3M/V3C)…** turns a static mesh's parts into effect meshes.
- **File › Import › Effect › Objects from another effect…** asks for a `.vfx`, then the objects to copy. Their
  materials come along.

### Edit the vertices of a morph frame

1. Select a mesh and press **Tab** (or **Effect › Vertex mode › Vertex mode**). The **Vertices** tab appears. A
   keyframed or static mesh becomes a morph mesh with **Make morph mesh** there.
2. Click vertices or drag a box around them. Move them with the gizmo or type positions on the **Vertices** tab.
3. **Shift+F** switches between editing the current frame and all frames. **Esc** leaves vertex mode.

Facing quads and rods cannot be edited this way: the game builds their corners from their size.

### Rotate or scale around a different point

Turn on **Pivot mode** (on the viewport bar or in the **Effect** menu) to move, rotate or scale the selected mesh's
pivot with the gizmo instead of the mesh. The pivot's values are also on the **Object** tab under **Pivot**.

### Fix effect problems

The **Problems** tab lists what the game would get wrong: a format version it cannot load, faces that would crash it,
missing textures, timing that does not add up, duplicate or empty names, unused materials and more. Double-click an
entry (or press **Enter**) to select what it is about. Where there is a quick fix, press **Fix** or pick it from the
entry's right-click menu; each fix is one undo step.

### Round-trip an effect through Blender or REDUX

1. Choose **File › Export › Effect as glTF…**. Save as `.gltf` (with a `.bin` beside it, the form REDUX reads) or as
   a single `.glb`.
2. Edit it in Blender, or keep working in REDUX.
3. Import the result as in [Build an effect from a glTF file](#build-an-effect-from-a-gltf-file).

### Edit an older effect

An effect in an older format version opens with a bar saying it can be viewed and saved unchanged. Press **Convert**
on the bar, or choose **Effect › Convert to current format**, to edit it. The conversion is one undo step.

### Convert Red Faction II effects

A Red Faction II effect (`.rfe`) opens read-only: open it from disk, or select it in a Red Faction II packfile group
to preview it and choose **Open in Cairn**. The right pane lists its textures (and the `.peg` pack each came from),
materials, meshes and emitters; the transport plays, scrubs and loops it. Meshes move exactly as in the game; the
particles are close, with the approximations listed at the bottom of the facts.

1. Choose **File › Convert to › Red Faction effect (.vfx)**, or **Convert…** on the banner (for a packfile entry,
   right-click › **Convert to**; for several, **Packfile › Convert effects…**).
2. Pick the folder and what happens to the textures: translated to Red Faction names (the default), or kept and
   written beside the effect as `.tga` from the `.peg` packs.
3. Read the report in the window. The converted effect opens in a tab, with the report in **Problems** as notes.

The source is never replaced: an output whose name is taken gets a free one (`name (2).vfx`). Into a packfile, only
the textures it does not hold yet are added (all of them with **Replace**). In **Convert effects…**, an effect that
cannot be converted is named in the summary and the others are still converted. Check converted particle effects in
the game; acceleration, launch cones and streaks have no exact Red Faction equivalent.

### Good to know (effects)

- Effects run at 15 frames a second. Each mesh appears at its start frame and disappears after its end frame.
- The parent of an object is for organising only: the game does not combine parent and child movement.
- The effect does not decide whether it loops: the game code that spawns it does. Explosions and impacts play once;
  glows and attached effects usually loop.
- **W**, **E** and **R** move, rotate and scale; **Q** hides the gizmo; **K** inserts a key. With **Auto-key** on, a
  gizmo drag on a keyframed mesh adds a key at the current frame.
- An effect only appears in the game if a table names it: open that table and add the line (see
  [Edit the game's tables safely](#edit-the-games-tables-safely)), then ship both in a packfile.
- **Help › Effects** has the format reference and what the preview shows exactly or approximately. Menus, inspectors
  and the format primer are in the [reference](REFERENCE.md#effect-format-primer).

### Limitations (effects)

- Editing needs the current format version; older files must be converted first, and are then saved in it.
- There is no whole-effect retime or frame-rate change: timing is set per object.
- Particles under a spacewarp, streak particles and blending are approximations; check them in the game (see
  [Effect preview accuracy](REFERENCE.md#effect-preview-accuracy)).
- Skins, cameras and PBR material values in a glTF file are not carried over.

## Packfiles (VPP)

A packfile (`.vpp`) is the archive Red Faction loads its levels, textures, sounds, meshes, animations, effects and
tables from: a flat list of files, its *entries*, with no folders inside.

A packfile tab shows the **file list** with a toolbar on the left, and on the right the **preview** of the selected
entry above its **details**. The left pane has the **File types** panel and the **Packfiles** browser. Even the
largest packfile opens at once. Every change (add, replace, rename, remove, reorder) waits as a pending change you can
undo until you save.

![A packfile open in Cairn, with a character mesh previewed](packfiles.png)

**What you can do**

- Browse every packfile of the game, its `user_maps` and mods, and find files in them by name or type.
- Preview images, sounds, meshes, clips, effects, animated textures, fonts, tables, levels and text without
  extracting.
- Read a level's details, including every file it needs and whether it can be found.
- Open Red Faction II's packfile groups read-only, to preview, extract and convert what they hold.
- Open Alpine Faction's cache packs and Red Faction for N-Gage's archive read-only.
- Extract files, or edit them in another program or in Cairn and put them back.
- Add, rename, replace and remove entries, and build new packfiles for your mods.
- Convert images to DDS.
- Convert the PlayStation 2 version's textures, meshes and sounds for the PC game.
- Save safely, even over the packfile you are editing.

### Open a packfile and find files in it

1. Open a `.vpp` from the **Packfiles** browser in the left pane (double-click it; see
   [The start page and the Packfiles browser](#the-start-page-and-the-packfiles-browser)), with **File › Open…**
   (**Ctrl+O**), by dropping it on the window, or by double-clicking it in Explorer once `.vpp` is associated.
2. Type part of a name in the filter box above the list. Wildcards work: `*.tga` shows every Targa image,
   `lev??.rfl` matches `lev01.rfl`. **Esc** clears the box.
3. To jump instead of filter, click in the list and type the first letters of a name: the first entry that starts
   with them is selected. Pause briefly to start a new search.
4. To see only some kinds of file, tick them in the **File types** panel (or **All types** next to the filter). Types
   are grouped (**Images**, **Sounds**, **Meshes**, **Animations**, **Effects**, **Levels**, **Tables**…), each with
   its count; **Show all types** clears the choice.
5. Click a column header (**Name**, **Type**, **Size**, **State**, **Info**) to sort by it; click again to reverse.
   This only sorts the view, not the packfile.

The **Info** column gives one line about each file, read from its contents: an image's size and format, a sound's
rate and length, a mesh's triangle count, a level's name, author and save date. It fills in a moment after the
packfile opens. The status bar shows the entry count, the size when saved, pending changes and problems.

### Preview what is inside

Click an entry: the preview shows it and the details below describe it. Select several to see their count, total
size and a bar per type.

- **Images** (`.tga`, `.dds`, `.png`, `.jpg`, `.vbm`, `.pcx`) on a checkerboard. **Fit**, **100%** and the mouse wheel zoom;
  **Alpha** shows the alpha channel alone. A `.dds` with mipmaps has a mip level box; an animated `.vbm` plays.
- **Sounds** (`.wav`, `.ogg`, `.aif`, `.mp3`, the PS2 `.vse` and `.vmu`, and `.xm` music): **Play**, **Stop**, a
  position slider and a waveform you can click. Turn on **Autoplay sounds** (the speaker button on the main toolbar)
  to play each sound as soon as you select it; it stays on until you turn it off.
- **Meshes, clips, effects and animated textures** play in a 3D or animated preview. A clip plays on a character mesh
  with the same number of bones.
- **Tables** show highlighted and foldable, **fonts** show their characters, **text** shows numbered lines with
  **Find** (**Ctrl+F**) and **Copy**. Text that is not UTF-8 is read as Windows-1252, so accented letters show
  correctly.
- **Levels and group files** (`.rfl`, `.rfg`) show in 3D, with the level's textures from the same packfile; object
  markers start hidden in this small view (see [Look around a level](#look-around-a-level)).
- **Other types** show their first bytes in hex.

**Open in Cairn** above the preview opens the entry in a tab of its own, for every type Cairn edits.

Previews look for the files they need **inside the same packfile first**: a mesh takes its textures from the
packfile's images, an animated texture its frames, a clip its character. Only what the packfile lacks is looked up in
your search folders and the game. So a level's custom textures show at once, pending changes included.

Entries larger than 48 MB wait for **Preview anyway**.

### Read a level's details

Select a level (`.rfl`): the preview shows it in 3D and the details pane describes it. The details are grouped:

- **Level**: name, author, when it was last saved, which games load it, single or multiplayer.
- **Properties**: ambient light, fog, the geomod texture and hardness.
- **Statistics**: rooms, faces, lights, respawn points, and which entity, item, clutter and event classes the level
  uses, and how often.
- **Alpine Faction**: the level's Alpine settings, when it has them.
- **References**: every texture, mesh, clip, effect, sound and music file the level names, and where Cairn found it:
  **in this packfile**, **in the game data**, or **missing**. Missing files are listed first and highlighted; the
  game would not find them either unless another packfile brings them.
- **Preloads**, **Notes** and **Sections**: the editor's preload lists, anything unusual, the file's sections.

Long groups start collapsed; click a heading to open it. **Copy all** copies every row as text. **Open in Cairn**
opens the level in a tab of its own, with more facts and the full 3D view (see
[Levels and groups](#levels-and-groups-rfl-rfg)).

### Extract files

- **To a folder**: select entries and choose **Packfile › Extract selected…** (**Ctrl+E**), or right-click ›
  **Extract to…**. **Packfile › Extract all…** writes every entry.
- **Next to the packfile**: right-click › **Extract here**.
- **By dragging** the selection into Explorer, or **Ctrl+C** and then paste in Explorer.
- **As PNG**: **Packfile › Extract as PNG…** writes the selected images (and every texture of selected `.peg` packs)
  as PNG files.

When files of the same name exist, Cairn asks once: **Overwrite**, **Skip existing** or **Cancel**. Progress shows in
the status bar, where you can cancel.

### Edit a file and put it back

1. Double-click an entry (or press **Enter**) to open it in the program Windows uses for its type, or right-click ›
   **Open with…** to choose. Cairn gives the program a *work copy*; the packfile is not touched.
2. Edit and save in that program.
3. A bar appears above the list: "A work copy was changed outside the packfile". Press **Update packfile** to put the
   changes in as one undo step, or **Ignore**.
4. Save the packfile.

For types Cairn edits itself (animated textures, clips, meshes, effects, tables, fonts, bitmaps), right-click ›
**Open in Cairn** (or **Open in Cairn** above the preview) opens the work copy in a tab. Save the tab (**Ctrl+S**) and
the same bar offers **Update packfile**. Work copies are deleted when the packfile closes.

### Add files and folders

- **Packfile › Add files…**, the toolbar's **Add files…**, or the **+** on the main toolbar.
- **Packfile › Add folder…**: every file in a folder and its sub-folders (only the names are kept).
- **Drag and drop** files or folders from Explorer onto the tab.

Added entries show **added** in the **State** column and are read from your files when you save. When an added
file's name is already in the packfile (ignoring case, as the game does), Cairn asks: **Replace**, **Keep both**
(under a free name such as `name (2).tga`) or **Skip**, with answers for all clashes at once. A renamed copy is a
different file to the game: nothing uses `name (2).tga` unless you point something at it.

### Rename, replace and remove entries

- **Rename**: select an entry and press **F2**, type the name, press **Enter**. Names the game cannot use are refused,
  with the reason in the status bar.
- **Replace**: right-click › **Replace…** and pick a file; its data goes in under the entry's name.
- **Remove**: select entries and press **Del**.

Every change is an undo step and shows in the **State** column (**added**, **replaced**, **renamed**) until you save.
**Packfile › Sort by** reorders the entries inside the packfile, if you like them tidy; the game does not care.

### Convert images to DDS

Alpine Faction loads `name.dds` wherever `name.tga` is asked for, so you can turn a packfile's textures into DDS
files (smaller, with mipmaps) without changing any level, mesh or table.

1. Select the `.tga`, `.png`, `.jpg` or `.pcx` entries (or none, to convert every such image) and choose
   **Packfile › Convert images to DDS…** (**Ctrl+Shift+D**, or right-click › **Convert to DDS…**).
2. Pick the **Format**: **Auto** chooses DXT1 for opaque images, DXT1 with 1-bit alpha or DXT5 from each image's
   transparency. Set **Mipmaps**, the filter, the quality and whether sides are resized to a power of two.
3. Choose the output: **Replace the originals in the packfile**, **Keep the originals too**, or **Write to a folder**.
   The before-and-after preview and the size summary show what you get.
4. **Convert**. The change is one undo step; save the packfile to keep it.

The options are listed in the [reference](REFERENCE.md#dds-conversion-options).

### Create a new packfile

1. Choose **File › New › Packfile…**. An empty packfile opens.
2. Add files and folders.
3. Save (**Ctrl+S**) and pick a name and folder. Keep the file name to 31 characters including `.vpp`, or the game
   does not load it.

Where to put it is in [Release a mod in a packfile](#release-a-mod-in-a-packfile).

### Save a packfile safely

**Save** and **Save As…** first check the packfile: errors (a name the game cannot use, two entries whose names differ
only in case, an added file that changed on disk) stop the save with a list of what to fix; warnings do not. Cairn
then writes the new packfile to a temporary file, checks it, and only then swaps it in. Until then the original is
untouched, which is why you can save over the packfile you are editing. A cancelled or failed save leaves the file as
it was.

The status bar shows the progress; click it to cancel. To keep the previous version as `name.vpp.bak`, tick **Keep a
.bak copy when saving over a packfile** in **Tools › Settings… › Packfiles**. After a save, the undo history starts
again.

### Convert the PS2 version's textures for the PC game

The PlayStation 2 version's packfiles keep their textures in PEG texture packs (`.peg`), which the PC game cannot
load. Cairn turns them into `.tga` files (and `.atx` animated textures) that it can.

1. Open the PS2 `.vpp`. A bar above the list says it is from the PS2 version and what can be converted.
2. Select a `.peg` entry. The preview lists its textures (size, format, frames) and shows the selected one; the
   **Info** column says what each pack holds. Select several to convert them together (right-click › **Select all of
   this type** selects them all).
3. Right-click and choose **Convert to .tga…** (or **Packfile › Convert to .tga…**). The dialog lists every texture
   with a tick, its kind, what it **Becomes** and a **Note** when the packfile already has that name. **Tick all**,
   **Tick none** and **Only MPEG-2 backgrounds** change the ticks. Below the list:
   - **Treat black as transparent (MPEG-2 backgrounds)**, with **Threshold** and **Soft edge**: gives the full-screen
     backgrounds transparency the way the PS2 could;
   - **Keep the .peg entries in the packfile**: off replaces each `.peg` with its files; on adds them after it.
4. **Convert**. The textures go where the `.peg` was, as one undo step. A notice says how many were converted and what
   was left out.
5. **Save As** a new packfile; the PC game can now use its textures.

What the textures become:

- A single texture becomes `name.tga`, 32-bit with alpha. The game takes a `.tga` where a `.vbm` was asked for, so
  nothing needs renaming.
- An animated texture becomes its frames (`name_00.tga`…) plus `name.atx` listing them. The game takes the `.atx`
  first, so levels and meshes need no change. The frame rate comes from the PC game's own `.vbm` of that name, or
  15 frames a second; change `frame_time` in the `.atx` if needed.
- **MPEG-2 backgrounds** (menu pictures, Extras pages, multiplayer previews, HUD portraits) are decoded into 24-bit
  `.tga` files, or 32-bit with **Treat black as transparent**. The main menu's spinning planet becomes 150 frames and an
  `.atx` that plays them.
- When two packs (or the packfile itself) hold different textures of one name, Cairn keeps the larger one, and the
  summary says which it kept.

The exact rules are in the [reference](REFERENCE.md#peg-conversion-rules). PS2 meshes and sounds convert with
**Convert meshes and animations…** and **Convert sounds…** (see [Convert the PlayStation 2 version](#convert-the-playstation-2-version)).

### Open a PEG texture pack on its own

Open a `.peg` with **File › Open…**, or with **Open in Cairn** on a `.peg` entry. It opens as a packfile tab listing
the `.tga` files its textures become, under a bar that says what is not converted. The `.peg` is only read: **Save**
writes a new PC `.vpp`. Before saving you can preview, extract (the `.tga` files), **Extract as PNG…**, rename or
remove entries as in any packfile.

### Open a Red Faction II packfile group

Red Faction II for PC keeps its files in packfile groups: a `<name>.toc_group` file in the game's `pc_media` folder
lists the files of the group. A *packed* group keeps their data in one `<name>.packfile` (in the group's own folder);
a *loose* group lists files that sit in folders of the install.

1. Choose **File › Open…** and pick the `.toc_group`. Cairn finds the `.packfile` in the group's folder, beside the
   `.toc_group`, or where the group says below the install, and refuses a file it cannot make sense of with the
   reason.
2. The group opens as a packfile tab under a bar that says what it is. With nothing selected, the details pane
   describes the group: packed or loose, its files and where the data is.
3. Filter, sort, preview and read the details as in any packfile. The **Type** column uses Red Faction II's names
   (**RF2 texture pack**, **RF2 level**, **RF2 static mesh**, **RF2 animation** and so on). Levels and meshes preview
   with their textures from the group's `.peg` packs, and animations play on a character of the group.
4. **Extract** works as usual. **Open in Cairn** opens levels, meshes, animations, texture packs, tables and sounds in
   tabs, and **Convert to** on an entry writes into a folder.

A group is read only: nothing can be added, removed, renamed or saved, and the commands that would do so are hidden
or off. The types Cairn does not read (effects, cutscene scripts, videos) can only be extracted. The problems list notes listed files that are missing
on disk or differ in size, names listed twice in different case, and empty files. What to do with the files is in
[Use Red Faction II content](#use-red-faction-ii-content).

### Look inside an Alpine Faction cache pack

Alpine Faction keeps data it fetched or built in cache packs (`.cache`) in the game's `alpine_cache` folder. The map
browser's level previews, for example, are in `map_thumbs.cache`: one JPEG per level, named after the level.

1. Choose **File › Open…** and pick the `.cache`. A `.cache` file from another program is refused with the reason.
2. The pack opens as a packfile tab under a bar that says what it is. With nothing selected, the details pane describes
   the pack: its entry count, sizes and write ID.
3. An entry whose data does not match its name is listed with the data's type added: the thumbnail stored as
   `dm01.rfl` is listed as `dm01.rfl.jpg`, so it previews as an image and extracts as a `.jpg`. The details show the
   name as stored, the entry's tag and its CRC. An entry whose data does not match its CRC is corrupt (the game does
   not use it) and gets a warning.
4. **Extract** works as usual.

A cache pack is read only: nothing can be added, removed, renamed or saved. The game rewrites the pack whole whenever
it saves it; if that happens while the tab is open, previews and extraction refuse with a message until the pack is
reloaded.

### Open the Red Faction for N-Gage archive

Red Faction for N-Gage keeps every asset in one X-Forge archive, `redfaction.cfl`, in the game's `system\apps\6r09`
folder: its levels, models and characters (`.xff`), textures (`.pcx`, `.tga`), sounds (`.wav`), music (`.xm`),
particle systems (`.pr3`) and text (`.txt`).

1. Choose **File › Open…** and pick the `.cfl`. A file that is not a CFL3 archive, or is damaged, is refused with the
   reason. An archive inside another file cannot be opened: extract it first.
2. The archive opens as a packfile tab under a bar that says what it is. With nothing selected, the details pane
   describes it: its entry count, how many are stored and how many zlib-compressed, its sizes and the names it lists
   twice.
3. Filter, sort, preview and read the details as in any packfile. For each entry the details add its
   **Compression** (stored or zlib), **Packed size**, **Unpacked size** and **Offset**. Levels, models and characters
   preview in 3D with their textures from the archive, characters walking; text previews show the accented
   dialogue correctly.
4. **Extract**, dragging out and **Ctrl+C** work as usual. **Open in Cairn** opens levels, models, characters,
   sounds and music in tabs, and **Convert to** on an entry, **Convert meshes and animations…**,
   **Convert sounds…** and **Convert levels…** write into a folder. A file opened from the archive finds its
   textures in it.

The archive is read only: nothing can be added, removed, renamed or saved. The details of a `.pr3` particle system
show its known fields (each marked "likely" where the meaning is inferred), its frame textures and, folded, every
other field raw under **Unknown fields**; it has no preview beyond hex and converts to nothing. A scene (`.xff`) lists
its kind, geometry, animation, textures, markers and the scenes it places, each checked against the archive.

The Red Faction packfile checks do not apply. The problems list notes entries Cairn cannot read (a compression it
does not know, or data that does not unpack to its listed size: these cannot be previewed, opened, converted or
extracted), names listed twice and empty entries. The stock archive lists nine names twice; three of them hold
different data, and which copy the game reads is not known. Cairn uses the first when it looks a name up (textures);
**Open in Cairn** and **Open with** on a row open that row's own copy. An archive that lists far more data than its
size can hold (damaged, or made to exhaust memory) opens without checking every entry: the problems list says how many
were not checked, and each is unpacked only when you open it. What to do with the files is in
[Use Red Faction for N-Gage content](#use-red-faction-for-n-gage-content).

### Good to know (packfiles)

- The game finds files by name, ignoring case; when two loaded packfiles hold the same name, which one wins depends
  on where they are (see [How the game finds your files](#how-the-game-finds-your-files)).
- Entry names can be up to 59 characters, but textures, sounds and fonts are cut off by the game after 31. The
  **File types** panel shows a **Names longer than 31 characters** filter while any entry has one.
- Click the problem count in the status bar for the problems; double-click one to select its entry. Each says what is
  wrong and what to do. The codes are in the [reference](REFERENCE.md#packfile-problem-codes).
- **Tools › Settings… › Packfiles**: a `.bak` copy when saving over a packfile, asking before removing entries, the
  folder for work copies, and the PS2 background settings (decoding MPEG-2 backgrounds, black as transparent).
- When the packfile changes on disk, a bar offers **Reload** or **Keep mine**; saving waits until you reload.
- **Help › Packfiles** (**F1**) summarises the format and the game's limits; the
  [reference](REFERENCE.md#packfile-limits) has them in full, with every column, Info line and menu.

### Limitations (packfiles)

- The undo history starts again after each save.
- Legacy motion files (`.mvf`) and Photoshop files show as hex.
- Red Faction II packfile groups are read only, and new ones cannot be made. Packfile groups are not listed in the
  **Packfiles** browser; open them with **File › Open…**.
- Red Faction for N-Gage's `.cfl` archive is read only, and Cairn never writes one. Its `.pr3` particle systems are
  only described: too few of their fields are understood to make a Red Faction effect.
- A packfile inside a packfile cannot be opened directly: extract it first.
- PS2 levels cannot be converted. MPEG-2 backgrounds have no transparency of their own, and the main menu
  animation's speed is a guess. A `.peg` opened on its own converts every texture with the current settings.
- Crash recovery keeps your list of changes and the paths of added files, not their data.

## Tables (TBL)

Tables (`.tbl`) are the text files that tell Red Faction what its weapons, characters, items, sounds, effects, HUD
and more are. A table tab is a text editor that knows how the game reads each one.

Around a table tab: the **Outline** of its sections and entries on the left, the editor in the middle, the
**Reference preview** of the file or name at the caret on the right, and the **Problems**, **Usages** and **Compare**
panels in the bottom pane. The **Table** menu appears with a table in front. What you see in the editor is exactly
what is saved.

![A table open in Cairn, with a texture it names previewed on the right](tables.png)

**What you can do**

- Edit any of the game's tables, Alpine Faction's tables and a level's text, with live checks as you type.
- Fix most problems with one click.
- Complete field names, values, file names and names from other tables.
- Preview the textures, meshes, sounds and effects a table names, and see where each was found.
- Jump to where a name is defined, and find every place a name or file is used.
- Compare your modded table with the stock one.
- Save without changing the encoding or line endings the game needs.

### Open a table

- **From disk**: **File › Open…** (**Ctrl+O**), drop it on the window, or double-click it once `.tbl` is associated.
  `samples/tbl` has a small `weapons.tbl` to try.
- **From a packfile**: open the `.vpp` (the stock tables are in `tables.vpp`) and click the table: the preview shows
  it read-only. **Open in Cairn** opens it in a table tab (see
  [Edit a file and put it back](#edit-a-file-and-put-it-back)).
- **From another table**: **Go to Definition** opens the game's own table at the right entry. A table from inside a
  packfile is read-only in place: **Save** asks where to write a copy.
- **A new table**: **File › New › Table**.

Cairn knows the stock tables, a level's `<level>_text.tbl` and Alpine Faction's own tables (see the
[list](REFERENCE.md#tables-cairn-knows)). A table with any other name opens too; the status bar then says **Unknown
table** and only its syntax is checked.

### Find your way around a table

- **Highlighting.** Comments are italic, section headers (`#Primary Weapons`) bold; field names, strings, numbers and
  keywords each have a colour. **File names** are underlined and **names from other tables** have a dotted
  underline: click either to preview it. **Problems** have a wavy underline; point at one to read it.
- **Folding.** Every section, entry and `/* */` comment has a fold box in the margin.
- **Outline.** The left pane lists sections (with their entry counts) and entries, marks entries with errors or
  warnings, and highlights the one at the caret. Click an entry to jump to it, or type in **Filter entries**.
- **Go to an entry.** **Table › Go to Entry…** (**Ctrl+Shift+O**): type part of a name and press **Enter**. **Ctrl+G**
  goes to a line.
- **Find and replace.** **Ctrl+F** and **Ctrl+H**; **Replace all** is one undo step.

### Fix problems with quick fixes

Cairn checks the table each time you pause typing. The **Problems** panel lists every problem with its line and
message; the status bar counts errors and warnings. Click a problem to go to it, or press **F8** / **Shift+F8** for the
next or previous one.

Many problems have a quick fix: a button on the problem's row, the light bulb in the editor, or **Edit › Quick
Fixes…** (**Ctrl+.**). Each fix is one undo step. For example:

- a misspelt field: **Change to $Fire Wait:**;
- a required field missing: **Insert $Damage Type:**;
- a section without its end: **Add #End**; a string without its closing quote: **Add the closing quote**;
- a field the game does not read in this place: **Remove $Weapon Icon:**;
- `//` comments in a file with Unix line endings: **Convert line endings to CRLF**;
- a UTF-8 byte-order mark: **Save without byte-order mark**.

**Errors** are what stops the game while it loads the table; **warnings** are likely mistakes it puts up with (a value
out of range, a file or name it cannot find); **information** is worth knowing. When the game's own copy of the table
has the same missing file or name, it is only information. **Tools › Settings… › Tables** chooses which kinds are
reported.

### Use completion and hover

- **Completion** (**Ctrl+Space**) lists what may be written at the caret: the fields the game reads at this point, in
  its order; a field's accepted values; file names of the right kind from the game and your folders; and names from
  other tables. It also opens by itself after `$` or `+` at the start of a line and after a field's colon. **Enter**
  or **Tab** inserts, **Esc** closes.
- **Hover** a field name to read what it does, its type and range, and for a field Alpine Faction added, the first
  version that reads it ("Alpine Faction 1.1+"). Hover a file name to see which file it finds, and a name from
  another table to see where it is defined.

### Preview a file the table names

Click a file name in the table, or move the caret onto it: the **Reference preview** on the right shows it (images,
sounds, meshes, clips, effects, animated textures) and, below, where Cairn found it and which tables use it. Files
are found the way the game finds them, so a `.tga` that exists only as `.dds` and a clip written `.mvf` are found, and
the details say so. A name that cannot be found says where Cairn looked.

A name from another table (an ammo type, a sound, a vclip) shows the entry that defines it, with its table and line.
**Go to definition** and **Open in Cairn** at the top of the pane open it.

### Go to definition and find usages

Cairn indexes every table in the game, your search folders and your open tabs, and keeps the index up to date as you
type.

- **Go to definition**: put the caret on a name from another table and press **F12** (**Table › Go to Definition**),
  or **Ctrl+click** it. The defining table opens at the entry (a game table opens read-only). On a file name, it opens
  the file when Cairn edits that type.
- **Find usages**: put the caret on an entry's name, a name from another table or a file name and press **Shift+F12**
  (**Table › Find Usages**). The **Usages** panel lists every use: table, entry, line, field and text. Click a row to
  go there.

### Compare a modded table with the stock one

With your table in front, choose **Table › Compare with Stock**. Cairn finds the game's own table of that name and
lists, in the **Compare** panel, every entry that was **added**, **removed** or **changed**, with each changed field
and its **Stock** and **This table** values. Click a row to go to it; a changed field also shows the stock lines.
Untick **Only changes** to list unchanged entries too. The comparison follows your edits; **Compare again** looks for
the stock table afresh, for example after you change the game folder.

### Save a table safely

**Save** (**Ctrl+S**) writes the text exactly as it is, in the file's own encoding and line endings; the status bar
shows both (for example **ANSI (Windows-1252)** and **CRLF**).

- If you type characters the encoding cannot hold, Save offers **Save as UTF-8**; such characters may look wrong in
  the game.
- If the table has errors, Save asks first: the game would stop on them.
- A table from a packfile or the game data is never written back there: Save asks where to write a copy.

For which tables the game accepts from a level, a client mod or a full mod, see
[Edit the game's tables safely](#edit-the-games-tables-safely).

### Good to know (tables)

The game reads tables strictly. The rules that catch people most:

- **Order matters.** Fields are read in a fixed order, each only in its place. A misplaced, misspelt or unknown field
  stops the game with "Expected … but found …". Every space in a field name counts.
- **Keep Windows line endings (CRLF) and no byte-order mark.** With Unix line endings a `//` comment swallows the rest
  of the file; a byte-order mark stops the game at the first line.
- **Strings** are in double quotes, on one line. **Numbers** are plain decimals (`-1`, `0.5`), no `1e3` or `+1`.
  Booleans are `true` or `false`.
- **Lists and flags** go in brackets, with quoted items separated by spaces: `("alt_fire" "underwater")`.
- **One file wins whole.** A modded `weapons.tbl` replaces the stock one entirely; there is no merging.

The complete rules, including Alpine Faction's line-based tables, are in the
[reference](REFERENCE.md#how-the-game-reads-tables). **Help › Tables › Table syntax** (**F1**) has a summary.

### Limitations (tables)

- The language columns of `<level>_text.tbl` are not checked value by value.
- Tables Cairn has no description of (an unknown name, Dash Faction's `dashoptions.tbl`) get syntax checks only.
- Compare with Stock looks only in the game folder's packfiles, and compares entries and values, not comments or
  formatting.
- The index of tables is built after Cairn has read the game data; until then, go to definition and find usages may
  miss tables (the status bar says so).

## Fonts (VF)

Fonts (`.vf`) are Red Faction's bitmap fonts: one small picture (a *glyph*) per character, all of the same height.

The game's fonts are in `ui.vpp`: `bigfont.vf` and `smallfont.vf` (large HUD numbers and older text) and
`rfpc-large.vf`, `rfpc-medium.vf` and `rfpc-small.vf` (menus, HUD and scoreboard). A font tab shows every glyph in a
grid, a line of sample text drawn the way the game draws it, and the selected glyph's details in the inspector on the
right. The **Problems** panel is in the bottom pane; the **Font** menu appears with a font in front.

**What you can do**

- See exactly how any text will look and measure in the game.
- Change a glyph's width and spacing, and the font's height and default spacing.
- Paint a glyph's pixels, or replace a glyph with a picture from a file or the clipboard.
- Add, change and remove kerning pairs.
- Add or remove characters, and change the pixel format.
- Edit the whole font in any image editor through an image sheet.
- Catch what would make the game refuse the font ("Font too big!") before you ship it.

### Open a font

- **From disk**: **File › Open…** (**Ctrl+O**), drop it on the window, or double-click it once `.vf` is associated.
- **From a packfile**: open `ui.vpp` (or a mod's packfile) and click a `.vf` entry: the preview shows the sample text
  and every character. **Open in Cairn** opens it in a font tab.

### See how text will look in the game

1. Type in the **Sample** box under the glyph grid. The text is drawn with the font's own spacing and kerning, at the
   **Zoom** you pick (1× to 8×, pixels stay sharp).
2. The line under the sample gives the size the game measures for the text, and lists the characters the font does
   not have: the game leaves a gap for each.
3. **All characters** shows every character of the font instead of the sample.

**Backdrop** draws the glyphs on dark (the stock fonts are white), a checkerboard or light.

### Inspect a glyph

Click a glyph in the grid, or move with the arrow keys (**Home** and **End** jump to the first and last). The
inspector shows it enlarged with its **Character**, **Code**, **Width** (its pixels), **Spacing** (how far the pen
moves after it), its kerning pairs, and any problems that concern it. Hover a glyph in the grid for its width and
spacing.

### Edit a font and save it

1. Open the font. To change a stock font, open it from `ui.vpp`, then **File › Save As…** a copy for your mod; never
   change the game's own `ui.vpp`. A font opened from a mod's packfile with **Open in Cairn** is a work copy: saving
   the tab offers **Update packfile** (see [Edit a file and put it back](#edit-a-file-and-put-it-back)).
2. Edit as in the sections below. Every edit is one undo step (**Ctrl+Z**, **Ctrl+Y**), and the checks run again.
3. Save (**Ctrl+S**). When the font has errors, Cairn asks once first.
4. Ship the font in your mod's packfile under the stock name it replaces (see
   [Release a mod in a packfile](#release-a-mod-in-a-packfile)).

### Change a glyph's width and spacing

Select the glyph. In the inspector, **Width**, **Spacing** and **User data** are number boxes: type a value and press
**Enter**, or use the arrows or the mouse wheel. A narrower width cuts columns off the right of the glyph; a wider one
adds clear columns. Under **Font**, **Height** (rows added or cut at the bottom) and **Default spacing** (the gap for
missing characters) work the same way.

### Paint a glyph's pixels

The enlarged glyph at the top of the inspector is a small pixel editor. The left button paints the value in the box
next to **Pencil** and **Eraser**: coverage 0 to 14 for a monochrome font, a palette colour for an indexed one (click
the palette to pick), or four hex digits (`FFFF`) for an RGBA 4444 font. The right button, or the left with **Eraser**,
clears. One stroke is one undo step.

### Replace a glyph with a picture

1. Select the glyph and choose **Font › Replace Glyph from Image…** (**Ctrl+R**, or **Replace Glyph…** on the
   toolbar), or copy a picture in another program and choose **Font › Paste Glyph Image** (**Ctrl+Shift+V**).
2. The window shows the picture and the glyph it becomes:
   - **Height**: scale the picture to the font height, or keep its size (top- or bottom-aligned).
   - **Width**: the picture's, or the glyph's present width.
   - **Coverage from**: the picture's transparency, its brightness (light on dark) or its darkness (dark on light);
     **Automatic** picks transparency when the picture has any.
   - **Threshold**: 0 keeps soft edges; higher values make each pixel solid or clear.
   - **Move the spacing with the width** keeps the gap after the glyph.
3. **Replace**. A colour font takes the nearest colours it can hold.

### Edit kerning

A kerning pair moves one character closer to (or further from) a particular character before it. The inspector's
**Kerning** list shows every pair the selected character takes part in, with its offset (type or spin it; 0 removes
it) and **Remove**. To add one, choose **followed by** (this character first) or **after** (the other one first), type
the other character (or `#` and its code, `#65`) and an offset, and press **Add pair**. Cairn keeps the pairs in the
order the game needs.

The game never applies a pair that involves glyph number 128 or later (character 160 and above in a font that starts
at space); the list and the Problems panel say so.

### Add or remove characters, change the height or the format

- **Font › Add or Remove Characters…**: the first and last character, and the width of new blank glyphs. Removed
  characters lose their kerning pairs.
- **Font › Change Height…**: the new height, and whether rows are added or cut at the bottom or the top.
- **Font › Pixel Format**: 4-bit monochrome, 8-bit indexed or RGBA 4444. Monochrome to a colour format looks the same
  in the game; a colour font to monochrome keeps only the transparency.

After each, the inspector's **Texture** row and the Problems panel show whether the font still fits the game's font
texture.

### Edit the whole font in an image editor

1. **Font › Export Image Sheet…** (**Ctrl+Shift+E**, also under **File › Export**). Choose **Extra cell width** (room
   to widen glyphs), whether a **Guide colour** marks the space around the glyphs, and for monochrome fonts grey on
   black or white on transparent. Save the `.png`; a `.json` file of the same name is written beside it with each
   glyph's metrics and the kerning.
2. Edit the PNG in any image editor, keeping its size. Paint inside each glyph's cell; to widen a glyph, paint into
   the guide colour to its right and raise its `width` in the `.json`.
3. **Font › Import Image Sheet…** (**Ctrl+Shift+I**, also under **File › Import**) and pick the `.png` or `.json`. The
   import is one undo step; a sheet you did not change changes nothing.

### Good to know (fonts)

- **"Font too big"**: the game builds a texture of at most 256 × 256 pixels from the glyphs and refuses a font whose
  glyphs do not fit. The inspector's **Texture** row shows how full it is.
- The game spaces text by each glyph's **spacing**, not its width, plus any kerning pair. A character the font lacks
  moves the pen by the default spacing and draws nothing.
- The game shows fonts with 4 bits per colour channel; Cairn shows the colours as the game will.
- Characters are named by the Windows-1252 code page, as the game reads text.
- Double-click a problem (or press **Enter**) to select its character. The codes, pixel formats and the image sheet
  layout are in the [reference](REFERENCE.md#font-problem-codes).

### Limitations (fonts)

- The pixel editor has a pencil and an eraser only; use an image sheet for bigger changes.
- Image sheets need the `.json` Cairn wrote; sheets from other font tools are not read.
- A font made for another code page (a Russian translation, for example) shows its glyphs under Western character
  names.
- Cairn does not make fonts from TrueType fonts. Alpine Faction can use a TrueType font directly where a font is asked
  for by name (`name.ttf:size`); the stock interface still asks for `.vf` files.

## Volition bitmaps (VBM)

A Volition bitmap (`.vbm`) is Red Faction's own image format: one or more frames of 16-bit pixels with optional mip
levels, and a frame rate when it is animated. Interface panels, animated level textures and many effect textures are
VBMs.

A bitmap tab shows the animation large in the middle, the bitmap's facts and actions on the right, and a strip of
every frame along the bottom. The **Problems** panel is in the bottom pane; the **Bitmap** menu and the **Convert to
ATX…** and **Export Frames…** buttons appear with a bitmap in front.

**What you can do**

- Play an animated bitmap, step through its frames, zoom, and check its alpha and mip levels.
- Change the frame rate.
- Replace frames with images, add, remove, duplicate and reorder frames, also by drag and drop or copy and paste.
- Change the pixel format and the number of mip levels.
- Make a new bitmap from a set of images.
- Export frames as TGA or PNG images.
- Convert a bitmap to an animated texture (`.atx`).

### Open a bitmap

- **From disk**: **File › Open…** (**Ctrl+O**), drop it on the window, or double-click it once `.vbm` is associated.
- **From a packfile**: open the packfile (for example `maps2.vpp` or `ui.vpp`) and click a `.vbm`: the preview plays
  it. **Open in Cairn** opens it in a bitmap tab; saving the tab offers to update the packfile (see
  [Edit a file and put it back](#edit-a-file-and-put-it-back)).

An animated bitmap starts playing, and pauses while another tab is in front.

### Look at the frames

1. **Play** / **Pause** (**Space**) plays at the bitmap's frame rate. **|<**, **<**, **>** and **>|** (or **comma**
   and **period**) step through the frames.
2. Click a frame in the strip to show it; **Ctrl**+click and **Shift**+click select several. The frame on show has an
   accent outline, so you can see where the animation is while other frames stay selected.
3. **Fit** and **100%** set the zoom; the mouse wheel and **+** / **−** zoom in and out. **Smooth** blends a zoomed
   bitmap, **Pixels** shows each pixel as a sharp square. Until you pick one, Cairn uses pixels above 100% and smooth
   at 100% and below.
4. **Alpha** shows the transparency as grey (white is opaque); **Checkerboard** turns the pattern behind clear pixels
   on or off.
5. For a bitmap with mipmaps, the mip box shows a smaller level at full size, so you can see how much detail a
   distant surface keeps.

### Change the frame rate

Type the new rate in **Frame rate** on the right and press **Enter** (or use its arrows or the mouse wheel). Playback
follows at once.

### Replace a frame with an image

1. Select the frame and choose **Bitmap › Replace Frame…** (**Ctrl+R**), or **Replace frame…** on the right.
2. Pick a `.tga`, `.png`, `.jpg`, `.dds`, `.bmp` or another `.vbm` (its first frame).
3. If the image is another size, the resize window opens (next section). The image is converted to the bitmap's pixel
   format, and the frame's mip levels are made again from it.

### Fit images of another size

Whenever an image going into a bitmap (replace, add, drop or paste) is not the frame size, **Resize to the frame
size** shows the image beside the frame it will become:

- **Filter**: **Nearest (sharp pixels)** for pixel art and small icons, **Bilinear (smooth)**, or **High quality**
  (the sharpest smooth result).
- **Fit**: **Stretch to the frame** fills it and may change the shape; **Keep aspect (transparent padding)** fits the
  whole image inside, with clear borders; **Crop the centre** fills the frame and cuts off what sticks out.

**Resize** uses your choice for every image of that drop or paste and remembers it. Tick **Use this every time without
asking** to skip the window; **Tools › Settings… › Volition bitmaps** turns the question back on.

### Add, remove and reorder frames

- **Bitmap › Add Frames…** (**Insert**) adds images after the selected frames, in the order you pick them (a `.vbm`
  adds all its frames).
- **Drop image files on the frame strip** to add them where you drop; an accent line shows the place.
- **Drag frames along the strip** to reorder them. Frames dragged from another bitmap's strip are copied in.
- **Ctrl+C** and **Ctrl+V** copy and paste frames, within a bitmap or between bitmap tabs. **Ctrl+V** also pastes a
  picture copied in another program, or image files copied in Explorer, as new frames. Copying also puts the first
  frame on the Windows clipboard as a picture.
- **Duplicate Frames** (**Ctrl+D**), **Remove Frames** (**Delete**), **Move Earlier** / **Move Later** (**Alt+Left** /
  **Alt+Right**) and **Reverse Frame Order** act on the selection. The last frame cannot be removed.
- **Bitmap › Pixel Format** converts every frame to 1555, 4444 or 565; **Bitmap › Mip Levels** sets how many mip
  levels each frame has.

### Make a new bitmap from images

1. Choose **File › New › Volition bitmap** and pick the images in the order they should play (a numbered set such as
   `flame_00.tga`… sorts that way by name).
2. In **New VBM** check the **Size** (the first image's; the others are resized to it), the **Pixel format** (Cairn
   suggests 565 for opaque images, 1555 for on/off transparency and 4444 for soft transparency), the **Frame rate**
   and the **Mip levels** (interface images need none; textures on level geometry usually want a few).
3. **Create** opens the bitmap in a new tab; save it with **Ctrl+S**.

### Export frames as images

1. Choose **Bitmap › Export Frames…** (**Ctrl+Shift+E**, or **File › Export › VBM Frames as Images…**).
2. Pick the **Folder**, the **File name** stem, **TGA** or **PNG**, and **All frames** or **Selected frames**. The
   window lists the names it will write: `stem_00.tga`, `stem_01.tga`…
3. **Export**. Existing images are replaced only after you confirm.

### Convert a bitmap to an animated texture

1. Choose **Convert to ATX…** on the toolbar, on the right or in the **Bitmap** menu (also **File › Export › VBM as
   ATX…**).
2. The **Import VBM** window opens for the bitmap as it is in the tab, unsaved edits included: pick the folder, the
   `.atx` name and the frame names, as in [Convert an old animated VBM](#convert-an-old-animated-vbm).
3. The new `.atx` opens in its own tab.

### Good to know (bitmaps)

- Every edit is one undo step, and frames you do not touch are kept exactly.
- Fewer bits per channel lose colour or transparency: 565 has no transparency, 1555 makes each pixel opaque or clear,
  4444 has 16 levels.
- Textures on level geometry and meshes need sides that are powers of two; interface images do not.
- The game keeps the frame count in one byte, so a bitmap can have at most 255 frames.
- **Tools › Settings… › Volition bitmaps** sets what **New VBM** starts with (frame rate, pixel format, mipmaps) and how
  images of another size are resized. Facts, pixel formats and problem codes are in the
  [reference](REFERENCE.md#bitmap-settings).

### Limitations (bitmaps)

- There is no painting; edit a frame in an image editor and use **Replace Frame**.
- **New VBM** sizes are limited to 4096 pixels a side.
- Frames cannot be dragged out of Cairn as files; use **Export Frames**.
- A picture pasted from another program has whatever transparency that program put on the clipboard; many put none,
  and such a picture is pasted fully opaque.

## Sounds (VSE, VMU, WAV, OGG)

The Sounds module plays sound files and converts them to WAV or Ogg Vorbis: the PC game's `.wav`, `.ogg` and `.aif`
files, the PlayStation 2 version's sound effects (`.vse`) and music (`.vmu`), and FastTracker 2 music (`.xm`), such
as Red Faction for N-Gage's songs.

A sound tab shows the play and zoom toolbar at the top, a waveform of each channel in the middle and the details on
the right. The **Problems** panel is in the bottom pane; the **Sound** menu appears with a sound in front. Sound tabs
are read-only: Cairn plays and converts sounds but does not edit them.

**What you can do**

- Play a sound and its loop, and see where the loop is.
- Zoom into the waveform.
- Read everything the file says about itself: format, rate, channels, length, loop.
- Convert a sound to a 16-bit WAV or an Ogg Vorbis file, keeping its loop points.
- Convert many sounds in a packfile at once, for example the whole PS2 version.

### Open a sound

- **From disk**: **File › Open…** (**Ctrl+O**), drop it on the window, or double-click it once its type is
  associated (see [File associations](#file-associations); `.wav` and `.ogg` are left unticked by **Select all** there,
  since other programs use them too).
- **From a packfile**: click a sound entry; the preview plays it with a waveform (see
  [Preview what is inside](#preview-what-is-inside)). **Open in Cairn** on the preview opens it in a sound tab.

### Play a sound and its loop

1. **Play** / **Pause** (**Space**), **Stop** (back to the start), **Home** (go to the start).
2. **Loop** (**L**) repeats the sound's loop without a gap: the loop points the file carries, or the whole sound when
   it has none. A looping PS2 sound starts with **Loop** on; the loop is shaded in the waveform.
3. Click the waveform to move the play position. The toolbar shows the position and the length.
4. **Volume** sets the volume of every sound tab, and is remembered.

The sound pauses when another tab comes to the front.

### Zoom into the waveform

The mouse wheel zooms around the pointer and **Shift**+wheel scrolls; **+**, **−** and **Fit** on the toolbar zoom
around the middle or show the whole sound. Zoomed in, the view follows the play position.

### Convert a sound to WAV or Ogg Vorbis

1. Choose **Sound › Convert…** (**Ctrl+Shift+E**, or **Convert…** on the toolbar).
2. Pick the **Format**:
   - **WAV (16-bit PCM)**: the sound exactly as decoded.
   - **Ogg Vorbis (smaller, lossy)**: set the **Quality** from q-1 (smallest) to q10 (best). The default q5 is about
     160 kbit/s for stereo music and far less for a mono effect; the text beside the slider gives the rate. The stock
     game loads `.wav`; Alpine Faction also loads `.ogg`.
3. Tick **Keep loop points** to write the loop into the file, where many tools and players read it. (The game loops a
   sound because a table or level asks it to, not because of the file.)
4. Choose **Where**: into the packfile the sound came from (as a new entry; the packfile changes when you save it),
   next to the source, or a folder. **Next to the source** is off when that is the game folder.
5. The new file is named after the sound (`alarm_03.vse` gives `alarm_03.wav`). If that name is taken, Cairn uses a
   free one such as `alarm_03 (2).wav`, unless you tick **Replace**; then it asks before replacing.
6. **What the conversion changes** lists what is approximated, such as re-encoding a lossy sound or a PS2 sound's
   exact playing rate. Nothing is refused for them. Press **Convert**.

A format the sound is already in is not offered: encoding an Ogg again would only lose quality. **File › Save As** on
a sound tab also writes a WAV.

### Convert many sounds in a packfile

1. In the packfile, select the sounds (tick the **Sounds** types in the **File types** panel to list only them, then
   **Ctrl+A**).
2. Choose **Packfile › Convert sounds…** (also on the right-click menu). Entries that are not sounds are left out.
3. Choose the format, quality, loop points, where the files go and whether to replace taken names, as for one sound.
4. **Convert**. Progress shows in the packfile's status bar, where **Cancel** stops with nothing changed. New entries
   are added as one undo step.
5. A report lists sounds that could not be converted, sounds left out (already in that format, or their new name is
   taken) and what was approximated.

This is the quickest way to bring the PS2 version's sounds to the PC game; see
[Convert the PlayStation 2 version](#convert-the-playstation-2-version).

### Play and convert XM music

An `.xm` file is a FastTracker 2 module: music stored as patterns and instruments, not as a recording. Cairn opens any
XM file, not only Red Faction for N-Gage's nine songs (`song1.xm` to `song10.xm` in its archive). Other module
formats (`.mod`, `.s3m`, `.it`) are not opened.

1. **Open it** like any sound: **File › Open…**, or select it in a packfile or the N-Gage archive, where it previews
   with a waveform and **Play**, and use **Open in Cairn**.
2. **Play it** with **Space**, **Home** and **Loop** (**L**) as any sound. Cairn renders the module to sound first
   (44,100 Hz, stereo, 16-bit), so the waveform shows the whole song. It plays the first song once and stops where the song
   would start over; **Loop** repeats the whole render.
3. **Read its facts** under **Module** in the details: title, artist and tracker (when the file names them), format,
   channels, patterns, orders, instruments and samples, the number of songs (when there are several), the song's
   length, its frequency table, start speed and BPM, and what rendered it. The **Sound** heading describes the
   render.
4. **Convert it** with **Sound › Convert…**, **File › Convert to** or the packfile's **Convert sounds…**: the WAV is
   exactly the render, and Ogg Vorbis works as for any sound. The report says the output is a recording: the patterns
   and instruments are not kept.

The game does not load `.xm` files, and the packfile checks warn about them (VPP009); convert the music to `.ogg` or
`.wav` to use it. The render stops at 15 minutes (SND030) for a song that never ends. A module with several songs
plays and converts only the first (SND031). A damaged module is refused with the reason, or plays as far as it can be
read.

### Good to know (sounds)

- The game treats a sound as Ogg Vorbis only when its name ends in lower-case `.ogg`; Cairn always names it that way.
- A PS2 sound plays at a rate a little off the standard one (a 22,050 Hz sound plays at 22,043 Hz). Cairn plays and
  converts at the standard rate and says so.
- **Tools › Settings… › Sounds** sets what **Convert** offers first: the format, the Ogg quality, where the files go
  and whether to keep loop points. Replacing is never a setting; you tick it each time.
- The **Info** column of a packfile shows each sound's rate, channels, length and whether it loops.
- The details, PS2 formats and problem codes are in the [reference](REFERENCE.md#sound-details-pane).

### Limitations (sounds)

- Sounds are not edited: no trimming, gain or resampling.
- **File › Save As** writes WAV only; use **Convert…** for Ogg Vorbis.
- MP3 files play in packfile previews but do not open in sound tabs.
- AIFF loop markers are not read.
- Cairn never writes `.vse`, `.vmu` or `.xm` files.
- Music modules other than FastTracker 2 (`.mod`, `.s3m`, `.it`) are not opened, and an `.xm` plays only its first
  song, once.

## Levels and groups (RFL, RFG)

The Levels & groups module shows levels (`.rfl`) and the level editor's group files (`.rfg`) in 3D and converts them
to formats other tools read. A level is what the game loads; a group file is a set of brushes and objects saved from
the level editor, to be imported into another level there. The game never loads group files.

Level and group file tabs are read-only: Cairn never changes a level or a group file, and never writes a level. Edit
them in Alpine Faction's level editor. Cairn writes group files only as the result of a conversion.

A level tab shows the facts on the left and the 3D preview on the right, with its toolbar above it. The **Level** menu
appears with a level or group file in front.

**What you can do**

- Look around a level or group file in 3D, with its textures, and pick faces and objects to see what they are.
- Read a level's facts: properties, statistics, brushes, movers, groups, and every file it names with where it was
  found.
- Convert a level or group file to glTF or OBJ for Blender and other 3D tools, or to a static mesh (`.v3m`).
- Convert a level to a group file, to bring its brushes and objects into another level in the editor.
- Turn a model (glTF, OBJ, `.v3m`, `.v3c`) into brushes in a group file.
- Open and convert Red Faction II levels.
- Open and convert Red Faction for N-Gage levels, with their enemies, items and triggers.
- Convert Cube, AssaultCube, Cube 2: Sauerbraten and Tesseract maps to group files, with their textures, lights,
  spawn points, items, jump pads, teleporters and map models.

### Open a level or group file

- **From disk**: **File › Open…** (**Ctrl+O**), or drop the file on the window.
- **From a packfile**: select the entry to preview it, and press **Open in Cairn** for a tab. A level opened from a
  packfile finds its textures in the rest of that packfile.
- **From Red Faction II**: open the `.toc_group` that holds the level (see
  [Open a Red Faction II packfile group](#open-a-red-faction-ii-packfile-group)) and use **Open in Cairn**.
- **From Red Faction for N-Gage**: open `redfaction.cfl` (see
  [Open the Red Faction for N-Gage archive](#open-the-red-faction-for-n-gage-archive)) and use **Open in Cairn** on a
  `level_*.xff`.

The tab opens at once and reads the file in the background; a large level takes a moment. The facts on the left
describe the level (name, author, format version and which game loads it, properties, statistics and object classes,
Alpine Faction settings, the files it names, brushes, movers and groups, and how each section of the file was read) or
the group file (its groups, brushes, objects by type and textures). Anything that did not read cleanly is listed and
flagged at the top. **Copy all** copies the facts as text.

### Look around a level

- **Orbit**: drag with the left button to turn around the level, with the middle button (or **Shift** and the left
  button) to pan, and use the wheel to zoom. **F** (or **Frame**) shows the whole level, **Home** resets the view, and
  **1**, **3** and **7** look from the front, side and top.
- **Fly**: press **V** (or **Fly**) to fly through the level. Drag with either button to look around, **W A S D** to
  move, **Q** and **E** to go down and up, **Shift** to go faster and **Ctrl** slower; the wheel steps forward and
  back. While you fly, these keys move the camera even with **Ctrl** held (**Ctrl+W** does not close the tab). Press
  **V** again to go back to orbiting.
- **Inverting the mouse**: **Tools › Settings… › General › 3D viewport mouse** reverses the orbit and the fly-mode
  mouse look along either axis, each on its own.
- **Compiled** or **Brushes** (levels only): the compiled geometry is what the game draws, the rooms and movers that
  the level editor built; the brushes are what the editor works on. A group file has only brushes.
- **Faces**: tick the face classes to draw: **Ordinary faces**, **Portal**, **Detail**, **Sky**, **Invisible**,
  **Holes**, **Liquid surface**, **Alpha**, **Full bright** and **Scrolling**. Portal and invisible faces start hidden
  because the game does not draw them. **Both sides of each face** draws the backs too: the game draws only the front
  of a face, so a room seen from outside shows its inside.
- **Objects**: markers for **Lights**, **Player start and respawn points** and **Items** at first; **Entities**,
  **Clutter**, **Triggers and events** and **Other objects** (sounds, emitters, regions, nav points, cameras, Alpine
  meshes and more) on request. Walls hide the markers behind them.
- **Lighting**: **Full bright** draws each texture at its own colours, **Level ambient light** at the level's ambient
  colour, and **Shaded** adds a light from the camera's side to show the shapes. Lightmaps are not drawn.
- **View**: **Faces and edges** draws each face's outline over the faces (nearer faces hide the edges behind them), and
  **Edges only** draws the outlines alone, as a wireframe. **Statistics** shows the counts in a corner: faces,
  triangles, vertices, edges, rooms (or brushes), movers, textures and objects. The edges are redrawn as the camera
  moves, so a very large level may move less smoothly with them on.

The toolbar counts the triangles and textures drawn, and the textures that are missing. Textures are found beside the
file first (the rest of its packfile for a level opened from one), then in your search folders and the game. A face
whose texture is missing is drawn in a flat colour.

A level with more triangles than the preview's limit (300,000 at first) asks before it is built, because a very
large level takes longer and uses more memory: press **Build the preview**, or hide face classes or switch between
**Compiled** and **Brushes** to bring the count down. The limit is on the settings page.

### Find out what a face or object is

Click a face: a box shows what it belongs to (a room of the compiled geometry, a brush or a mover, with its uid and
solid flags), its texture and where it was found, its classes, its flags in words, its smoothing groups and its scroll
speed. Click a marker to see the object: its type, position, script name and links. **Esc** clears the box.

### Convert a level to glTF, OBJ or a static mesh

1. Choose **Level › Convert…** (**Ctrl+Shift+E**), **Convert…** on the toolbar, or **File › Convert to**. In a
   packfile, right-click the entry › **Convert to**.
2. Pick the **Format**:
   - **glTF (.gltf + .bin, textures beside it)** or **glTF binary (.glb, textures inside)**: for Blender and other 3D
     tools. Brushes, flags, groups and objects are kept in the file, so Cairn can read them back.
   - **Wavefront OBJ (.obj + .mtl, textures beside it)**: geometry and textures only; other tools drop the flags.
   - **Static mesh (.v3m)**: a Red Faction mesh of the level's geometry, checked like any mesh.
3. Choose the **Geometry**: **Compiled geometry (what the game draws)** or **Brushes (what the level editor works
   on)**, and whether to **Include the movers**. A group file has only brushes.
4. Untick the **Faces to include** you don't want (portal and invisible faces are left out at first).
5. For glTF, choose the **Objects to carry**: they become empty nodes with their fields, and lights also glTF lights.
6. Set the format's own options: glTF can **Keep each brush's position and rotation on its node** or **Move the
   vertices into world space**, and can write the lightmap coordinates; OBJ can write triangles instead of the faces'
   polygons and **Cairn's comment lines** (face and brush flags Cairn reads back); a static mesh has **One submesh per
   brush, room or mover** or **One submesh for the whole level**. **Write the textures as PNG files** decodes each
   texture beside the output (inside a `.glb`).
7. Choose **Where**: into the packfile the level came from (as new entries, one undo step; save the packfile to keep
   them), next to the source, or into a folder. A name that is taken gets a free one (`name (2).glb`) unless you tick
   **Replace**; Cairn asks before replacing anything.
8. Press **Convert**. The report lists the files written, the counts, and what was approximated, dropped or split,
   each with a code; **Copy report** copies it.

Each face keeps its own texture coordinates at every corner, normals follow the faces' smoothing groups, and each
brush stays where the level puts it. A static mesh is split where the engine's limits require it (seven textures per
submesh, the size of a batch), and the report says so. Texture images are named after the textures, so an image of the
same name beside the output is written over.

### Make a group file from a level

A group file carries a level's brushes and objects into another level: in Alpine Faction's level editor, import it
into the level you are building.

1. Open the level and choose **Level › Convert…**, then **Group file (.rfg)**.
2. The geometry starts at **Brushes**, which is what the editor needs. **Compiled geometry** makes one detail brush
   per room; it is hard to edit and mostly useful to look at.
3. Choose the **Objects to carry**: lights, items, clutter, entities, triggers, events, spawn points, nav points,
   regions, sounds, effects and decals, cameras, Alpine meshes, coronas, keyframes.
4. Choose where it goes and press **Convert**.

The group file holds the brushes with their flags, textures and scrolling, the level's groups and moving groups with
their keyframes, the chosen objects and the level's Alpine Faction data, in the layout Alpine Faction's level editor
writes. A group file has no place for the level's own settings, its player start, cutscenes or lightmaps (the editor
lights the level again when you build it); the report lists what was left out. A group file opens in Cairn as well:
open it to check the result.

### Make a group file from a model

You can turn a model into brushes: a mesh you built in Blender, a stock or custom `.v3m`, or geometry from another
level.

1. **Start the conversion**:
   - a file on disk: **File › Import › Group file from glTF, OBJ or mesh…** and pick a `.gltf`, `.glb`, `.obj`,
     `.v3m` or `.v3c`;
   - a mesh in a tab: **File › Convert to › Group file (.rfg)**;
   - a packfile entry: right-click › **Convert to › Group file (.rfg)**.
2. Choose how meshes become **Brushes**:
   - **Solid when closed, else detail (recommended)**: a closed mesh whose faces point outward becomes a solid brush;
     anything else a detail brush. Detail brushes are drawn and collided with but not cut into the level's rooms, so
     they cannot leak.
   - **Always solid brushes**: an open mesh can then leave holes or leaks when the level is built; the report warns.
   - **Always detail brushes**.
3. Pick the **Level of detail** to take. It applies to `.v3m` and `.v3c` files and to glTF and OBJ files Cairn wrote
   from a mesh, which hold each submesh once per level of detail. For glTF, choose the **Objects to carry**.
4. Choose where it goes and press **Convert**. The report says which brushes became solid or detail and why; a group
   file written to disk opens in a tab.

Each glTF mesh node, OBJ object or group, or mesh submesh becomes one brush, placed where the node or object is (any
scale is applied to the vertices). Faces with no area are dropped and faces with many corners split into triangles.
Texture names come from Cairn's or REDUX's glTF extras, else from the material's name or its image (a `.png` or `.jpg`
image gives a `.tga` name). A glTF or OBJ that Cairn wrote from a level brings back its brushes with their own flags,
uids and groups (glTF also its objects and moving groups). Model in metres, apply your object transforms, and keep
texture names to 31 characters.

### Convert a Red Faction II level

Red Faction II levels open and convert like any other, read-only (see
[Use Red Faction II content](#use-red-faction-ii-content)). Their textures come from the `.peg` texture packs beside
the level (in its folder or its packfile group) and then from the shared packs of the Red Faction II install it belongs
to, when Cairn can tell which one that is: from the `.toc_group` the level was opened from, or by looking up from the
level's folder for the install's `pc_media` folder.

The Convert window adds a **Red Faction II** section:

- **Translate the names to Red Faction textures** (the default) renames each texture to the Red Faction texture
  REDUX's tables match it with; names without a match stay. **Keep the Red Faction II names and textures** keeps the
  names, and a static mesh or group file gets the textures from the level's `.peg` packs written beside it as `.tga`
  files (glTF and OBJ always write the textures as PNG).
- **Lights, coronas, clutter and brushes** (folded at first): **Light intensity ×** and **Light range ×** (Red Faction
  II's range is where light falls to half, Red Faction's where it reaches nothing), **Apply the level's lightmap
  multiplier**, **Fill lights where only baked light shows**, **Jump pad strength ×** (Red Faction II's gravity is
  stronger), **A light for each coloured corona** with its range and intensity (blank fits them to the level's baked
  colours), **Keep the coronas (as Alpine coronas)**, **Clutter as Alpine static meshes** (named after the clutter's
  mesh in the install's clutter table; convert those meshes too), **Geoable brushes without the detail flag** and
  **Leave out invisible trigger brushes**.

The values start at REDUX's defaults, and **Defaults** puts them back. A number Cairn cannot use turns red and turns
**Convert** off. The report lists every approximation (codes LC090 to LC097): textures translated or kept, lights
rescaled, coronas turned into lights, what to set by hand for ambient light and fog, and what was not converted.

### Convert a Red Faction for N-Gage level

Red Faction for N-Gage's levels (`level_01a.xff` to `level_12c.xff`, and the deathmatch maps `level_50.xff` to
`level_54.xff`) are `.xff` scenes in its `redfaction.cfl` archive. They open and convert like any other level,
read-only (see [Use Red Faction for N-Gage content](#use-red-faction-for-n-gage-content)). Cairn tells a level from a
model by what the file holds; models and characters open in the Meshes module.

Open the level from the archive, so that the doors, walls and scripts it places and its textures are found there. A
loose `.xff` needs those files beside it; missing ones are listed in the facts.

**What you see.** The compiled geometry is the level's meshes, one room per area of the level; the brushes are one
per mesh. The level is scaled to Red Faction's size and its faces turned to face Red Faction's way. Markers show the
player start, enemies, spawn points, items and triggers. The facts list the format, single player or deathmatch, the
scale, the rooms (areas, room volumes, portals), the brushes, the files placed as geometry, the objects by class
("4 placed, 10 spawned by volumes"), what is not converted (flagged), the script triggers and their scripts, the
textures and where they were found, and missing files.

The Convert window adds a **Red Faction for N-Gage** section:

- **Red Faction metres per N-Gage unit**: 2.35 by default, which makes the N-Gage player Red Faction's size (the
  files do not say; the value was measured from the game's sizes). Any value from 0.01 to 100 works, as in the Meshes
  module; anything else turns red. **Default scale** puts it back. The preview uses the value you last converted with.
- **Copy the textures beside a static mesh or group file** (on by default): writes the textures the level uses
  beside a `.v3m` or `.rfg`. The `.v3m` or `.rfg` names each `.pcx` texture as `.tga` (Red Faction's editor and
  levels take `.tga`), and the copy is written as that `.tga`. glTF and OBJ get PNG copies instead, as for any level.

Some 16-bit `.tga` textures declare an alpha bit that no pixel sets (the metal grating of level 10b, the wall panels
of level 03c). The N-Gage game draws them opaque, and so does Cairn: in the tab, the preview, the copies (written with
"no alpha" in their header, the pixels the same) and the PNGs, as the Meshes module does. The report names them.

**What becomes what** (report codes LC100 to LC102):

- **Objects** follow a table of N-Gage files to Red Faction classes: the enemies (`enemy_ug.xff` becomes `guard1`,
  and so on), items, ammunition and weapons, the exploding barrel (clutter `Oil Drum`), the ATV (`Jeep01`) and the
  sub (`sub`). The player start comes from `player.xff`; deathmatch spawns become multiplayer respawn points. Some
  rows are best guesses, such as `guard2` for the security commander and `miner1` for Orion; the report lists every
  class used.
- **Enemies.** An enemy placed in the level is there from the start. An enemy *spawn point* becomes an entity hidden
  at the start, and the enemy-group volume named after it becomes a trigger linked to an **UnHide** event that shows
  it, as the N-Gage game releases enemies when the player walks in. The two are never merged, so no enemy is lost or
  doubled. A spawn point without a volume stays hidden, and a volume without a spawn point is left out; the report
  names both.
- **Triggers.** Script volumes become triggers, and the report names the cutscene script each ran: Red Faction cannot
  run them, so link the triggers to events yourself. The level end becomes a trigger; link it to a **Load_Level**
  event.
- **Doors, buttons and walls** become static geometry: their files hold no animation (the N-Gage game moves them in
  code), so they cannot become movers. The facts list them as "placed as geometry".
- **Lighting.** The levels are lit by colours baked into their corners, which Red Faction has no place for. They are
  dropped, and no lights are made: add lights and build the lighting in the editor. The report counts the flare
  sprites, which mark where the lamps are.
- **Materials.** See-through materials become alpha faces, additive ones (lasers, glows) full-bright faces and
  darkening ones alpha faces. Parts without UVs have no texture.
- **Not converted** (listed in the report and the facts): the yellow robot, the Dopefish, multiplayer player models,
  death and damage volumes and other volumes Red Faction has no use for, flare sprites, particle emitters and the
  N-Gage lights.
- **Group files** are built the way Red Faction's own levels are: RED's world starts solid and its level build cuts
  rooms out of it with air brushes. Each area's walls, floors and ceilings become one air brush, with the N-Gage
  textures. Each doorway becomes a short tunnel into the next room, so the rooms overlap and join when the level is
  built. The tunnel's sides carry on the walls beside them, so a hallway keeps its walls where it crosses into the next
  area; only its far end, inside the next room, is invisible. Any other hole, such as behind glass, a grate or a placed door, becomes a short recess textured like
  the wall. Props, decals, see-through and glowing parts and the placed doors and walls are detail brushes. An area
  with only props has no air brush of its own; its props sit in the rooms around it. A group file cannot hold the
  player start, so the report gives its position: place it there in the editor.

The table is a plain list of N-Gage file names and Red Faction classes, given in full in the
[reference](REFERENCE.md#red-faction-for-n-gage-levels).

### Convert a Cube engine map

Maps of the Cube engine games convert to a group file for Alpine Faction's level editor: Cube 2: Sauerbraten and
Tesseract maps (`.ogz`), and Cube and AssaultCube maps (`.cgz`). Maps are read and converted only: they do not open in
tabs, have no preview and are not offered in a packfile's **Convert to**. The group file opens in a tab once it is
written.

1. Choose **File › Import › Group file from Cube engine map…** and pick the map **inside its game's install** (for
   example `packages\base\` of Sauerbraten, `media\map\` of Tesseract, `packages\maps\` of AssaultCube).
   Cairn walks up from the map's folder to the install (the folder holding `data\default_map_settings.cfg` for
   Sauerbraten and Cube, `config\default_map_settings.cfg` for Tesseract and AssaultCube) and finds the texture
   settings, the images and the map models there. A map that cannot be read is refused before the window opens.
2. The Convert window shows the **Cube engine** section for the map's game (below). The format is always
   **Group file (.rfg)**.
3. Choose **Where**: next to the map or into a folder, and press **Convert**. A large Sauerbraten map at full detail
   takes up to about half a minute; **Cancel** in the progress window stops it and nothing is written.
4. Read the report (codes LC103 to LC109), then check the group file in its tab.

The **Cube engine** section:

- **Red Faction metres per map unit** (per cube for Cube and AssaultCube maps): how big the level becomes, from 0.001
  to 10. The defaults are Sauerbraten 0.125 (the game's own 8 units to a metre), Tesseract 0.09375, AssaultCube 0.375
  and Cube 0.4375. The last three are derived from the size of each game's player, not read from the files, and are a
  starting point. **Default scale** puts the game's value back. The scale you choose is remembered for that game only.
  A number outside the range turns red and turns **Convert** off.
- **Smallest cube kept** (`.ogz` only): 1, 2, 4, 8 or 16 units. At 1 every cube is kept; at a higher value cubes
  smaller than it merge into the cube of that size around them, which is solid when at least half of it was solid, and
  its sides take the textures its small cubes showed. Higher values give far fewer brushes and blockier shapes: on the
  sample maps the median Sauerbraten map makes about 19,000 brushes at 1 and about 2,800 at 16. A `.cgz` map always
  converts whole.
- **Copy the textures beside the group file** (on at first): each texture the map uses is decoded from the game's image
  and written beside the `.rfg` as the `.tga` its faces name, without an alpha channel unless it is seen through (below).
  Off writes the names only.
- **Material maps and scrolling** (`.ogz` only, on at first): each texture that has more than an image gets an `.atx`
  beside the `.rfg`, named after the image with `_fx`, and its faces name that instead. It holds the normal, specular,
  height and glow maps its shader uses, the glow's colour and pulse, the scrolling, and the colour the texture is
  multiplied by. Alpine Faction 1.6.0 and later shows them. The map images are written as `.tga` too. Needs the textures
  copied. Off names the images only, as for a `.cgz`.
- **Name prefix** (at first the map's first four letters or digits and `_`, e.g. `anot_` for `another_way.ogz`): put
  before the name of every texture, skin and mesh the conversion writes, and every reference to them, so they do not
  clash with another installed map's files of the same name (the game finds files by name in all packfiles). Stock Red
  Faction textures such as `sld_invisible01.tga` keep their names. Up to 8 letters, digits, `_` or `-`; anything else
  turns the box red and turns **Convert** off. Clear it for no prefix; a cleared prefix stays off for the next map,
  otherwise each map starts with its own. Every name is kept to 31 characters with its extension: a long name is
  shortened after the prefix (and numbered if two would then be the same), and the report lists the names shortened.
- **Objects to carry**: **Lights**, **Items and flags**, **Spawn points**, **Jump pads** and **Teleporters** (neither
  offered for AssaultCube, which has none) and **Map models** (with **Teleporters**, also the teleporters' models).

**What the group file holds.**

- **Brushes**, built as Red Faction's own levels are: RED's world starts solid and air brushes carve the rooms out of
  it. The map's open space becomes air brushes, merged into large pieces where each side keeps one texture.
- In an **`.ogz`** the air brushes are boxes, and the whole cube around each deformed cube is carved, then filled back
  with a **detail brush**: one for each convex cube (equal ones in a row joined), and grouped ones for the concave
  cubes. They are detail brushes because RED's build leaves holes around sloped solid ones. Detail brushes are drawn
  and collided with, but never seal a room; the carved boxes do. A face of one that nobody can see (against solid or
  the next cube's face) gets the invisible texture `sld_invisible01.tga`, so RED spends no lightmap on it. An air box
  is cut in two where a side could gather more corners than RED keeps in one face (16). The group file is centred on
  the middle of the map's geometry, because RED's build also leaves holes more than 1,024 m from the origin; the
  report names the map point at the origin.
- **See-through cubes** of an `.ogz` (its alpha material: glass, grilles, waterfalls) become detail brushes named
  `see-through 1`, `see-through 2`, ... (deformed ones are among the other detail brushes). They are not part of the solid
  world, so the walls behind them exist. Their faces name a copy of the texture with `_a` added, whose alpha channel is
  how opaque the game draws it. Keep these brushes detail: RED draws a see-through texture on any other brush opaque.
  Cubes the game draws at opacity 0 get `sld_invisible01.tga`, and still block the player.
- In a **`.cgz`** corner cubes are cut on their diagonal and join the open space beside them, so an air brush can have
  up to eight sides and a straight diagonal wall is usually one long face. Sloped floors and ceilings are carved to
  their lowest and highest point and filled back to the slope with solid brushes, one for each flat patch (a ramp is
  one brush). Cube's trigger doors are built closed, as the map starts. The level is centred on the middle of the
  grid, with its heights kept.
- **Sky**: faces where the map shows the sky (in an `.ogz` also the open sides at the edge of the world) are ordinary
  faces with `sld_invisible01.tga` and no show-sky flag. The texture is the game's own, so it is not copied beside the
  group file.
- **Lights** with their colour; the range is the light's radius at the map's scale. The games' falloff differs from
  Red Faction's, so check the brightness in the editor. A Sauerbraten light of radius 0 (infinite) gets the width of the
  world, at least 100 m; a Tesseract light of radius 0 is off and is left out. A spot light entity turns the nearest
  light within 100 units into a spot light pointing at it. Every light is a steady one, as the editor places a new
  light: initially on, shadow casting, not dynamic and not blinking.
- **Spawn points**: player starts become multiplayer respawn points for their team (both teams when they have none).
- **Items and flags**: capture-the-flag flags become the red and blue flags; pickups become the nearest Red Faction
  item (shotgun shells `10gauge_ammo`, health `Medical Kit`, armour `Suit Repair` and so on). The report lists each
  pickup and the item it became.
- In a `.cgz`, items, flags and respawn points stand 1 m above the floor the game shows them on (always 1 m, whatever
  the scale), so they clear the floor; lights, map models and jump pads stay where the game puts them.
- Every object gets the script name the editor gives a new one: lights, items, flags and push regions their class
  name (`Light`, `Medical Kit`, `flag_red`, `Push Region`), respawn points `Multiplayer Respawn Point` and static
  meshes `Mesh`; a teleporter's trigger and event carry its tag (`Teleporter 2`, `AF_Teleport_Player 2`).
- **Jump pads** become push regions with the jump pad and mass independent flags (every player is launched alike),
  pushing along the pad's launch direction. The strength is the launch speed rescaled for Red Faction's gravity; how
  Red Faction's push strength relates to speed is not known, so try the jumps in game.
- **Map models** (`.md2`, `.md3` and `.obj` models with their configs) become Alpine static meshes (Alpine Faction
  1.3.0+), placed and turned as the game places them. Each model is written once beside the group file as a `.v3m`
  with its skins as `.tga`; a model the map uses at several sizes gets one `.v3m` per size, named
  `<model>_s<percent>.v3m`. Models show one still frame, and only a model's first part is converted. A model collides
  as a whole mesh where it collides in the game. Each mesh's origin is the middle of the model, so a model placed on or
  under a floor still draws in game (the game draws an object only when its origin is inside a room); the report names
  any whose origin is still in solid.
- **Teleporters** (Sauerbraten, Tesseract and Cube): each teleport becomes a sphere trigger, for any player and again
  after half a second, linked to an Alpine `AF_Teleport_Player` event at its destination. The trigger reaches as far
  as the game's teleport does (16 units, 4 cubes in Cube), centred 1 m above the teleport, because Red Faction tests
  the player's middle where the games test the feet; the event stands 1 m above where the game puts the player's feet
  (in a `.cgz`, the floor the player lands on), faces the destination's way, and stops the player unless the
  destination keeps the player's speed. Teleports of one tag share their destination's event; when a tag has several
  destinations the game always uses the first in the file, and so does the conversion. A teleport without a
  destination, and a destination no teleport uses, are left out and named in the report. The teleport's model (the
  game's own, or the map model it names) becomes a looping `.vfx` written beside the group file, on an Alpine mesh
  object: it turns at the game's 100 degrees a second (one turn in 3.6 s) about its upright axis; the game's slight
  bob is left out, and it does not collide. A model missing from the install is reported; the trigger and event are
  placed anyway. The sound a teleport plays is not carried, nor is a map script that decides whether a teleport works
  (`can_teleport` in Sauerbraten and Tesseract). The event needs Alpine Faction 1.0.0+, the mesh object 1.3.0+.

**The level information file.** A group file cannot carry level properties, so beside it Cairn writes a text file
named after it (`another_way_info.txt` beside `another_way.rfg`) with everything the map says about itself, to read
while you fill in the level properties in the editor. One item per line, each with its name in the map and, where
there is one, the value in Red Faction's terms beside it: the source (game, version, world size, the scale used and
the map point at the group file's origin, with the formula from map to Red Faction positions); the title (the Cube
engines have no author field; the title usually says "by ..."); sunlight (colour as RGB 0-255, yaw and pitch, and the
direction to the sun in Red Faction's axes); ambient and sky light; fog (distance in units and metres, colour); the
sky; water (a `.cgz`'s water level in cubes and metres, colours); every other map variable as the map stores it; the
entities by kind; the see-through geometry and the material maps and scrolling carried, how closely, and what of them was
left out; and the brushes and objects the conversion made. Items the map does not set are listed as "not set" with the
game's default; what a format does not store says so. A later conversion to the same group file replaces Cairn's own
file; any other file of that name is left alone and the text takes a numbered name (`_info_2.txt`).

**What is not converted**, and is listed in the report: water, lava, the glass material (panes the game draws in empty
cubes; see-through cubes are carried, above), clip and the other materials (the cubes keep their shape; add liquid
regions in the editor); how opaque a see-through face is from behind, and Tesseract's refraction;
AssaultCube's clip boxes, tag clips and ladders; the water level of a `.cgz`; map sounds, teleport sounds and particle
effects; monsters, capture bases and single-player triggers; skeletal models (`.iqm`, `.md5`,
`.smd`) and models the install does not have; the sky box (set the level's sky in the editor); the textures' environment reflections and second images (decals and pulses between two images). Lightmaps are
not read: the editor lights the level when you build it.

**Checking the shine and relief.** The games shade differently, so the strength and gloss of a shine and the depth of a
relief are close, not equal. If a wall is too shiny or too deep, open its `.atx` in Cairn and lower **strength** under
`[specular]` or **scale** under `[height]`; highlights on lit walls need the normal map to stay.

**The brush count.** Above 5,000 brushes (a provisional figure) the report warns, and for an `.ogz` names the
smallest-cube value that would bring the map under it. Convert again with a higher **Smallest cube kept** to get fewer
brushes. A map that would make more than 250,000 brushes is refused; for an `.ogz` the report names the value to use.

**Files of the same name.** A texture or mesh is never written over a file of the same name with other content beside
the group file: the new one takes a numbered name (`wall_2.tga`, `box_2.v3m`) and the group file, meshes and `.atx` files
name it so; a file with the same content is used as it is. With **Material maps and scrolling**, an image also takes a
numbered name when the folder has an `.atx` of its name, since the game would use that instead. The report's lines name
the files as planned; the list of written files shows the names actually used.

**Good practice.** Convert each map into its own folder, so its textures and meshes stay together, and keep a name
prefix on when the map goes into a packfile, so its textures cannot clash with another map's. Start a large
Sauerbraten map at 16 or 8 and go finer once it builds. Keep the map in its install: outside one, the faces name their
textures `cube_<index>.tga` (mapped as if 256 pixels wide), no images are copied and no map models are found, and the
report says so.

### Convert many levels in a packfile

1. In the packfile, select the levels and group files (tick **Levels** in the **File types** panel to list only them).
2. Choose **Packfile › Convert levels…** (also on the right-click menu).
3. Choose the format and options once for all of them, and where the files go: into the packfile as new entries (one
   undo step) or into a folder.
4. **Convert**. Progress shows in the packfile's status bar, where you can cancel. One report covers every file.

### Good to know (levels)

- **Only packfiles count.** The game loads a level, and everything it uses, from a packfile in a folder it loads (see
  [How the game finds your files](#how-the-game-finds-your-files)). A converted or extracted file on disk is for other
  tools.
- **Group files are for the editor.** Import them into a level in Alpine Faction's level editor and build the level
  there.
- **Settings**: **Tools › Settings… › Levels & groups** sets the preview's triangle limit, its lighting and whether both
  sides of each face are drawn, and where conversions go by default. The Convert window remembers its other choices.
- **Help › Levels and groups** (**F1** in a level tab) summarises this chapter. The report codes are in the
  [reference](REFERENCE.md#level-conversion-report-codes).

### Limitations (levels)

- Levels and group files are never edited; Cairn never writes a level, and does not rewrite a group file as a group
  file.
- Lightmaps are not drawn, and distant textures can shimmer in the preview (no mipmaps).
- Levels and group files do not convert to a character mesh (`.v3c`): they have no skeleton.
- Group files from triangle meshes (`.v3m`, `.v3c`, glTF from other tools) keep triangles: faces are not merged back
  into polygons.
- Red Faction II levels: entities, nav points, room effects and a few other sections are not converted; item and event
  class names are kept as they are; some translated texture names are not stock Red Faction textures and show as
  missing; light and corona conversion follows REDUX and is an approximation. The packfile preview of a Red Faction II
  level uses only its group's texture packs.
- The PlayStation 2 version's levels are not read.
- Red Faction for N-Gage levels: doors and buttons do not move, no lights are made, the cutscene scripts do not run,
  and untextured parts stay untextured. The object table's classes are the closest Red Faction ones, and some are
  guesses. The scale (2.35) was measured, not read from the files.
- Cube engine maps: they convert only to group files, from disk, and do not open in tabs. Materials, clips, sounds
  (a teleport's too), particles, skeletal models and the sky box are not converted; map models do not move or animate
  (teleporter models turn, without the game's bob). A teleporter trigger's height assumes the player's middle is about
  1 m above the feet. The default scales of Tesseract, AssaultCube and Cube are derived from the player's size, the
  jump pad strength is an estimate, and the 5,000-brush warning is provisional. Shine and relief are approximate, and map
  models keep their skin only (no material maps).

## Command line (cairn-cli)

`cairn-cli.exe` does Cairn's file work without the window: it inspects, checks, repairs, converts, extracts and packs.
It is for scripts, batch files and AI agents, and it runs the same code as the app, so a file gets the same problems and
the same converted result in both.

- **Look**: `info`, `list`, `inspect`, `check`, `resolve`, `read`, `conversions`, `rules` and `schema` only read.
- **Change**: `convert`, `extract`, `write`, `fix` and `pack` write files, and each has `--dry-run`.

AI agents have a guide of their own, [Guide for AI agents](ai/AGENT-GUIDE.md), and a
[Red Faction modding skill](ai/skills/rf-modding/SKILL.md). Exit codes, JSON and problem codes are in the
[reference](REFERENCE.md#command-line-reference).

### Run cairn-cli

`cairn-cli.exe` is in the same folder as `Cairn.exe`. Open a command prompt there, or give its full path.

```
cairn-cli help
cairn-cli help convert
cairn-cli info
```

`help` lists the commands and `help <command>` one command's arguments. `info` shows the game folder and how it was
found, the order in which assets are searched, and the formats. The game folder and the search folders are those of
Cairn's settings, which `cairn-cli` reads and never changes.

The examples below use the files in Cairn's `samples` folder. The program prints full paths; here their start is
shortened to `…`, and so are long results and SHA-256 values.

### Look at a file or folder

`list` shows a folder or the entries of a packfile, one line each. `inspect` shows what one file is, with the files it
refers to; `--detail brief` shows less and `--detail full` more.

```
> cairn-cli list samples/atx --filter *.tga --limit 3
       12,306  hazard_strip_00.tga               64x64, 24-bit, uncompressed
       12,306  hazard_strip_01.tga               64x64, 24-bit, uncompressed
       12,306  hazard_strip_02.tga               64x64, 24-bit, uncompressed
3 of 10 shown; for more, add --offset 3.

> cairn-cli inspect samples/rfa/sample_figure.v3c
name: sample_figure.v3c
…
sha256: 42f50c3f…
details:
  kind: Character mesh
  readOnly: no
  submeshes: 1
  lods: 1
  vertices: 360
  triangles: 180
  bones: 15
  collisionSpheres: 3
  references: sample_figure.tga
…
```

For a file inside a packfile, add `--entry <name>`. It works with `inspect`, `check`, `read`, `conversions` and
`convert`.

### Check files from the command line

`check` takes a file, a folder or a packfile and lists the problems, worst first. Add `--recursive` to check sub-folders
and what is inside packfiles, so one call checks a whole mod.

```
> cairn-cli check samples --recursive --min-severity error
error    ATX005  atx/broken_example.atx (line 16, column 10): "888_rgba" is not a pixel format the game knows, so it will refuse to load this texture. Did you mean "888_rgb"?
         Valid formats are: 565, 565_rgb, 4444, 4444_argb, …
         Fix ATX005@atx/broken_example.atx:16:10/0: Replace with "888_rgb"
…
34 checked: errors 9, warnings 14, info 4.
Not checked (no rules for them): 3 .md.
Note: Clips: RFA002, RFA010, RFA023 did not run. No character mesh with 15 bones was found in the search folders, …
```

- **Fix** lines are repairs that `fix` can make. **By hand** lines need a person.
- **Note** lines say what could not be checked, usually because no game folder or search folder is known. They are not
  problems, but the check was not complete. `write` and `fix` print the same notes.
- `--codes TBL103,TBL108` looks only at those rules; `rules TBL103` explains one.
- `--fail-on warning` ends with exit code 5 when there is a warning or an error, for scripts. Without it, `check` ends
  with 0 whatever it finds.
- Files that `check` finds in the search folders or the game count as found. To see what a packfile itself lacks, check
  it with a settings file that names no folders (a file holding `{}`): stock files are then listed as missing too.
  `cairn-cli check mymod.vpp --recursive --settings empty.json`
  The names in tables are not checked then, as a note says; `inspect mymod.vpp --entry weapons.tbl --detail full` lists
  the files a table names.

### See which copy the game uses

`resolve` says which packfile the game takes a file from, which copies that one hides and why, and what Cairn itself
would show. Here two packfiles in `user_maps\multi` hold the same texture:

```
> cairn-cli resolve hazard_strip_00.tga
name: hazard_strip_00.tga
found: yes
game:
  file: hazard_strip_00.dds
  archive: …/user_maps/multi/b_one.vpp
…
same: yes
copies:
  - file: hazard_strip_00.dds, archive: …/user_maps/multi/b_one.vpp, size: 2872, offset: 4096, usedByGame: yes
  - file: hazard_strip_00.dds, archive: …/user_maps/multi/a_strip.vpp, size: 2872, offset: 4096, usedByGame: no, why: b_one.vpp is loaded later and replaces it
…
```

The game found a `.dds` in place of the `.tga` asked for, as it does (see
[How the game finds your files](#how-the-game-finds-your-files)). `same: no` means that the game and Cairn's previews use
different copies, for example because yours is a loose file, which the game never loads. `alpinefaction.vpp` is looked at
only when Alpine Faction's folder is given with `--search`.

- **A mod's packfiles** in `mods\<name>` count only with `--mod <name>`, as the game loads them only when it is started
  with `-mod <name>`. To see whether your mod's table is the one the game uses:
  `cairn-cli resolve weapons.tbl --mod mymod`
- **`found: no`** (exit code 1) means that nobody finds the file. **`found: unknown`** (exit code 4) means that no game
  folder is known, so nothing can be said about the game's files; give one with `--game-dir`. Files in the search folders
  are still shown.

### Convert files from the command line

`conversions` lists what a file converts to, with each target's options and their defaults. `convert` does it.

```
> cairn-cli conversions samples/atx/hazard_strip_00.tga
dds: DDS texture (.dds) (loses detail)
  format (choice): The pixel format. auto takes dxt1 for an opaque image, dxt1Alpha for cut-out alpha and dxt5 for smooth alpha. One of auto, dxt1, …
…

> cairn-cli convert samples/atx/hazard_strip_00.tga --to dds --out out
Wrote …/out/hazard_strip_00.dds (2872 bytes)
info     CLI010  hazard_strip_00.tga: Written as DXT1 (opaque), 64 x 64, 7 mip levels.
1 file, 2872 bytes.
```

**Options** are a JSON object. Those you leave out keep the defaults; the choices the app remembers are not used.

```
> cairn-cli convert samples/atx/hazard_strip_00.tga --to dds --out small --options '{"format":"dxt5","mips":"none"}'
```

That is the quoting of a Bash shell. Windows PowerShell 5.1 drops plain quotes: write `'{\"mips\":\"none\"}'`. In the
Command Prompt write `"{\"mips\":\"none\"}"`.

**Many files at once.** Give a folder, packfile or archive and either `--filter <pattern>` or `--entries <name>`
(repeated). All results go into one folder.

```
> cairn-cli convert samples/atx --filter * --to dds --out dds
Converted hazard_strip_00.tga
  Wrote …/dds/hazard_strip_00.dds (2872 bytes)
…
Skipped hazard_strip.atx: It converts to nothing in this build.
10 converted, 5 skipped, 0 failed: 10 files, 26672 bytes.
```

(In Bash, quote the pattern: `'*'`.) If one file fails, nothing is written; `--keep-going` writes the others.

**Other examples:**

| Job | Command |
|---|---|
| A character to glTF, for Blender | `cairn-cli convert samples/rfa/sample_figure.v3c --to gltf --out blender` |
| The glTF to a static mesh | `cairn-cli convert blender/sample_figure.gltf --to v3m --out prop` |
| The glTF to brushes for the level editor | `cairn-cli convert blender/sample_figure.gltf --to rfg --out prop` |
| All clips of a folder to glTF, on a character found in a search folder | `cairn-cli convert samples/rfa --filter *.rfa --to glb --out glb --search samples/rfa` |

Red Faction II packfile groups, PlayStation 2 packfiles, `.peg` packs, Alpine Faction cache packs and the N-Gage archive
work as the source too. For a Cube engine map outside its game's folder, name that game's install with `--install`.

### Extract entries

```
> cairn-cli extract mod.vpp --filter *.dds --out extracted
Wrote …/extracted/hazard_strip_00.dds (2872 bytes)
…
8 files, 22976 bytes.
```

An entry whose name is a path or a Windows device name is refused and reported, and the exit code is then 1; the other
entries are written.

### Change a table or animated texture

`write` changes a `.tbl` or `.atx`. First `read` it: that gives line numbers and the file's SHA-256, which `write` needs
as proof that you saw the current file.

```
> cairn-cli read mod/weapons.tbl --start 23 --count 3
   23  $Fire Wait:              0.25
   24  $Damage:                 18
   25  $Lifetime:               1.5
Lines 23-25 of 96. ANSI (Windows-1252), CRLF.
SHA-256 9c082ab6…

> cairn-cli write mod/weapons.tbl --if-hash 9c082ab6… --edits '[{"start":24,"count":1,"lines":["$Damage:                 20"]}]'
Changed …/mod/weapons.tbl (3140 bytes).
The original is in …/1-weapons.tbl
Note: Tables: names of files and of entries in other tables were not checked, because there is no game folder and no search folder. …
Findings before: errors 0, warnings 0, info 0; after: errors 0, warnings 0, info 0.
SHA-256 2c46aae2…
```

- With `--dry-run` it shows the lines that would change and writes nothing.
- The new text is checked first. When it adds an error, nothing is written:

```
Error: The new text adds 2 errors. Nothing was written. Correct it, or add --allow-errors. TBL108 (line 7): $Damage: is required here but missing. TBL103 (line 24): $Damag: is not a field the game reads in this entry. Did you mean $Damage:?
```

- `--text-file <file>` gives the whole new text instead, from a UTF-8 file. It also makes a new `.tbl` or `.atx`.
- `schema weapons` shows the sections and fields the game reads in `weapons.tbl`; `schema weapons --filter $Damage:`
  one field. `schema atx` shows the sections and keys of an `.atx`, with ranges, defaults and the Alpine Faction version.
- The file keeps its encoding and line endings.
- Keep the table's real file name. The checks go by it, so in a copy called `weapons_new.tbl` the fields are not checked,
  and only a note says so.
- In Windows PowerShell 5.1, `--edits` needs `\"` for each quote and `\u0020` for each space inside; for more than a word
  or two `--text-file` is easier.

A file inside a packfile is not changed in place: `extract` it, change the copy, and `pack` it again.

### Apply repairs

`fix` makes the repairs that `check` offers and that need no choice, for tables, animated textures, clips, meshes and
effects. Name a repair by its id, or all of a rule by its code.

```
> cairn-cli fix broken_example.atx --if-hash 60554700… --fix ATX005@broken_example.atx:16:10/0
Changed …/broken_example.atx (1158 bytes).
The original is in …/2-broken_example.atx
Fixed ATX005@broken_example.atx:16:10/0: Replace with "888_rgb"
…
Findings before: errors 5, warnings 7, info 2; after: errors 4, warnings 7, info 2.
SHA-256 97fc8215…
```

`--codes ATX006,ATX021` repairs every finding of those rules. A finding with several repairs needs `--fix` with the one
you want. `fix` checks the file again after each repair and writes nothing when a repair does not remove its problem or
adds an error.

### Build or change a packfile

`pack` makes a `.vpp` from files and folders. The packfile is checked first, and refused when it has an error.

```
> cairn-cli pack --out mod.vpp --add out/strip --add samples/rfa/sample_figure.v3c --add samples/rfa/sample_figure.tga
Created …/mod.vpp (10 entries, 69632 bytes).
Added hazard_strip_00.dds (2872 bytes) from …/out/strip/hazard_strip_00.dds
…
SHA-256 7336719c…
```

To change one, give the same file to `--base` and `--out`, with its SHA-256 (from `check` or `inspect`):

```
> cairn-cli pack --out mod.vpp --base mod.vpp --add mod/weapons.tbl --clash replace --if-hash 7336719c…
Changed …/mod.vpp (11 entries, 73728 bytes).
The original is in …/4-mod.vpp
Added weapons.tbl (3140 bytes) from …/mod/weapons.tbl
Kept hazard_strip_00.dds, …
SHA-256 4a6537a7…
```

- `--clash` says what happens when a name is there already: `fail` (the default), `replace` or `keep`.
- `--remove <name>` leaves an entry of the base out.
- Without `--base`, an existing `--out` is replaced by a packfile that holds only what you add.
- A folder is added with its sub-folders, but only the file names are kept: a packfile has no folders.

### Options for every command

| Option | What it does |
|---|---|
| `--json` | Prints one JSON object on standard output and nothing else (see [the JSON shapes](REFERENCE.md#command-line-output)). |
| `--max-chars <n>` | The most characters to print, 24,000 unless given. Longer lists are cut, and the output says so and how to narrow the result. `help` is never cut. |
| `--verbose` | The technical details of a failure, on standard error. |

Commands that look up assets also take:

| Option | What it does |
|---|---|
| `--game-dir <folder>` | The Red Faction folder, in place of the one in the settings. |
| `--mod <name>` | Looks files up as when the game is started with `-mod <name>`: the packfiles in `mods\<name>` of the game folder count too. |
| `--search <folder>` | A search folder (may be repeated). Those given replace the settings' search folders. |
| `--settings <file>` | Another settings file in place of the app's own. The game folder is then not looked for on this computer. |
| `--install <folder>` | The source game's install, for Cube engine maps (may be repeated). |

Some commands also take:

| Option | What it does |
|---|---|
| `--backup-dir <folder>` | For `write`, `fix` and `pack`: where originals are kept, in place of `%LOCALAPPDATA%\Cairn\cli-backups`. |
| `--codepage <number>` | For `read`, `inspect`, `check`, `write` and `fix`: the code page of an `.atx` that is not UTF-8, such as 1251. Without it, the one of this computer's regional settings. |

### How cairn-cli protects your files

There is no undo on the command line, so every write is guarded:

- **Proof that you saw the file.** `write`, `fix` and `pack` change an existing file only with `--if-hash` and its
  current SHA-256. If the file changed since, nothing is written. `--force` skips this.
- **A copy first.** The original goes into the backup folder as `<number>-<name>`, and the result names it. Cairn never
  deletes these copies; to undo a change, copy one back.
- **No replaced files by accident.** `convert` and `extract` write nothing when one of their files exists already, unless
  you add `--overwrite`. The file being converted is never overwritten.
- **Not in the game's folder.** Nothing is written inside a Red Faction install, except under `user_maps`. `mods` and
  `client_mods` are refused too: write the packfile elsewhere and copy it there yourself. Any folder that holds `RF.exe`
  or `tables.vpp` counts as an install, so do not keep a copy of `tables.vpp` in your work folder.
- **Checked before writing.** `write` refuses text that adds an error (`--allow-errors` overrides it), `fix` a repair that
  adds one, and `pack` a packfile the game could not use.
- **Whole files only.** A new file replaces the old one in one step once it is complete.
- **Read-only formats stay read-only.** No command writes levels (`.rfl`), or the formats of Red Faction II, the
  PlayStation 2 and N-Gage versions, or the Cube engine games.
- **A size limit.** `convert` stops above 1 GiB of output and `extract` above 4 GiB, unless `--max-output-bytes` says
  otherwise.
- **Try it first.** `--dry-run` does all the work and all the checks, reports what would happen, and writes nothing.

### Limitations (command line)

- Levels and group files are inspected and converted, but Cairn has no rules for them: `check` only says to use
  `glacier-cli lint`.
- `check` has no rules for glTF and OBJ files and only says so; convert them and check the result.
- Text is changed only in `.tbl` and `.atx` files.
- A packfile inside a packfile must be extracted before its entries can be used.
- Editing poses, retargeting, painting glyphs and everything else that needs a person's eye is in the app only.

## Troubleshooting and FAQ

### Game folder and libraries

**Cairn did not find my game, or found the wrong copy.** Open **Tools › Settings… › General**, press **Auto-detect**
or **Browse…** and pick the folder that holds `RF.exe`. The page says whether it looks like an install. See
[Game folder and search folders](#game-folder-and-search-folders).

**The Animations, Effects or Packfiles library is empty.** No game folder or search folder is set, or it is the wrong
one. Set it as above. After copying new files in, press the library's refresh button. The first library build after
setting the game folder reads every packfile and can take a while; later starts are quick.

### Missing files and textures

**A texture is grey or listed as missing.** Cairn finds files by name only, like the game. Check the spelling, then
put the file next to the file that uses it or in a search folder. For a mesh, **Locate the file…** on the problem
lets you pick it. For a level, see [Add a custom texture to a level](#add-a-custom-texture-to-a-level).

**A name longer than 31 characters.** The game cuts texture, sound and font names off after 31 characters (including
the extension), so the file is never found. Rename it and whatever uses it. In a packfile, the **File types** panel's
**Names longer than 31 characters** filter lists them.

**My change does not show in the game.** Check that the file's name matches exactly what the level, mesh or table
asks for; that your packfile is in a folder the game loads (sub-folders are not searched); and that a file of the same
name loaded later does not win. By default a level packfile cannot replace the game's own files, and only a mod can replace
`weapons.tbl` and similar tables. See [How the game finds your files](#how-the-game-finds-your-files).

**Can Cairn write DDS files?** Yes: in a packfile, **Packfile › Convert images to DDS…** (**Ctrl+Shift+D**). See
[Convert images to DDS](#convert-images-to-dds).

### Opening and saving

**A file opened read-only, or Save asks where to save.** One of these:

- It came from inside a packfile (from a library, for example). Cairn never writes back into a packfile that way. To
  change the file inside the packfile, open the packfile and use **Open in Cairn** on the entry (see
  [Edit a file and put it back](#edit-a-file-and-put-it-back)).
- It is an exporter or PS2 mesh: these open read-only. Use **Convert…**.
- It is a sound: sound tabs only play and convert.
- It is a level or group file, a Red Faction II animation or a Red Faction II packfile group: these open read-only.
  Use **Convert to**, or extract.
- It is an effect in an older format version: press **Convert** on its bar first (see
  [Edit an older effect](#edit-an-older-effect)).
- It could not be read: the reason is in **Problems**.

**Save As does not offer the game folder.** On purpose: that folder holds the game's own files, and the game does
not load loose files from it anyway. You can still browse to it yourself, but to use your work in the game, put it in
a packfile in the right folder (see
[Release a mod in a packfile](#release-a-mod-in-a-packfile)).

**A packfile will not save.** Its problems include an error (a name the game cannot use, two entries whose names
differ only in case, an added file that changed or vanished, or the packfile changed on disk). The list shows what
to fix; the [reference](REFERENCE.md#packfile-problem-codes) explains each code. If the packfile changed on disk,
press **Reload** on its bar first.

**"The system clipboard is busy" or the clipboard is unavailable.** Another program held the Windows clipboard.
What you copied still pastes inside Cairn; try again for other programs.

### Sounds and previews

**A sound does not play.** Check **Volume** on a sound tab and Windows' own volume. MP3 files play only in packfile
previews. A damaged file says why in **Problems**; the other sounds still play.

**An `.xm` says "The XM player (cairn-openmpt.dll) is missing from this installation".** The music player ships with
Cairn; install Cairn again (the portable build carries it inside the program).

**The preview differs from the game.** Previews follow the game's rules, but some things are approximations: texture
format simulation, effect particles under spacewarps and blending. The game is the final check.

### Animations and meshes

**"No preview mesh" or "No mesh in the library has N bones".** A clip needs a character with exactly its number of
bones. Set the game folder or add a folder holding the mesh, or pick any mesh in the **Preview mesh** box to see it
anyway (it will play wrongly).

**The timeline shows "Bone 0", "Bone 1"…** The preview mesh does not fit the clip, so there are no bone names, and
mirroring, conforming and pose editing are unavailable. Pick a mesh with the clip's bone count.

**There is no gizmo when I press W or E.** The badge at the bottom left says why: pose editing needs a fitting preview
mesh, the bind pose off and a bone selected. In a mesh tab, select a joint, sphere or prop point first.

**My edit changed the whole animation, not just this moment.** **Key** (auto-key) was off, so the drag edited every
frame. Undo, turn **Key** on and drag again. IK drags need **Key** on too.

**Pasted keys "found no bone here and were skipped".** Keys paste by bone name; the other clip is for another rig.
Use retarget instead (see [Retarget animations to another character](#retarget-animations-to-another-character)).

**Retarget: the character floats or sinks, or a limb is "fully stretched".** Use **Standing / locomotion** for anything
that stands and give both rigs a stand clip as **Reference clip**. A stretched limb means the target's limb is too
short to reach; try another preset, or fix the moment afterwards with IK.

**A talking face stops moving after retargeting or export.** Morph (vertex) animation only fits the mesh it was made
for; retargeting, glTF export and conforming drop it.

**glTF import: the animation is offset in time, or some bones do not move.** Change **Start at** in the import
options; map the missing bones in the **Bone map** tab, or rename them in Blender to match. REDUX reads only
`.gltf` with its `.bin`, not `.glb`. See [Import and export glTF](#import-and-export-gltf).

### Levels and group files

**Faces are drawn in a flat colour, or the toolbar says textures are missing.** Cairn could not find those textures
beside the level, in your search folders or in the game. For a level from a packfile, open it from that packfile so
its own textures are found. For a Red Faction II level, keep its `.peg` packs beside it, or open it from its
`.toc_group`.

**The preview asks before it builds.** The level has more triangles than the limit on **Tools › Settings… › Levels &
groups**. Press **Build the preview**, or raise the limit.

**I see the inside of rooms from outside, or walls vanish.** The game draws only the front of each face. Fly inside
(**V**), or turn on **Faces › Both sides of each face**.

**The group file from my model leaks or has holes when the level is built.** A mesh that is not closed should be a
detail brush. Convert again with **Solid when closed, else detail** or **Always detail brushes**; the report lists the
meshes that are not closed.

**Textures of a converted Red Faction II level are missing in Red Faction.** Translated names point at Red Faction
textures, and a few have no stock texture of that name. Convert with **Keep the Red Faction II names and textures**
and ship the `.tga` files written beside the output with your level.

### Cairn itself

**Cairn offered to recover files at start.** It closed with unsaved work last time. Restore what you want; **Not
now** keeps the copies for next time.

**A pane is gone.** **Ctrl+Shift+L** and **Ctrl+Shift+M** (or the **View** menu) show the left and bottom panes. Drag
the splitters to resize; sizes are remembered.

### Where Cairn keeps its files

| What | Where |
|---|---|
| Settings | `%APPDATA%\Cairn\settings.json` |
| Retarget profiles | `%APPDATA%\Cairn\profiles` |
| Recovery copies | `%LOCALAPPDATA%\Cairn\recovery` |
| Crash log | `%LOCALAPPDATA%\Cairn\crash.log` |
| Caches | `%LOCALAPPDATA%\Cairn` |
| Packfile work copies | `%LOCALAPPDATA%\Cairn\work` (or the folder set in **Settings › Packfiles**), deleted when the packfile closes |
| Originals of files `cairn-cli` changed | `%LOCALAPPDATA%\Cairn\cli-backups` (or `--backup-dir`), never deleted by Cairn |

To start over with default settings, close Cairn and delete `settings.json`; the next start sets everything up
again.

## Glossary

**Alpine Faction.** The community patch for Red Faction that practically every player runs. Cairn checks files
against what Alpine Faction does, and shows the first Alpine Faction version a feature needs where it matters.

**Alpha, alpha mask.** The transparency of an image's pixels. An animated texture can take its alpha from a separate
mask image.

**Animated texture (`.atx`).** Alpine Faction's text file that lists frame images and their timing (1.4.0+).

**Brush.** A solid shape the level editor builds a level from. A **solid** brush is cut into the level's rooms when
the level is built; a **detail** brush is drawn and collided with but not cut into rooms.

**Cache pack (`.cache`).** Alpine Faction's own store of data it fetched or built, such as the map browser's level
previews (`alpine_cache\map_thumbs.cache`). Cairn opens it read-only.

**CFL archive (`.cfl`).** The X-Forge archive Red Faction for N-Gage keeps every asset in (`redfaction.cfl`). Cairn
opens it read-only; its scenes are `.xff` files.

**Clip (`.rfa`).** One character animation: a walk, a reload, a death. Tables spell clips `.mvf`. Red Faction II's
animations are `.rfa` files too, in a version Red Faction cannot play; Cairn converts them.

**Character mesh (`.v3c`), static mesh (`.v3m`).** A model with a skeleton (characters), or without one (items,
props, level objects). Tables spell them `.vcm` and `.v3d`. The 3ds Max exporter's own source files also use
`.vcm` and `.v3d`, and the PS2 version and Red Faction II have `.rfc` and `.rfm`; Cairn converts them all.

**Compiled geometry.** The rooms and movers the level editor makes from the brushes when it builds a level, and what
the game draws. A level (`.rfl`) holds both its compiled geometry and its brushes.

**Entry.** One file inside a packfile.

**Frame time, frame rate.** How long each frame of an animated texture shows (`frame_time`, in the `.atx`), or how many
frames a bitmap or effect plays per second.

**Game folder.** The Red Faction install, the folder that holds `RF.exe`. Set under **Tools › Settings… › General**.

**Glyph.** The picture of one character in a font.

**Group file (`.rfg`).** Brushes and objects saved from the level editor, to be imported into another level. The game
never loads group files.

**Kerning pair.** A spacing correction applied when one particular character follows another.

**Level (`.rfl`).** A map the game loads: its compiled geometry, brushes, lights, objects and settings.

**Mip levels (mipmaps).** Smaller copies of a texture, each half the size of the one before, used for distant
surfaces.

**Mod (`mods` folder).** A set of packfiles in `mods\<name>`, loaded when the game starts with `-mod <name>`. A mod
may replace any stock file, tables included.

**OBJ (`.obj`).** Wavefront OBJ, a plain 3D exchange format most modelling tools read and write, with its materials
in a `.mtl` file.

**Packfile (`.vpp`).** The game's archive: a flat list of files with no folders. See
[How the game finds your files](#how-the-game-finds-your-files).

**PEG (`.peg`).** The texture pack of the PlayStation 2 version and of Red Faction II. Cairn converts its textures to
`.tga` and `.atx`.

**Problems.** Cairn's live checks of a file against what the game will do with it: **errors** the game cannot cope
with, **warnings** that probably do not do what you want, and **information**.

**Red Faction II packfile group (`.toc_group`).** Red Faction II's list of the files in one group, kept in one
`.packfile` or in loose files. Cairn opens it read-only.

**Search folders.** Extra folders where Cairn looks for the files your files name, after the file's own folder and
before the game. See [Game folder and search folders](#game-folder-and-search-folders).

**Search order.** The order Cairn looks for a file by name: the open file's own folder (or packfile), the search
folders, then the game.

**Stock.** The files that come with the game, as opposed to *modded* ones.

**Table (`.tbl`).** A text file that defines weapons, characters, items, sounds and more.

**`user_maps`.** The game folder's folder for levels: `user_maps\single` and `user_maps\multi` hold level packfiles,
and `user_maps\textures` holds the level editor's custom textures.

**Volition bitmap (`.vbm`).** Red Faction's own 16-bit image format, often animated.

**Work copy.** The temporary file Cairn extracts when you open a packfile entry in another program or in a Cairn tab;
saving it offers to update the packfile.

Terms for clips and meshes (bones, keys, ticks, states and actions, weights, retargeting) are explained in
[Animations and meshes](#animations-and-meshes-rfa-v3c-v3m).

## Keyboard shortcuts

These work in every tab. Each module adds its own; **Help › Keyboard Shortcuts** lists every one, grouped by
document type, and each chapter names the shortcuts of its tasks. The tab in front decides what a key does: a
module's shortcut (such as **Ctrl+Shift+M** for an animated texture's Problems panel) takes the place of a global one
while its tab is in front. Single keys without **Ctrl**, **Alt** or **Shift** are ignored while you type in a text
box. See [Help and keyboard shortcuts](#help-and-keyboard-shortcuts).

| Keys | Action |
|---|---|
| **Ctrl+O** | Open a file |
| **Ctrl+S** | Save |
| **Ctrl+Shift+S** | Save as |
| **Ctrl+W**, **Ctrl+F4** | Close the tab |
| **Ctrl+Shift+T** | Reopen the last closed tab |
| **Ctrl+Tab**, **Ctrl+Shift+Tab** | Next or previous tab |
| **Ctrl+PageDown**, **Ctrl+PageUp** | Next or previous tab |
| **Ctrl+Z** | Undo |
| **Ctrl+Y**, **Ctrl+Shift+Z** | Redo |
| **Ctrl+Shift+L** | Show or hide the left pane |
| **Ctrl+Shift+M** | Show or hide the bottom pane |
| **F1** | Help for the tab in front (keyboard shortcuts when no tab is open) |
| **Alt+F4** | Exit |

Shortcuts you will meet in several modules:

| Keys | Usually |
|---|---|
| **Space** | Play or pause |
| **F2** | Rename |
| **Del** | Remove or delete |
| **Ctrl+D** | Duplicate |
| **Ctrl+E** | Extract (packfiles), focus the source editor (animated textures) |
| **Ctrl+Shift+E** | Export or convert (sounds, bitmaps, font image sheets, levels) |
| **Ctrl+R** | Replace with an image (bitmap frames, font glyphs) |
| **Q**, **W**, **E**, **R** | Hide the gizmo, move, rotate, scale (animations, meshes, effects) |
| **Ctrl+F**, **Ctrl+H** | Find, find and replace |
