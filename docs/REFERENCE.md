# Cairn reference

The details behind the [usage guide](USAGE.md): formats, limits, problem codes, menus, settings and field tables.
Read the guide for how to do things; come here when you need the exact meaning of a column, an option or a code.

## Contents

- [Window and settings](#window-and-settings)
  - [Main menus](#main-menus) · [Settings pages](#settings-pages) · [File search order](#file-search-order) ·
    [File associations in detail](#file-associations-in-detail) · [Cairn's own files](#cairns-own-files) ·
    [Coming from the Workbenches](#coming-from-the-workbenches)
- [Animated textures (ATX)](#animated-textures-atx)
  - [ATX frames list and menus](#atx-frames-list-and-menus) ·
    [ATX preview, source editor and problems](#atx-preview-source-editor-and-problems) ·
    [ATX file format](#atx-file-format) ·
    [Animated texture problem codes](#animated-texture-problem-codes) · [ATX settings](#atx-settings)
- [Animations and meshes](#animations-and-meshes)
  - [Clip and mesh concepts](#clip-and-mesh-concepts) · [Clip and mesh tabs](#clip-and-mesh-tabs) ·
    [New Clip dialog](#new-clip-dialog) · [Animations library](#animations-library) ·
    [Animation viewport](#animation-viewport) · [Transport and layered preview](#transport-and-layered-preview) ·
    [Animation timeline](#animation-timeline) · [Clip, Bone and Key inspectors](#clip-bone-and-key-inspectors) ·
    [Pose editing tools](#pose-editing-tools) · [Clip tools](#clip-tools) ·
    [Versions and morph data](#versions-and-morph-data) · [Retarget dialog](#retarget-dialog) ·
    [Batch retarget](#batch-retarget) · [Mesh editing](#mesh-editing) ·
    [glTF options for clips and meshes](#gltf-options-for-clips-and-meshes) ·
    [OBJ options for meshes](#obj-options-for-meshes) ·
    [Exporter and PS2 mesh conversion](#exporter-and-ps2-mesh-conversion) ·
    [Red Faction II animation conversion](#red-faction-ii-animation-conversion) ·
    [Red Faction for N-Gage model conversion](#red-faction-for-n-gage-model-conversion) ·
    [Table usage panel](#table-usage-panel) ·
    [Clip and mesh problem codes](#clip-and-mesh-problem-codes) ·
    [Animations and meshes settings](#animations-and-meshes-settings) ·
    [Saving clips and meshes](#saving-clips-and-meshes) ·
    [Animations and meshes keyboard shortcuts](#animations-and-meshes-keyboard-shortcuts)
- [Effects (VFX)](#effects-vfx)
  - [Effect format primer](#effect-format-primer) · [Effect menu and outliner](#effect-menu-and-outliner) ·
    [Effect inspectors](#effect-inspectors) ·
    [Effect viewport, timeline and shortcuts](#effect-viewport-timeline-and-shortcuts) ·
    [Effect settings](#effect-settings) · [Effect glTF exchange](#effect-gltf-exchange) ·
    [Effect preview accuracy](#effect-preview-accuracy) · [Effect problem checks](#effect-problem-checks) ·
    [Red Faction II effects](#red-faction-ii-effects)
- [Packfiles (VPP)](#packfiles-vpp)
  - [Packfile menus and toolbars](#packfile-menus-and-toolbars) ·
    [Packfile file list columns and Info](#packfile-file-list-columns-and-info) ·
    [Packfile preview and details panes](#packfile-preview-and-details-panes) ·
    [Packfile bars and status bar](#packfile-bars-and-status-bar) ·
    [Packfile saving and extracting](#packfile-saving-and-extracting) ·
    [Packfile problem codes](#packfile-problem-codes) · [Packfile settings](#packfile-settings) ·
    [Packfile limits](#packfile-limits) · [DDS conversion options](#dds-conversion-options) ·
    [PEG conversion rules](#peg-conversion-rules) ·
    [Red Faction II packfile groups](#red-faction-ii-packfile-groups) ·
    [Alpine Faction cache packs](#alpine-faction-cache-packs) ·
    [Red Faction for N-Gage archives](#red-faction-for-n-gage-archives) ·
    [N-Gage particle systems and scenes](#n-gage-particle-systems-and-scenes) ·
    [PCX images and 8-bit text](#pcx-images-and-8-bit-text)
- [Tables (TBL)](#tables-tbl)
  - [Tables Cairn knows](#tables-cairn-knows) · [Table menus and shortcuts](#table-menus-and-shortcuts) ·
    [Table panels, status bar and settings](#table-panels-status-bar-and-settings) ·
    [How the game reads tables](#how-the-game-reads-tables) ·
    [Where the game accepts a table](#where-the-game-accepts-a-table) ·
    [Table problem codes](#table-problem-codes)
- [Fonts (VF)](#fonts-vf)
  - [Font toolbar and menu](#font-toolbar-and-menu) · [Font facts and status bar](#font-facts-and-status-bar) ·
    [Font pixel formats](#font-pixel-formats) · [How the game spaces text](#how-the-game-spaces-text) ·
    [Font image sheet format](#font-image-sheet-format) · [Font problem codes](#font-problem-codes)
- [Volition bitmaps (VBM)](#volition-bitmaps-vbm)
  - [Bitmap settings](#bitmap-settings) · [Bitmap facts](#bitmap-facts) ·
    [Bitmap menu and shortcuts](#bitmap-menu-and-shortcuts) ·
    [Bitmap pixel formats and versions](#bitmap-pixel-formats-and-versions) ·
    [Bitmap problem codes](#bitmap-problem-codes)
- [Sounds (VSE, VMU, WAV, OGG)](#sounds-vse-vmu-wav-ogg)
  - [Sound details pane](#sound-details-pane) · [PS2 sound formats](#ps2-sound-formats) ·
    [Sound conversion details](#sound-conversion-details) · [XM music](#xm-music) ·
    [Sound settings](#sound-settings) · [Sound problem codes](#sound-problem-codes)
- [Levels and groups (RFL, RFG)](#levels-and-groups-rfl-rfg)
  - [Level tabs and menu](#level-tabs-and-menu) · [Level preview](#level-preview) ·
    [Level convert window](#level-convert-window) · [Group files Cairn writes](#group-files-cairn-writes) ·
    [Red Faction II level options](#red-faction-ii-level-options) ·
    [Red Faction for N-Gage levels](#red-faction-for-n-gage-levels) ·
    [Cube engine maps](#cube-engine-maps) ·
    [Level conversion report codes](#level-conversion-report-codes) ·
    [Levels and groups settings](#levels-and-groups-settings)
- [Command-line reference](#command-line-reference)
  - [Command-line exit codes](#command-line-exit-codes) · [Command-line output](#command-line-output) ·
    [Findings and their ids](#findings-and-their-ids) · [Line edits for write](#line-edits-for-write) ·
    [How convert and extract name files](#how-convert-and-extract-name-files) ·
    [What pack refuses](#what-pack-refuses) · [Text encodings of tables and ATX](#text-encodings-of-tables-and-atx) ·
    [Command-line problem codes](#command-line-problem-codes)

## Window and settings

### Main menus

| Menu | Entries |
|---|---|
| **File** | **New** (one entry per kind of file Cairn creates), **Open…** (**Ctrl+O**), **Open Recent**, **Import**, **Export**, **Convert to** (every conversion for the tab in front, grouped by module, "(lossy)" where something is lost; hidden when there is none), **Save** (**Ctrl+S**), **Save As…** (**Ctrl+Shift+S**), **Save All**, **Close Tab** (**Ctrl+W**), **Close All Tabs**, **Reopen Closed Tab** (**Ctrl+Shift+T**), **Exit** (**Alt+F4**) |
| **Edit** | **Undo** (**Ctrl+Z**) and **Redo** (**Ctrl+Y**), named after the step, then the commands of the tab in front |
| Module menu | **Frames**, **Clip**, **Mesh**, **Effect**, **Packfile**, **Table**, **Font**, **Bitmap**, **Sound** or **Level**, while a file of that type is in front |
| **View** | **Left Pane** (**Ctrl+Shift+L**), **Bottom Pane** (**Ctrl+Shift+M**), **Theme** (System, Light, Dark), then the tab's own view commands |
| **Tools** | **Settings…**, **File Associations…** |
| **Help** | One group per module with its topics, **Keyboard Shortcuts**, **About Cairn**. **F1** opens the topic for the tab in front (shown beside it in the menu), or the shortcut list |

The toolbar has **New** (a split button listing every kind of file), **Open**, **Save**, **Undo**, **Redo**, the pane
toggles and the buttons of the module in front.

The tab strip ends with a button listing every open tab (the one in front ticked) and **+** (**Open…**). Tabs that do
not fit the window scroll in one row, with an arrow at each end while tabs are out of sight and the mouse wheel over the
strip, or wrap onto several rows (**Document tabs** below). Right-clicking a tab offers **Close** (**Ctrl+W**),
**Close Others**, **Close Tabs to the Right** and **Close All**; closing several tabs asks once about every unsaved
file. A middle-click closes a tab. **Ctrl+Tab** / **Ctrl+Shift+Tab** and **Ctrl+PageDown** / **Ctrl+PageUp** move to
the next / previous tab.

### Settings pages

**Tools › Settings…** has a **General** page, a **File associations** page and one page per module.

| General page section | Settings |
|---|---|
| **Appearance** | **Follow Windows**, **Light**, **Dark**. The theme changes as you pick it; **Cancel** puts the old one back. |
| **Document tabs** | What happens when the open tabs do not fit the window: **One scrolling row** (the default; arrows at its ends and the mouse wheel scroll it, and the tab in front is always scrolled into sight) or **Several rows** (the tabs wrap onto as many rows as they need). |
| **3D viewport mouse** | **Orbit** and **Fly mode**, each with **Invert horizontal** and **Invert vertical**: reverse the left-drag orbit of every 3D preview, and the level preview's fly-mode mouse look, along either axis. Panning is not affected. Off at first. |
| **Red Faction folder** | The game folder, **Auto-detect** (from Alpine Faction's or Dash Faction's settings), **Browse…**. The page says whether the folder looks like an install. |
| **Search folders** | Extra folders searched for referenced files, in order: **Add…**, **Remove**, **Move up**, **Move down**. |

Module pages: **Animated textures**, **Animations and meshes**, **Effects**, **Packfiles**, **Tables**, **Volition
bitmaps**, **Sounds** and **Levels & groups**; each chapter of the guide describes its own.

### File search order

For previews and checks, Cairn finds a file a document names (a texture, mesh, clip, table) by its bare name, in
this order. Loose files count here so you can preview work in progress, but the game itself loads assets only from
packfiles (see [How the game finds your files](USAGE.md#how-the-game-finds-your-files)).

1. the open file's own folder, or for a file inside a packfile, that packfile;
2. the search folders, in their order: loose files first, then any `.vpp` directly in the folder;
3. the packfiles the game loads from its own folder;
4. loose files in `user_maps\textures`, `user_maps\projects`, `user_maps\single` and `user_maps\multi`;
5. the packfiles the game loads from `user_maps\projects`, `user_maps\single` and `user_maps\multi`;
6. packfiles in these folders that the game does not load, such as a renamed copy of a stock packfile.

When several of the game's packfiles hold the name, Cairn finds the copy the game uses: the last one loaded, without
letting `user_maps` replace the game's own files (the launcher option that allows it is taken as off). When one packfile
holds the name twice, the last entry counts. Cairn does not look in `client_mods` or `mods`.

A texture name also finds the other formats the game would take in its place: `.atx`, `.dds`, `.png`, `.jpg`,
`.jpeg`, `.vbm`, `.tga`, `.pcx` (in that order of preference). Clip names written `.mvf` find the `.rfa`; mesh names written
`.v3d` or `.vcm` find the `.v3m` or `.v3c`.

The **Packfiles** browser lists the game folder's packfiles, its `user_maps` folders, each folder of `mods` that holds
packfiles (only the files directly inside it) and your search folders. A packfile that sits in two of these is listed
once, in the first group.

### File associations in detail

The **File associations** page lists one row per file type Cairn opens, grouped by module and including `.vpp`
packfiles:

- **Type** and **Description**: the extension and what it is.
- **Opens now with**: the program Windows opens the type with now (its tooltip says where Windows got it).
- **Open with Cairn**: tick to make Cairn open the type from Explorer; untick to give it back to the program Cairn
  replaced. **Select all** and **Select none** change every row; general formats such as `.wav`, `.ogg`, `.xm` and
  `.cache` are left out of **Select all**. A `.xff` opened from Explorer goes to the Meshes or the Levels module by
  what the file holds.

Nothing changes until **OK**, and then only the rows you changed. Changes apply to your Windows account and need no
administrator rights. A type whose default you chose in Windows yourself is protected: Cairn adds itself to the
type's **Open with** list, and **Choose default…** opens Windows' chooser (or use Windows Settings › Apps › Default
apps). **Remove old RFA/ATX Workbench associations…** removes only what those apps registered for your account; it
asks first and acts at once.

### Cairn's own files

| What | Where |
|---|---|
| Settings | `%APPDATA%\Cairn\settings.json` |
| Retarget profiles | `%APPDATA%\Cairn\profiles` |
| Recovery copies (every 30 seconds while a file has unsaved changes) | `%LOCALAPPDATA%\Cairn\recovery` |
| Crash log | `%LOCALAPPDATA%\Cairn\crash.log` |
| Caches (such as the library index) | `%LOCALAPPDATA%\Cairn` |
| Packfile work copies | `%LOCALAPPDATA%\Cairn\work`, or the folder on the **Packfiles** settings page; one sub-folder per open packfile, deleted when it closes |
| Originals of files `cairn-cli` changed | `%LOCALAPPDATA%\Cairn\cli-backups`, or the folder of `--backup-dir`; never deleted by Cairn |

If a second copy of Cairn runs (when opening a file could not reach the first), both use the same recovery folder.

### Coming from the Workbenches

On its first start (while Cairn has no `settings.json`), Cairn imports the theme, game folder, search folders and
recent files of ATX Workbench and RFA Workbench, RFA Workbench's other preferences and its retarget profiles. The old
apps' files are only read, so both keep working.

What moved:

- **File › New** has one entry per document type.
- Module menus appear only while a document of their type is in front, between **Edit** and **View**: **Frames** for
  an animated texture, **Clip** for a clip, **Mesh** for a mesh (and **Effect**, **Packfile**, **Table**, **Font**,
  **Bitmap**, **Sound** for the other modules).
- Importers and exporters are under **File › Import** and **File › Export**.
- One settings dialog, **Tools › Settings…**, with a shared **General** page and a page per module.
- File associations are a page of the settings dialog, with a check box per type.

## Animated textures (ATX)

### ATX frames list and menus

**Frames list.** Thumbnails of every frame in order. Multi-select with **Ctrl** and **Shift**; drag to reorder.
Right-click: **Add Frames** (**Browse…**, **From VPP…**), **Rename…** (**F2**), **Edit frame time…**, **Locate
File…**, **Cut** / **Copy** / **Paste** (**Ctrl+X** / **Ctrl+C** / **Ctrl+V**, also in the Edit menu as **Cut
Frames**, **Copy Frames**, **Paste Frames**), **Duplicate** (**Ctrl+D**), **Remove** (**Del**), **Move up** / **Move
down**, **Reverse selection**, **Sort selection by name**.

**Frames menu.** **Add Frames** (**Browse…** (**Insert**), **From VPP…** (**Ctrl+Shift+V**)), **Add Sequence…**,
**Locate File…**, **Duplicate**, **Remove**, **Move Up** (**Alt+Up**), **Move Down** (**Alt+Down**), **Reverse
Selection**, **Sort Selection by Name**, **Select All Frames** (**Ctrl+A**), **Bulk Frame Timing…** (**Ctrl+T**).

**Import and export.** **File › Import › Import VBM…** (**Ctrl+Shift+I**) and **Import VBM from VPP…** write a
`.vbm`'s frames as images and open an `.atx` that lists them.

**Bulk Frame Timing.** Set, clear, scale, offset, distribute or ramp the timing of the selected frames, with the
timing before and after; one undo step.

### ATX preview, source editor and problems

**Preview.** Plays the animation by the game's playback rules with the alpha mask, the alpha cutoff, the tint, the detail
texture, bumps, highlights and the glow applied. **View › Play / Pause Preview** (**Space**). Options: **Format** (an
approximation of the game's texture conversion), **Tile** (three tiles across and down with the file's wrapping and
scroll; on by itself when the file sets a wrap or scroll key), **Detail** (shows or hides the detail texture), **Alpha**
(alpha only), **Light** (how bright the surface is) and **Start over** (begins again as when a level loads, on another
frame with `random_start`). With `[normal]` or `[specular]`, dragging on the picture moves the lamp (with the right
mouse button when the picture is larger than the pane), and **Reset light** puts it back.

**Settings form.** The `[header]` settings, then a group each for **Rendering** (`[render]`), **Normal map** (`[normal]`),
**Glow map** (`[glow]`), **Specular highlights** (`[specular]`), **Height map** (`[height]`) and **Detail texture**
(`[detail]`), closed until opened; their headings sum up what the file sets. A setting put back to its default is taken
out of the file. **The file has a [specular] section** writes that section with nothing in it, or removes it. A colour is
typed as six hexadecimal digits; an empty field puts it back to its default.

**Source editor.** Syntax highlighting, completion, hover documentation for every section and key, a sample of a colour
under the pointer, **Edit › Find…**
(**Ctrl+F**), **Edit › Find and Replace…** (**Ctrl+H**), **Edit › Toggle Comment** (**Ctrl+/**). **View › Focus Source
Editor** (**Ctrl+E**) moves the keyboard focus to it. Right-click a problem in the text for its quick fixes.

**Problems panel.** **View › Problems Panel** (**Ctrl+Shift+M**). Live checks: missing images, frames that do not match
frame 0, bad alpha masks, unknown tokens, names too long for the game, and more. Every entry says what is wrong and
how to fix it; most have a one-click fix. A file with errors asks once before it is saved.

**Where frames are found.** By bare name: the `.atx` file's folder (or its packfile), the search folders, then the
game's packfiles and its `user_maps\textures`, `user_maps\projects`, `user_maps\single` and `user_maps\multi` folders.

**Help.** **Help › Animated textures › ATX format reference** documents every keyword.

### ATX file format

An `.atx` is a TOML text file (Alpine Faction 1.4.0+). Keys are case-sensitive; texts from a fixed set are not. A key
that is left out has its default. `cairn-cli schema atx` prints the same list. The **Since** column names the first
Alpine Faction version with the key where that is later than 1.4.0; earlier versions ignore the key.

**`[header]`** (optional): the whole texture.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `frame_time` | whole number | 1 or more, ms | 100 | | How long each frame is shown. |
| `animation_mode` | whole number | 0 Static, 1 Ping-Pong, 2 Loop, 3 Play Once, 4 Random | 0 | Random: 1.6.0 | How the frames advance. Before 1.6.0, 4 counts as Static. |
| `initially_on` | true or false | | true | | Whether it plays when the level loads. |
| `random_start` | true or false | | false | 1.6.0 | Starts on a frame picked at random at each load. No effect with Play Once. |
| `format` | text | `565`, `4444`, `1555`, `888`, `8888`, or with `_rgb` / `_argb` | the frames' own | | The pixel format frames are converted to. Not for DXT frames. |
| `alpha_mask` | text | an image name, 31 characters at most | none | | An 8-bit image used as the transparency of every frame. |
| `material` | text | `default`, `rock`, `metal`, `flesh`, `water`, `lava`, `solid`, `sand`, `ice`, `glass` | from the texture's name | | The surface for footsteps and impacts. |

**`[render]`** (optional, 1.6.0): how the texture is drawn.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `wrap_u` | text | `repeat`, `clamp`, `mirror` | `repeat` | 1.6.0 | What shows past the left and right edges. |
| `wrap_v` | text | `repeat`, `clamp`, `mirror` | `repeat` | 1.6.0 | What shows past the top and bottom edges. |
| `filter` | text | `default`, `nearest` | `default` | 1.6.0 | `nearest` keeps the pixels sharp up close; `default` follows the player's settings. |
| `scroll_u` | number | -100 to 100, tiles per second | 0 | 1.6.0 | Slides the picture left, or right when negative. |
| `scroll_v` | number | -100 to 100, tiles per second | 0 | 1.6.0 | Slides the picture up, or down when negative. |
| `self_illumination` | number | 0 to 1 | 0 | 1.6.0 | The least light the texture is drawn with. |
| `alpha_test` | number | 0 to 1 | 0 (off) | 1.6.0 | Parts with less alpha than this are not drawn. |
| `color` | text | a colour, such as `FF8000` | `FFFFFF` | 1.6.0 | Multiplies the texture's colours, not its transparency, glow or highlights. |

A colour is six hexadecimal digits in quotes, two each for red, green and blue, with no `#` in front.

**`[normal]`** (optional, 1.6.0): a normal map, whose bumps light brings out.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `texture` | text | an image name, 31 characters at most, not an `.atx` | required unless `enabled` is false | 1.6.0 | The map: red is right, green up, blue out of the surface; all three are read. Without a usable name the section is left out. |
| `strength` | number | 0 to 8 | 1 | 1.6.0 | How deep the bumps look. 0 is flat. |
| `enabled` | true or false | | true | 1.6.0 | `false` also turns off the bumps the game would add by itself. |

**`[glow]`** (optional, 1.6.0): a glow map, added to the lit surface.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `texture` | text | an image name, 31 characters at most, not an `.atx` | required unless `enabled` is false | 1.6.0 | The map; black does not glow. Without a usable name the section is left out. |
| `strength` | number | 0 to 8 | 1 | 1.6.0 | How brightly it glows. |
| `color` | text | a colour | `FFFFFF` | 1.6.0 | Multiplies the map. |
| `pulse_speed` | number | 0 to 20, cycles per second | 0 (steady) | 1.6.0 | How often the glow goes from `color` to `pulse_color` and back. |
| `pulse_color` | text | a colour | `000000` | 1.6.0 | The other end of the pulse, reached halfway through. |
| `enabled` | true or false | | true | 1.6.0 | `false` turns the glow off. |

**`[specular]`** (optional, 1.6.0): highlights where lights shine on the surface. The section may be empty: the whole
surface then shines evenly.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `texture` | text | an image name, 31 characters at most, not an `.atx` | none (shines evenly) | 1.6.0 | Where it shines: red channel, white fully. With an unusable or empty name the section is left out. |
| `strength` | number | 0 to 8 | 1 | 1.6.0 | How bright the highlights are. |
| `gloss` | number | 1 to 128 | 20 | 1.6.0 | The higher, the smaller and sharper the highlights. |
| `enabled` | true or false | | true | 1.6.0 | `false` turns the highlights off. |

**`[height]`** (optional, 1.6.0): a height map, which makes the surface look carved.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `texture` | text | an image name, 31 characters at most, not an `.atx` | required unless `enabled` is false | 1.6.0 | The map: red channel, white is the surface and black the deepest. Without a usable name the section is left out. |
| `scale` | number | 0 to 0.25 | 0.04 | 1.6.0 | How deep black is, as a part of the shorter side of one texture repeat. |
| `enabled` | true or false | | true | 1.6.0 | `false` turns the depth off. |

**`[detail]`** (optional, 1.5.0): a second texture tiled finely over this one up close.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `texture` | text | an image name, 31 characters at most, not an `.atx` | required unless `enabled` is false | 1.5.0 | The greyscale detail image. Without a usable name the section is left out. |
| `scale` | number | 0.01 to 1024 | 8 | 1.5.0 | How often it repeats across this texture's width. |
| `strength` | number | 0 to 8 | 1 | 1.5.0 | How strongly it shows. |
| `enabled` | true or false | | true | 1.5.0 | `false` also turns off the detail the game would add by itself. |

**`[[frame]]`** (one or more): the frames in playing order.

| Key | Type | Values | Default | Since | What it does |
|---|---|---|---|---|---|
| `file` | text | an image name, 31 characters at most, not an `.atx` | required | | The frame's image. |
| `frame_time` | whole number | 1 or more, ms | the texture's | | How long this frame is shown. |
| `material` | text | as in `[header]` | the texture's | | The surface while this frame shows. |

All sections but `[header]` and `[[frame]]` take effect with Alpine Faction's Direct3D 11 renderer. A number outside its
range counts as the nearest limit. The images of `[normal]`, `[glow]`, `[specular]`, `[height]` and `[detail]` can have any
size, and need names that no `.atx` file has.

Where the preview differs from the game:

- One white lamp in front of the texture and some even light stand in for the lights of the level, and only when the file
  has bumps or highlights. The surface is seen straight on.
- It does not draw the height map.
- It does not fade the detail texture with distance, or soften highlights far away.
- It follows the wrap and scroll keys for textures of any size, while the game can leave them out for a texture whose
  sides are not powers of two.

### Animated texture problem codes

| Code | Kind | Problem | What to do |
|---|---|---|---|
| ATX001 | Error | The file is not valid TOML, so the game refuses to load the texture. | Look for a missing quote or `=`, or a key written twice in one section. |
| ATX002 | Error | There are no frames. | Add at least one `[[frame]]` section with a `file = "name.tga"` line. |
| ATX003 | Error | A frame names no image. | Give every `[[frame]]` a `file` line. |
| ATX004 | Error | A frame or the alpha mask points at another `.atx`. | Name an image file. |
| ATX005 | Error | An unknown pixel format. | Use one the message lists, or remove the line to keep the frames' own format. |
| ATX006 | Error | An unknown surface material. | Use one the message lists. |
| ATX007 | Error / Warning | A section written in the wrong form: a wrong header is ignored (warning), a wrong frame list stops the texture from loading (error). | Write one `[header]` section (and one of each other kind that is used, such as `[render]`), and each frame as its own `[[frame]]` section. |
| ATX008 | Error | A frame or the alpha mask has the `.atx` file's own name, extension aside. The game mixes the two up and the texture can break. | Give the image another name. |
| ATX010 | Warning | A frame's image was not found. | Put it next to the `.atx` or in a search folder. The game cannot load the texture until it finds every frame. |
| ATX011 | Error | A frame differs from frame 0 in width, height, pixel format or mip count (a warning when that is not certain). | Export every frame with the same settings and file type: with power-of-two sizes a TGA gets mip levels and a PNG or JPG does not. |
| ATX012 | Warning | The alpha mask was not found. | Put it next to the `.atx` or in a search folder. |
| ATX013 | Error | The alpha mask does not have the size and mip levels of frame 0 (a warning when that is not certain). | Export it to match. |
| ATX014 | Error | The alpha mask is not 8-bit. | Export it as an 8-bit greyscale or paletted TGA or VBM. |
| ATX015 | Error | `format` or `alpha_mask` on frames the game cannot transform. | Remove the line, or export the frames as uncompressed images. |
| ATX016 | Warning | An image cannot be read. | Export it again. |
| ATX017 | Warning | The detail texture was not found. The texture loads without it. | Put it next to the `.atx` or in a search folder. |
| ATX018 | Warning | A normal, glow, specular or height map was not found. The texture loads without what it adds. | Put it next to the `.atx` or in a search folder. |
| ATX019 | Warning | A map or detail texture has the name of an `.atx`, this file included. The game finds that first and cannot use it, so the section does nothing. | Give the image a name that no `.atx` has. |
| ATX020 | Warning | A value of the wrong type. | Write it as the message says. |
| ATX021 | Warning | A frame time below 1 ms; the game uses 1 ms. | Use 1 or more; 50 to 150 suits most animated textures. |
| ATX022 | Warning | An unknown animation mode; the game falls back to Static. | 0 Static, 1 Ping-Pong, 2 Loop, 3 Play Once, 4 Random. |
| ATX023 | Warning | An unknown setting, which the game ignores. | Correct the name, move the line to the section it belongs in, or remove it. |
| ATX024 | Warning | A setting or section outside the format, which the game ignores. | Remove it, or move it into the section it belongs in. Section names are in small letters. |
| ATX026 | Warning | An image name with a folder in it. | Use only the file name. |
| ATX027 | Error / Warning | A name of more than 31 characters: with a frame or alpha mask the game refuses to load the texture (error); of the `.atx` file's own name, extension included, it keeps only the start (warning). | Rename the file to 31 characters or fewer, and update the lines that use it. |
| ATX028 | Warning | An image type the game does not load. | Use one the message lists. |
| ATX030 | Info | `initially_on` on a Static texture. | Remove the line, or choose another mode. |
| ATX031 | Info | An animation of a single frame. | Add frames, or set the mode to Static. |
| ATX033 | Info | A frame time that repeats the texture's. | Remove the line. |
| ATX034 | Info | A material that repeats the texture's. | Remove the line. |
| ATX035 | Info | An alpha mask makes the game use a format with transparency. | Nothing; it can take more memory. |
| ATX036 | Info | An alpha mask reduced to on or off by the 1555 format. | Use 4444 or 8888 for soft edges. |
| ATX037 | Info | An empty value, which counts as not set. | Remove the line or fill it in. |
| ATX038 | Info | `random_start` without an effect: with Play Once, or a single frame. | Remove the line. |
| ATX039 | Info | A setting written at its default. | Remove the line. |
| ATX040 | Warning | A number outside its range; the game uses the nearest limit. | Write a number in the range the message gives. |
| ATX041 | Warning | A number the game cannot use, such as `nan` or `inf`; it uses the default. | Write an ordinary number, or remove the line. |
| ATX042 | Warning | An unknown `wrap_u`, `wrap_v` or `filter` value; the game uses the default. | Use one the message lists. |
| ATX043 | Warning | A `[detail]` section the game leaves out: no image, an `.atx`, or a name over 31 characters. The texture loads without it. | Name an image file, or write `enabled = false`. |
| ATX044 | Warning | A `[normal]`, `[glow]`, `[specular]` or `[height]` section the game leaves out: no image, an `.atx`, or a name over 31 characters. The texture loads without it. | Name an image file, or write `enabled = false`. `[specular]` may have no `texture` line, but not an empty one. |
| ATX045 | Warning | A colour that is not six hexadecimal digits in quotes; the game uses the default. | Write it like `"FF8000"`, with no `#`. |
| ATX046 | Warning | A frame, alpha mask or map with a file of the same name and an earlier type (`.dds`, `.png`, `.jpg`, `.jpeg`, `.vbm`), which the game loads instead. | Name that file, or remove or rename it. |
| ATX047 | Warning | A detail texture that is almost black, below 1/64 on average, which the game does not use. | Use a greyscale image around middle grey. |
| ATX050 | Info | A texture that scrolls on an axis set to clamp: it slides off the face. | Use `repeat` or `mirror` on that axis. |
| ATX051 | Info | `alpha_test` on frames without transparency. | Use images with an alpha channel, add an `alpha_mask`, or remove the line. |
| ATX052 | Info | A `scale` in `[detail]` that is not a whole number, on a texture that scrolls: the detail jumps. | Use a whole number. |
| ATX053 | Info | `pulse_color` on a glow that does not pulse. | Set `pulse_speed`, or remove the line. |
| ATX054 | Info | A `scale` in `[height]` above 0.1: layers can show at an angle. | Try a smaller one. |
| ATX055 | Info | A `strength` in `[specular]` of 1 or more, which is also the default: highlights can wash out a bright texture. | Start from 0.3 to 0.7. |
| ATX056 | Info | A normal map whose average colour is far from (128, 128, 255): it may be an ordinary picture, or have only two channels or be in object space, which the game does not read. | Use a tangent-space map with all three channels. |

### ATX settings

**Tools › Settings… › Animated textures**:

| Setting | What it does |
|---|---|
| New files | **Minimal** (just the settings a new texture needs) or **With explanatory comments** (a comment above each). |
| Preview background | **Checkerboard**, **Black**, **White** or **Custom colour** (such as `#202020`). |

## Animations and meshes

Every window, option and problem code of the animation and mesh module. The walk-throughs are in the guide's
[Animations and meshes](USAGE.md#animations-and-meshes-rfa-v3c-v3m) chapter.

### Clip and mesh concepts

**Clip.** One animation file (`.rfa`). It holds one *track* per bone of the character it is made for. The tables
spell clips `.mvf` (`ult2_walk.mvf` in a table is `ult2_walk.rfa` on disk).

**Mesh, skeleton, bone index.** A character mesh (`.v3c`, spelt `.vcm` in the tables) has a skeleton of up to 50
bones, each with a number, its *index*. A clip does not store bone names: track 0 drives bone 0, track 1 drives
bone 1, and so on. So a clip only plays correctly on a mesh with exactly the same number of bones in the same
order. Cairn shows bone names by borrowing them from the mesh you preview the clip on. Meshes that share one
skeleton form a *skeleton family*.

**Static mesh.** A `.v3m` (spelt `.v3d` in the tables): items, props, level objects. No skeleton; Cairn opens it
read-only.

**Preview mesh / preview clip.** A clip tab plays its clip on a *preview mesh* you pick; a mesh tab plays a
*preview clip* you pick. Neither is saved into the file.

**Key, rotation key, position key.** Clips store poses at chosen moments, *keys*, and the game fills in between.
A *rotation key* says how a bone is turned relative to its parent; a *position key* says where the bone sits
relative to its parent (which sets the bone's length). Every bone needs position keys, or it collapses onto its
parent's joint.

**Tick, frame, start and end.** Clip time is counted in *ticks*, 4800 per second. Cairn shows *frames* of 160
ticks (30 per second) by default; stock clips start at frame 1 (tick 160). A clip plays from its *start* time to
its *end* time. Change the unit by clicking the time readout or in Settings.

**State and action.** The tables give each character named slots. A *state* is a base animation that loops (stand,
walk, run, crouch, seated in a jeep). An *action* is a one-off played on top (fire, reload, flinch, death). States
and actions use the same file format; they differ in how the game uses weights and ramps.

**Weight.** Every bone track has a weight from 0 to 10. When a clip plays as an action, a bone with weight 10
replaces the state completely on that bone, 5 shares it half and half, and 0 leaves it to the state. That is how an
upper-body reload plays over a walk: the arms are at 10, the legs at 0.

**Ramp in and ramp out.** When a clip plays as an action, its weights fade in from zero over the *ramp in* time
after the start, and fade out over the *ramp out* time before the end. States ignore ramps.

**Ease.** Each rotation key can *ease in* (arrive gently) and *ease out* (leave gently), from 0 % (linear) to
100 %.

**Control points.** Between two position keys the bone moves along a smooth curve; the two *control points* of each
key shape that curve.

**Bind pose and rest pose.** The *bind pose* is the pose the mesh's skin was attached to the skeleton in, stored in
the mesh. Retargeting talks about a *rest pose*: the pose each skeleton is measured from, ideally a T-pose.

**LOD (level of detail).** A mesh can hold up to three versions of its geometry, from most detailed (LOD 0) to
least; the game switches by camera distance.

**Prop point.** A named point on the mesh, usually following a bone, where the game attaches things: a held weapon,
a muzzle flash, a thruster.

**Collision sphere.** A named sphere following a bone, used for hit detection and collisions (`head`, `torso`…). The
tables refer to them by name.

**Morph data (vertex animation).** Some clips also move individual vertices of the one mesh they were made for,
mostly talking faces. It only fits that mesh; it plays on LOD 0 only.

**Retarget.** Transferring a clip from one skeleton onto a different one (another character type), keeping the
motion but giving it the target's proportions.

**IK (inverse kinematics).** Instead of turning the shoulder and elbow yourself, you say where the hand should be
and the arm bends to reach it. Cairn uses two-bone IK on arms (upper arm, forearm, hand) and legs (thigh, shin,
foot).

### Clip and mesh tabs

**Window parts.** With a clip or mesh in front, the menu bar gains **Clip** and **Mesh** menus. The left pane holds
the **Animations** library, the centre the viewport with the preview picker in its header and the transport under
it, the right the inspector (**Clip**, **Bone** and **Key** tabs for a clip, **Structure** for a mesh), and the
bottom panel the **Timeline**, **Problems** and **Table usage** tabs. The status bar shows the error and warning
counts (click to show Problems), messages, the bone count, the clip's duration, the playhead time and the playback
speed.

**Opening files.** **File › Open…** (**Ctrl+O**, or the **+** at the end of the tab strip) opens `.rfa`, `.v3c` and
`.v3m` files, several at once, and the exporter and PS2 meshes (`.v3d`, `.vcm`, `.rfm`, `.rfc`). You can also drop
files on the window, open them from the library or **File › Open Recent**, double-click them in Explorer once the
file association is set, or pass them on the command line. Opening or dropping a `.gltf` or `.glb` starts a glTF
import instead (the Open dialog also lists them on their own under **glTF to import**).

**Kinds of tab.**

- A **clip tab** (`.rfa`) has the **Preview mesh** picker in the viewport header, the transport, the **Clip**,
  **Bone** and **Key** inspector tabs, and uses the **Timeline**.
- A **mesh tab** (`.v3c`) has the **Preview clip** picker (with a **Bind pose** entry for no clip) and the
  **Structure** inspector tab. You can watch clips on it but not edit them there; open the clip in its own tab.
- A **static mesh tab** (`.v3m`) has the **Structure** inspector tab and no transport. It is edited as a `.v3c` is,
  except that it has no bones (see [Mesh editing](#mesh-editing)).
- An **exporter or PS2 mesh tab** shows the converted mesh, read-only, with a **Convert…** banner; see
  [Exporter and PS2 mesh conversion](#exporter-and-ps2-mesh-conversion).

**The preview mesh picker** (clip tabs) lists sources under headings: the clip's own packfile ("This packfile ·
name", a tab opened with **Open in Cairn**), the other open packfiles ("Open packfile · name"), then the library
("Library"; no heading when it is the only source). A packfile's characters with the clip's bone count come first.
From the library it lists the meshes the tables play the clip on first ("tables"), then meshes with the same bone
count, then the rest marked "does not fit". A Red Faction clip is never offered a Red Faction II character; a Red
Faction II clip gets the Red Faction II characters with its bone count, ranked as described under
[the preview character](#red-faction-ii-animation-conversion) (the note gives the fit in mm), and the library's Red
Faction meshes only with **Other game** ticked. **Clip › Choose Preview Mesh…** opens it. Your choice
is remembered for that clip. If the bone counts differ, the viewport says so. When you open a clip, Cairn picks: the
mesh you picked for that clip before, else one the tables play it on, else the mesh you last used for clips with
that many bones, else any mesh with the same bone count.

**The preview clip picker** (mesh tabs) lists **Bind pose**, then `<mesh>_walk.rfa` beside the mesh with its bone
count ("Beside this file"; a converted N-Gage character's clip), then the clips of the open packfiles (the mesh's own
first) with its bone count, then the library's: the tables' clips for this mesh, then every clip with the same bone
count. Only clips of the mesh's game are listed; a Red Faction II character's are ranked by fit (worked out in the
background the first time). **Mesh › Choose Preview Clip…** opens it (it needs a mesh with bones). When you open a
mesh, Cairn plays the clip beside it, else the mesh's stand clip. A mesh whose skeleton no mesh of the library or an
open packfile shares, and that the tables give no clips, plays only a clip of its own packfile, else starts in the
bind pose, as clips match bones by index and one that merely has as many bones scatters the parts (a Red Faction II
character always starts in the bind pose).

**Banners** at the top of a tab:

- "This file changed on disk while you were editing it." with **Reload** (throw away your changes) and **Keep
  mine**.
- "The file this tab came from was deleted or renamed on disk." with **Keep editing**.
- For a file from an archive: which `.vpp` it came from, and that Save asks where to write a copy.

**Edit menu** (with a clip or mesh in front).

- **Undo** (**Ctrl+Z**) and **Redo** (**Ctrl+Y**, or **Ctrl+Shift+Z**) name the step they act on ("Undo Set ramp
  in").
- **Select All Bones** and **Clear Bone Selection** act on the active tab's skeleton.
- **Copy Keys**, **Cut Keys**, **Paste Keys at Playhead**, **Paste Keys Mirrored**, **Delete Keys**, **Select All
  Keys** and **Key Selected Bones at Playhead** are the timeline's; their shortcuts work while the timeline has
  focus.

**View menu.**

- **Inspector** (**Ctrl+Shift+I**), besides the shell's left pane (**Ctrl+Shift+L**) and bottom pane
  (**Ctrl+Shift+M**) toggles.
- **Play / Pause** (**Ctrl+Shift+P**, works from anywhere) and **Frame Selection** (**Ctrl+Shift+F**).
- **Time Display**: **Frames**, **Seconds** or **Ticks**.

**Tools menu.** **Batch Retarget…** and **Refresh Library**.

### New Clip dialog

**File › New › Animation clip…** (**Ctrl+N** with a clip or mesh tab in front, or from the welcome view), **Mesh ›
New Clip for This Mesh…**, or the library's right-click **New Clip for This Mesh…**. Every bone holds a starting
pose, keyed at the start and the end. Walk-through: [Make a new animation](USAGE.md#make-a-new-animation).

| Section | Options |
|---|---|
| CHARACTER MESH | The mesh the clip is made for, which fixes its bones and their order: open tabs first (the tab in front, a clip tab's preview mesh), then the library's characters; a filter; **Browse…** for a `.v3c`. Default: the mesh tab in front, else the preview mesh of the clip in front, else the mesh of your last new clip. |
| KIND AND LENGTH | **State (loops)**: no ramps (the game ignores them on states). **Action (plays once)**: ramps of 3 frames in and out, the most common stock action ramps. **Length** in your time unit, with the same length in frames, seconds and ticks under it. |
| STARTING POSE | **A reference clip's pose (usually the character's stand clip)**: a clip with the mesh's bone count, and **Pose at**, the moment of that clip to take (its start by default). The default is the stand state the tables give a class using the mesh, else the stock rig's own stand clip; a line under the list says which. Starting from it gives the new clip the bone lengths every other clip of the character carries. **The mesh's bind pose**: the default when no stand clip is known; its bone lengths can differ from the character's clips by a few centimetres. |
| Advanced | **RFA version** (**8** or **7**), **Bone weight** (10), **Ramp in** and **Ramp out** (set by the kind), **Start at** (frame 1). |
| NAME | The new clip's file name, checked as you type: not empty, characters the game can load, at most 59 characters with `.rfa`, and not the name of a clip the game already has. |

The preview on the right shows the starting pose. **Create** opens the clip as a new, unsaved tab with the Timeline
in front and the playhead at the start. **Save** asks where to write it (never the game folder). **Cancel**
(**Esc**).

Messages you may see:

- "No stand clip is known for this mesh (no table names one), so the bind pose is the default." The mesh is your
  own or the sample figure. If it has clips of its own, pick its stand or idle clip in the list; otherwise the bind
  pose is the right start.
- "The library has no clip with this mesh's bone count": there is nothing to pick; set the game folder or add the
  folder holding the character's clips.
- "… cannot be used: … has no bones": clips only play on character meshes with a skeleton.

### Animations library

The library lists every clip and mesh Cairn can find, in search order: the active file's folder, your search
folders (loose files, then `.vpp` archives in them), then the game (its `.vpp` archives, then the `user_maps`
folders). A clip from inside an archive opens read-only at its origin: saving asks where to write a copy.

**Meshes tab.** Characters grouped by skeleton family, largest family first; a family is named after its shortest
member ("miner family (9)") and its badge gives the bone count. Expanding a character lists the clips the tables
give it, grouped by class and table, each with its slot as a badge ("state stand", "action fire (12mm)"). A clip a
table names but no folder has is shown in grey italics. Static meshes and unreadable meshes are grouped under
**Static meshes**.

**Clips tab.** Every clip, with a **morph** badge for clips with vertex animation, its duration in frames, bone
count and version. **Compatible with the active mesh** shows only clips with the active document's bone count and
game. The count at the top right says how many are shown.

**Open packfiles.** Every packfile open in a tab (`.vpp`, PS2 `.vpp`/`.peg`, Red Faction II `.toc_group`, packed or
loose) is a session source with its own group above the library in both tabs: its name, then "N meshes · N clips".
In **Meshes** its characters form skeleton families (Red Faction II `.rfc` characters from their bone lists) and its
static meshes (`.v3m`, `.rfm`) are listed; in **Clips** a header row heads its clips. A group appears when the tab
opens (headers are read in the background; "reading…" meanwhile), is read again when the packfile's entries change
(undo back to a version already read is not read again), and disappears when the tab closes. The filter and
**Compatible with the active mesh** apply to the groups. Group items open with **Ctrl+double-click** through the
packfile's **Open in Cairn** (linked to it); **Open containing folder** shows the packfile; **New Clip for This
Mesh…** is for library meshes only. Nothing is ever written to a packfile from here.

**Filter box.** Part of a name, or a wildcard such as `ult2_*.rfa`. **Esc** or the ✕ clears it. It filters both
tabs.

**Double-click (or Enter).** By default it previews on the tab in front instead of opening a tab:

| Tab in front | Double-click on | Result |
|---|---|---|
| A mesh with bones | A clip with the same bone count | The clip plays on the mesh. |
| A clip | A mesh with the clip's bone count | It becomes the clip's preview mesh. |
| A clip | Another clip | It opens in a new tab, previewed on the same mesh when its bone count fits. |
| Anything else, the bone counts differ, or a clip and a mesh of different games | Anything | It opens in a new tab (the status bar says why it could not preview). |

The line under the library and every entry's tooltip say what double-click will do right now. **Ctrl+double-click**,
**Ctrl+Enter** and **middle-click** always open a new tab. **Always open in a new tab** in
[Settings](#animations-and-meshes-settings) › **LIBRARY** makes double-click always open a tab.

**Dragging** an entry onto the viewport previews it there (a mesh onto a clip tab, a clip onto a mesh tab).

**Right-click menu.** **Open in new tab**; **Preview on this mesh** / **Preview this clip** (sets the preview partner
of the tab in front); **Open containing folder** (shows the file, or the `.vpp` holding it, in Explorer); **Extract
to…** (copies the file out of its archive to a folder you choose, asking before replacing); **Copy name**;
**Retarget…** (clips); **New Clip for This Mesh…** (character meshes).

**Refresh.** The ⟳ button in the library header, or **Tools › Refresh Library**, looks through the folders and
archives again. The bottom of the pane shows progress while the library builds; the first build reads every archive
the game has and can take a while, later starts use a cache.

**Empty states.** With no game folder and no search folder: **Set game directory…** and **Add search folder…**.
With folders set but nothing found: "No clips or meshes were found in the game directory or the search folders."
and **Add search folder…**; check the game folder is the one holding `RF.exe`.

### Animation viewport

**Camera.**

| Do | To |
|---|---|
| Left-drag | Orbit |
| Middle-drag, or Shift+left-drag | Pan |
| Mouse wheel | Zoom towards the cursor |
| **F** (viewport focused), **Ctrl+Shift+F**, or the frame button | Frame the selected bones (with their children), or everything |
| **1** / **3** / **7** (main row or numpad) | Front view (the character's face), side view, top view |
| **5** | Switch between perspective and orthographic |

**Selecting bones.** Click a joint to select its bone, **Ctrl+click** to add or remove one, **Esc** to clear. The
picked bone's editor comes forward: the **Bone** inspector in a clip tab (unless you are working in the **Key** tab
with keys selected) and the **Structure** node in a mesh tab. Its timeline row is scrolled into view.

**Selecting collision spheres and prop points** (mesh tabs). While they are shown, click a sphere's outline or
inside, or a prop point's diamond: its **Structure** node and editor come forward, and the bone selection goes.
Where several things are under the cursor, the click takes the one nearest the cursor, then the nearest the camera;
click the same spot again to take the next one. A click on empty space lets go of the selection. **Ctrl+click**
only ever adds or removes bones. Selecting a sphere or prop point in the tree highlights it, even with its toggle
off.

**Viewport keys** (when it has focus; click it, or Tab to it and a coloured frame shows): **Space** play/pause,
**Left**/**Right** step a frame, **Home**/**End** first and last frame, the camera keys above and the gizmo keys
**Q**, **E**, **W**.

**Toolbar** (top left of the viewport):

| Control | What it does |
|---|---|
| Display menu (eye button) | **Textured**, **Flat** (one neutral colour), **Wireframe** (the triangles' edges only) or **Hidden** mesh; **Edges on the mesh** (the triangles' edges over a textured or flat mesh, hidden behind nearer faces); **Full bright** (the textures' own colours, unlit); **Background** (Theme colour, Black, Dark grey, Mid grey, Light grey, White); **Ghost of the saved clip**; **Statistics** (in the lower right corner, for the LOD shown: submeshes, vertices, triangles with the double-sided ones, textures, bones, collision spheres, prop points; a clip without a mesh: its bones); **Front view**, **Side view**, **Top view**. |
| Skeleton | Bones and joints. |
| **Aa** | Bone names (and sphere and prop point names). |
| Grid | Ground grid and axes (X red, Y green, Z blue). |
| Spheres | Collision spheres. |
| Prop points | Prop points. |
| Root path | The root bone's path over the whole clip. |
| Bind pose | Shows the mesh's bind pose instead of the clip; a "Bind pose" badge appears. |
| LOD box | Which level of detail to draw (also **Mesh › Level of Detail**). |
| Perspective | Perspective on, orthographic off (**5**). |
| Frame | Frame the selection or everything. |
| Gizmo tools | Select, Rotate, Move and the space box. In clip tabs also **Key** and **IK** ([pose editing tools](#pose-editing-tools)); in mesh tabs also **Children** ([moving things in the viewport](#moving-things-in-the-viewport)). |

These toggles are shared by every viewport and remembered; [Settings](#animations-and-meshes-settings) ›
**VIEWPORT** edits the same values. **Ghost of the saved clip** draws the clip as last saved as a dimmed skeleton,
and only shows while the clip has unsaved changes.

**Notices** at the bottom of the viewport explain what it cannot show:

- "No preview mesh: set the game directory (Tools › Settings) or add a search folder so a mesh can be found." Set
  the game folder or add a folder with the mesh, or open the mesh and use its preview clip picker instead.
- "No mesh in the library has *N* bones." Pick any mesh in the **Preview mesh** box to see it anyway (it plays
  wrongly), or add the folder holding the right mesh.
- "This clip has *N* bones but *mesh* has *M*." The preview mesh is the wrong skeleton; pick another.
- A mesh still loading, or a file that could not be loaded.

**Morph data** plays in the preview on LOD 0, as in the game.

### Transport and layered preview

The transport sits under the viewport (hidden for static meshes).

**Time bar.** Shows the clip from start to end with frame ticks, a mark for every key time, and the ramps shaded.
Click or drag to move the playhead (playback pauses); hold **Alt** to land between frames. With it focused:
**Left**/**Right** step a frame, **Shift+Left**/**Shift+Right** step ten, **Home**/**End** jump to the ends,
**Space** plays.

**Buttons.** First frame, Previous key (any bone), Step back, Play/Pause, Step forward, Next key, Last frame, and
**Loop** (start again after the last frame; on by default).

**Time readout.** The playhead and end time in the current unit; its tooltip gives all three units. Click it to
switch between frames, seconds and ticks (the same setting as **TIME DISPLAY** in Settings).

**Speed box.** 0.1× to 4×. The status bar repeats the speed.

**Play as action over state** (clip tabs). Turns on the layered preview: the clip plays as an action, with its bone
weights and ramps, over a looping state clip, blended as the game does. Pick the state in the box beside it: the
preview mesh's own table states come first ("state stand · entity.tbl"), then every clip with the same bone count.
A badge over the viewport says it is on ("Layered: this clip as an action over the state …"), and a note beside the
box reports a bone-count mismatch or a load failure. Only the preview changes; clip tool previews also play layered
while it is on. Walk-through:
[Check how an action blends over a state](USAGE.md#check-how-an-action-blends-over-a-state).

### Animation timeline

The **Timeline** tab of the bottom panel is the dope sheet of the clip in front. It opens by default for clip tabs.

**Layout.**

- **Rows**: one per bone, in the skeleton's hierarchy with expand arrows, named from the preview mesh. Without a
  fitting preview mesh, rows are "Bone 0", "Bone 1"… in index order and the summary line says "no fitting mesh:
  bones by index"; then Paste Mirrored, Mirror pairs, Conform, the body weight presets, bone lengths and pose
  editing are unavailable.
- **All keys** row, pinned at the top: a mark at every key time. Click a mark to select every key at that time.
- On each bone row: rotation keys are diamonds (upper half), position keys squares (lower half). At the right of the
  row name: a coloured dot when the bone has a problem (hover for the message) and the bone's **weight**.
- **Ruler**: times in the current unit, the clip's **start and end handles** (triangles), the ramps shaded and, when
  keys are selected, **scale grips** at the ends of the selection.
- Drag the edge of the name column to widen it.

**Toolbar.** **Filter bones** (by name), **With keys** (only bones that have keys), **Selected** (only selected
bones), Expand all, Collapse all, **Key** (key the selected bones at the playhead), Delete, **Fit**. On the right:
bone and key counts and how many keys are selected.

**Mouse.**

| Do | To |
|---|---|
| Click a key / Ctrl+click / Shift+click | Select it / toggle it / add it |
| Drag on empty space (Ctrl or Shift: add) | Box-select |
| Drag a selected key | Move the selection, snapping the grabbed key to frames (**Alt**: free) |
| Ctrl+drag a selected key | Copy the selection to the new time |
| Drag a scale grip on the ruler, or Alt+drag the first or last selected key | Scale the selected keys in time about the playhead |
| Double-click a key | Jump to it and open it in the **Key** inspector |
| Click or drag the ruler (Alt: between frames), or drag the playhead line | Move the playhead |
| Drag a start or end triangle (Alt: free) | Change the clip's start or end |
| Click a row name (Ctrl: toggle, Shift: range) | Select bones (the viewport follows) |
| Double-click a row name | Select all keys of that bone |
| Click a row's arrow | Expand or collapse its children |
| Ctrl+wheel / Shift+wheel or middle-drag / wheel | Zoom about the cursor / pan in time / scroll the rows |
| Right-click | Context menu (below) |

Moved keys snap to the clip's frame grid, never pass an unselected key (the drag stops just short), and when two
land on the same tick the later one wins. **Esc** during a drag cancels it.

**Keyboard** (timeline focused): **Del** or **Backspace** delete; **Ctrl+C**, **Ctrl+X**, **Ctrl+V** copy, cut,
paste at the playhead; **Ctrl+Shift+V** paste mirrored; **K** key the selected bones at the playhead; **Ctrl+A**
select all keys; **Esc** clear the key selection; **Home** fit the clip into view; **Ctrl+Plus**/**Ctrl+Minus**
zoom; **Space** play; **Left**/**Right** step a frame; **Up**/**Down** select the previous or next bone.

**Right-click menus.**

- On a row name: **Select keys of** the bones, **Key at playhead**, **Delete all keys of** the bones,
  **Expand**/**Collapse**, **Expand all**, **Collapse all**, **Open in the Bone inspector**.
- On keys or empty space: **Open in the Key inspector** (on a key), **Delete**, **Cut**, **Copy**, **Paste at
  playhead**, **Paste mirrored**, **Scale about playhead** (50 %, 75 %, 150 %, 200 %, Reverse (−100 %)), **Key
  selected bones at playhead**, **Select all**, **Select none**, **Fit the clip**.

**Copy and paste.** Copied keys go to the Windows clipboard, so they paste into any clip in any tab (or another
Cairn window). Pasting puts the earliest key at the playhead and matches bones by name (by index when either clip
has no fitting preview mesh); copied bones with no match are skipped and the status bar lists them ("found no bone
here and were skipped": the other clip is another rig, so retarget instead). If pasted keys land after the clip's
end, the clip grows to include them. **Paste mirrored** pastes each bone's keys onto its left/right partner,
reflected; it needs a fitting preview mesh. If another program holds the clipboard, Cairn says "The system
clipboard is busy; the keys were copied inside Cairn only." and the keys still paste inside this window.

**Key at playhead** (**K**) adds keys that hold the current pose on the selected bones. The motion does not change.

**Deleting** every position key of a bone makes it collapse onto its parent; the status bar and Problems tab point
this out.

### Clip, Bone and Key inspectors

Number boxes work the same everywhere: type and press **Enter** (or **Esc** to put the old value back), or step
with **Up**/**Down**, the mouse wheel or the small arrows (**Shift**: ten times as much). A run of steps is one
undo step. A box shows *mixed* when the selected items disagree; typing a value sets them all.

#### Clip inspector

The clip's header fields. Every field has a tooltip saying what the game does with it. A ↶ button next to a changed
field puts back the value from when the file was opened or last saved. A coloured line under a field shows a
problem with it.

| Section | Field | Meaning |
|---|---|---|
| FORMAT | **Version** | 7 or 8. Choosing the other converts the clip (they differ only in morph data). |
| TIMING | **Start**, **End** | Where the clip starts and ends on its own timeline. |
| | **Duration** | End minus start, in frames and seconds (read only). |
| | **Ramp in**, **Ramp out** | Blend-in and blend-out times when played as an action. |
| EXPORTER TOLERANCES | **Position reduction**, **Rotation reduction** | The original exporter's settings, kept as a record. Not read by the game. |
| Advanced (not read by the game) | **Total rotation X/Y/Z/W**, **Total translation X/Y/Z** | Exporter leftovers the game never reads. Collapsed by default. |
| FACTS | Bones, Keys, Morph, File size, Origin | Read-only; Bones also gives the preview mesh's count when it differs. |

#### Bone inspector

The bones selected in the viewport or timeline. With nothing selected the tab says how to select bones.

- **Index**, **Parent** (from the preview mesh) and **Keys** (rotation and position key counts).
- **WEIGHT IN THIS CLIP**: the weight box (*mixed* when the selected bones differ) and buttons **0**, **5**, **10**.
  **Apply to children** makes weight edits also apply to every bone below the selected ones.
- **Give the weight above to:** **Upper body** (the spine and everything above it), **Lower body** (the root,
  pelvis and legs) or **All bones**. Upper and lower body need a fitting preview mesh.
- **OFFSET FROM PARENT**: the bone's offset in this clip (its first position key), in the mesh's rest pose, and the
  length difference. A clip whose bone lengths differ from the mesh stretches the character, because the game uses
  the clip's lengths.
- **KEYS**: **Key at playhead**, **Select all keys** (in the timeline), **Delete all keys**.

#### Key inspector

The keys selected in the timeline. Edits apply to every selected key of the kind they concern, as one undo step.

- **TIME**: the time of the selected keys (the earliest when several; the others keep their spacing). **Go to**
  moves the playhead there.
- **ROTATION** (rotation keys): angles **X pitch**, **Y yaw**, **Z roll** in degrees, and the quaternion **qX qY qZ
  qW**. Editing either updates the other; changing one quaternion component adjusts the rest. The angles are the
  bone's turn relative to its parent; the tooltip gives the exact convention.
- **EASES**: **Ease in** and **Ease out**, as a slider and a percentage. A curve preview draws the segments arriving
  at and leaving the key. A negative ease (never found in stock clips) makes the game jump instead of easing; the
  inspector explains it in orange and draws the jump dotted. Cairn never writes negative eases (typing one sets 0)
  but keeps an existing one unless you change it.
- **POSITION** (position keys): **X**, **Y**, **Z** in metres relative to the parent bone (the control points move
  with it).
- **CONTROL POINTS**: **In X/Y/Z** and **Out X/Y/Z**. **Auto (linear)** puts them a third of the way to the
  neighbouring keys: straight segments at even speed. **Auto (smooth)** makes the curve pass smoothly through each
  key.
- **JOINT IN MODEL SPACE**: where the joint is at the key's time (read only; needs a fitting preview mesh).

### Pose editing tools

Pose editing works in clip tabs on a fitting preview mesh. The tools are at the right of the viewport toolbar. In
mesh tabs the same tools move bind poses, collision spheres and prop points: see
[Moving things in the viewport](#moving-things-in-the-viewport).

| Control | What it does |
|---|---|
| Select (**Q**) | Click joints to select bones; no gizmo. |
| Rotate (**E**) | Rings turn the selected bones about the X, Y and Z axes of the chosen space; the outer ring turns about the view; dragging inside turns freely. Every selected bone gets the same turn in its own space. |
| Move (**W**) | Arrows move the bone along the space's axes; the square moves it in the view plane. Only the root and bones whose position is animated (more than one distinct position key) can move. With IK on, drags a hand or foot. |
| Space box | **Local** (the bone's own axes), **Parent** (its parent's axes), **Model** (the character's: X right, Y up, Z forward). |
| **Key** toggle | On (auto-key): a drag writes a key for the selected bones at the playhead, replacing any key there; the motion elsewhere is unchanged. Off (layer edit): the same offset is added to every key of the bone. |
| Arrow next to **Key** | Layer edit options: **Only in a time range**, with **From** and **To** (the ▶ buttons take the playhead's time) and **Falloff**, the time the offset takes to fade in before the range and out after it. Keys are added at the range ends so the motion outside stays as it was. |
| **IK** | With the move tool on a hand or foot, drag it and the arm or leg follows (two-bone IK; the shoulder or hip stays put, the hand keeps its orientation). Keys the three bones at the playhead, so it needs auto-key on ("The IK drag keys the limb at the playhead: turn auto-key on (or IK off)."). |

While dragging: **Ctrl** snaps to 5° (rotate) or 1 cm (move); **Esc** cancels. Each drag is one undo step. A readout
shows the angle, distance or, for IK, the distance to the target ("(out of reach)" when the limb cannot get there).

IK needs a skeleton whose limbs are known: the four stock humanoid rigs, and any skeleton whose bone names say
upper arm / forearm (lower arm) / hand and thigh (upper leg) / shin or calf (lower leg) / foot on each side, such as
the sample figure.

The badge at the bottom left of the viewport says what a drag will do, or why there is no gizmo: no fitting preview
mesh, the bind pose showing, a clip tool preview showing, no bone selected, a bone that cannot move, or IK with
auto-key off. If an edit changed the whole animation rather than one moment, auto-key was off: undo, turn **Key** on
and drag again.

Auto-key, the tool, the space and IK are remembered between sessions; the layer range is per tab. The tool and the
space are shared with mesh tabs: pressing **W** in one tab gives every tab the move tool.

### Clip tools

The **Clip** menu's tools each open a dialog with the same layout:

- A heading and a sentence on what the tool does.
- **BONES** (Reduce Keys and Set Bone Lengths): **Every bone**, the **Selected bones** (selected in the viewport
  before opening), or the **Bones with selected keys** (selected in the timeline before opening).
- The tool's own settings.
- **WHAT WILL CHANGE**: a summary of the result, or in red why it cannot be applied.
- A play button and time bar to watch the preview, which plays in the main viewport (a **Preview** badge shows in
  the viewport header).
- **OK** applies the change as one undo step (disabled when nothing would change); **Cancel** (**Esc**) closes
  without changing anything.

| Menu item | Shortcut | Settings | What it does |
|---|---|---|---|
| **Trim / Crop to Range…** | Ctrl+Alt+T | **From**, **To**; **From playhead**, **To playhead**, **Whole clip**, **Selected keys** | Keeps only the motion between From and To; start and end become the range. Keys outside are dropped and a key is added at each end where the motion carries on, so what stays plays as before. Ramps that no longer fit are scaled down together. |
| **Shift in Time…** | Ctrl+Alt+H | **Amount** (negative: earlier); **Start at 1 f** | Moves every key, the start and the end by the same amount. Use it to line a clip up with frame 1, as stock clips are. |
| **Retime…** | Ctrl+Alt+R | **Scale by** % or **Set length to**; **SCALE ABOUT**: **Start**, **Playhead**, **End** | Speeds the clip up or slows it down. Times, start, end and ramps scale; key values do not. Keys landing on the same tick merge. |
| **Reverse…** | Ctrl+Alt+V | none | Plays the clip backwards; eases and control points swap sides, so reversing twice gives back the same clip. Version 7 morph data runs one keyframe step early when reversed (convert to version 8 first when that matters). |
| **Recompute Start/End…** | | none | Sets start and end to the earliest and latest key. Use it after edits left keys outside the range or the range too long. |
| **Make Loopable…** | | **BLEND**: **The end blends into the first pose** or **The start blends out of the last pose**; **Window**; **ROOT TRAVEL**: **Keep X (sideways)**, **Keep Y (up)**, **Keep Z (forward)** | Cross-fades one end into the other end's pose over the window, so the last frame matches the first. The summary gives the seam before and after. Root travel options need a fitting preview mesh (to know the root). |
| **Resample (Bake)…** | Ctrl+Alt+B | **Keys** per second (30 = one per frame); **Rotations**, **Positions** | Replaces the keys with evenly spaced samples of the current motion. Eases are baked in. The summary measures the largest difference. Use it to tidy a messy import before editing. |
| **Reduce Keys…** | Ctrl+Alt+D | **TOLERANCE**: **Rotations** (degrees, default 0.1), **Positions** (metres, default 0.0005); bone scope | Drops keys while the motion stays within the tolerances. Kept keys are unchanged; the error shown is measured on the result. |
| **Mirror Left/Right…** | | **Plane**: Left ↔ right (flip X), Up ↔ down (flip Y), Front ↔ back (flip Z); **Use the preview mesh's rest pose (recommended)**; **Detect from names**, **Unpair all**; the **BONE PAIRS** table | Every bone takes its partner's animation, reflected; centre bones are reflected in place. Pairs come from names (`-l`/`-r`, `left`/`right`); change any partner in the table. Bone lengths stay the rig's own. Without a fitting preview mesh there are no names, so pair bones by hand. |
| **Offset Bone…** | Ctrl+Alt+F | **ROTATE** Pitch (X), Yaw (Y), Roll (Z); **MOVE** X, Y, Z; **Axes** (Local, Parent, Model); **WHEN**: **The whole clip** or **A time range** with **From**, **To**, **Falloff** | Adds a rotation and/or move to every key of the bones selected in the viewport, over the clip or a range that fades in and out. Children follow. Select the bones before opening. Model axes need a fitting preview mesh. |
| **Remove / Scale Root Motion…** | | **ROOT** bone; **CHANGE**: **Remove (play in place)** with **X sideways**, **Y up**, **Z forward**, **Turning**, or **Scale the travel** with X, Y, Z factors | Remove makes the clip play in place on the chosen axes (or removes the root's turning); Scale changes how far it travels. The root is found from the preview mesh (bone 0 is assumed without one: check it). |
| **Set Bone Lengths…** | | **REFERENCE**: **A reference clip (usually the character's stand clip)** with a filter and list, or **The preview mesh's bind pose**; bone scope | Makes each chosen bone's position keys constant at the reference's length. Root bones keep their motion. Use it when a clip stretches the character (RFA023). Needs a fitting preview mesh. |
| **Conform to Skeleton…** | | **TARGET MESH** with a filter and list | Re-lays the clip out for another mesh's bone list by name: matched tracks move to their new index unchanged, bones the mesh lacks are dropped, and its bones the clip lacks get a rest-pose track. Use it when two skeletons have the same bones in a different order, or a few extra or missing bones; for a really different rig, use Retarget. Needs a fitting preview mesh. Morph data is dropped when conforming to a different mesh. |
| **Set Weights…** | | **BONES**: **All**, **Upper body**, **Lower body**, **Selected bones**, **Selected and children**; **WEIGHT** with **0**, **2**, **5**, **10** | Sets how strongly the clip drives bones when it plays as an action. Keys are untouched. Body sets and children need a fitting preview mesh. |
| **Normalise…** | | **REPAIRS**, each with what it alone would change: **Sort keys by time, drop duplicates**; **Keep keys inside start–end**; **Unit-length rotations**; **Sign continuity**; **Clear pad words**; **Fix missing control points**; **Minimum keys per bone** | Repairs structural problems and leaves everything else as it was. Use it on clips from other tools, or to clear several Problems at once. |
| **Retarget…** | Ctrl+R | see [Retarget dialog](#retarget-dialog) | Moves the clip onto another skeleton. |
| **Compare With…** | Ctrl+Alt+G | see below | Plays another clip as a ghost. |
| **Clear Comparison** | | | Removes the compared clip's ghost. |
| **Convert to Version 7** / **Convert to Version 8** | | | See [Versions and morph data](#versions-and-morph-data). |
| **Strip Morph Data** | | | See [Versions and morph data](#versions-and-morph-data). |

If the clip changes while a tool is open, OK refuses and asks you to open the tool again.

#### Compare with another clip

**Clip › Compare With…** (**Ctrl+Alt+G**) plays another library clip as a ghost skeleton in step with the clip in
front: both start together and the ghost loops over its own length. Use it to compare an edit with the stock
original, or a retarget with the target rig's own clip.

1. Pick a clip in **CLIP TO COMPARE WITH** (clips with the same bone count come first; others are marked "does not
   fit" and may look wrong). The ghost appears at once.
2. Press **Compare** to keep it, or **Cancel** to put back what was there before.

A chip in the viewport header ("Compare: ult2_run.rfa") shows and hides the ghost (eye button) and stops comparing
(✕). **Clip › Clear Comparison** also stops it. Comparing is never an undo step and never changes the clip.

### Versions and morph data

**Clip › Convert to Version 7** and **Convert to Version 8** (or the **Version** box in the Clip inspector) change
the clip's format version. Bone animation is identical in both; only morph data differs (version 8 stores a time per
morph keyframe, version 7 spreads them evenly). Most stock clips are version 8. A 7 to 8 conversion plays the same
in game; 8 to 7 keeps the keyframe count, which can move a talking mouth by a few millimetres.

**Clip › Strip Morph Data** removes the clip's vertex animation. Morph data only fits the one mesh it was made for;
strip it when a clip will play on other meshes (RFA010 tells you when it reaches beyond the preview mesh).
Retargeting, glTF export and conforming to another mesh always leave it out, so a talking face does not animate
after those.

### Retarget dialog

**Clip › Retarget…** (**Ctrl+R**, needs a clip tab in front) or right-click a library clip › **Retarget…**. A
resizable window with a live preview on the right. Nothing is written until you save. Walk-through:
[Retarget animations to another character](USAGE.md#retarget-animations-to-another-character).

#### Source & target tab

- **CLIP TO RETARGET**: open clip tabs first, then the library, with a filter.
- **KIND OF CLIP (PRESET)**: **Seated / fixed controls**, **Standing / locomotion**, **Rotation only**, and
  **Custom** (appears when you change an option behind the preset). The dialog suggests a preset for each clip, from
  the tables (seated for the `jeep_drive`, `jeep_gun` and `on_turret` states, rotation only for `swim_stand` and
  `swim_walk`, standing otherwise) or, when no table names the clip, from words in its name (sit, seat, chair, jeep,
  driver, drive, gunner, turret, pilot, cockpit → seated; swim → rotation only), and says why ("Suggested for
  park_jeep_driver.rfa: Seated / fixed controls (the tables play it as the jeep_drive state)"). The suggestion
  applies until you pick a preset or change an option.

  | Preset | Use it for | What it keeps in place |
  |---|---|---|
  | **Seated / fixed controls** | Drivers, gunners, turret operators: anything sitting with hands on controls. | Hips on the seat; hands and feet exactly where the source's were. |
  | **Standing / locomotion** | Standing, walking, running, crouching, jumping, dying, almost everything else. | The target's hips at its own height, feet on its own ground; arms swing as the source's; a two-handed weapon stays gripped. |
  | **Rotation only** | Swimming and anything with no contact with the ground or a control. | Nothing: every joint turns as the source's, hands and feet land where the target's proportions put them. |

- **Keep the off hand on a two-handed weapon**: holds the left hand where the source's held the weapon relative to
  the right hand while the source's hands are close together (within 45 cm). On by default with Standing /
  locomotion; once you tick or clear it, your choice holds for every preset.
- **SOURCE RIG**: **Reference clip** (the source rig's stand clip, used to find where its feet meet the ground),
  **Source mesh** (the mesh the clip was made for; its bones must match the clip; **Browse…** picks a `.v3c`),
  **Rest mesh** (a mesh of the same skeleton whose bind pose, ideally a T-pose, the source is measured against),
  **Profile**.
- **TARGET RIG**: **Target mesh** (with its skeleton family; **Browse…** for a file), **Rest mesh** (defaults to the
  built-in rig's T-pose mesh, with a hint when the target's own bind is not a T-pose), **Reference clip** (the target
  rig's stand clip: it supplies bone lengths and the pose of bones the source lacks), **Profile**. For the four stock
  humanoid rigs these fill in by themselves.
- **Save profile…** / **Load profile…**: save both rig profiles, the bone map and the options as a JSON file (default
  folder `%APPDATA%\Cairn\profiles`), or load one. A bare rig profile file loads as the target's profile. A saved
  bone map that does not fit the current skeletons falls back to the automatic map, and Cairn says so.
- **OUTPUT**: **File name** (checked against the game's 59-character limit and against clips the game can already
  see; by default `af_{rig}_{clip}.rfa` for a stock target rig, such as `af_female_jeep_driver.rfa`, else
  `{source}_{target}.rfa`) and **Save folder** (where **Save as…** starts; never the game folder; **Browse…** to
  change).

#### Rig profiles

A *rig profile* tells the retargeter how a skeleton's bone names map to common names, which bone is the root and the
pelvis, and which bones form IK chains. Built-in profiles cover the four stock humanoid rigs: rig A (the miner1
type: miner, guards, Parker), the female rig (nurse, admin, Masako, Eos), the merc rig and the civilian rig
(technicians, scientists). Any other skeleton gets a generated profile; it has IK chains only when its bone names
say arm and leg parts.

#### Bone map tab

One row per target bone, in hierarchy order: its index, name, the source bone that drives it (pick another, or none;
**Alt+Down** opens the list), a status chip, and how it was matched. **Auto-map** pairs every bone automatically
(exact names, then common names through the profiles, then the stock rig tables, then similar body words,
cautiously). **Clear** sets every bone to none.

| Status | Meaning |
|---|---|
| mapped | Follows its source bone one for one: key times and eases are kept. |
| reparented | Hangs off a different parent than its source bone: its track is resampled from the source chain. |
| cross-branch | Its parent follows a source bone on another branch: eases are lost. Check this pairing. |
| unmapped | Not mapped although the automatic map would pair it: it holds a still pose. |
| extra | A bone the source has no counterpart for: it holds a still pose (the reference clip's or the bind). |
| parent unmapped | Cannot run: the bone has a source but its parent has none. |
| root mismatch | Cannot run: the target root must follow the source's root. |

Problems are listed under the table; errors stop the retarget ("Fix the bone map first": map the parent, set the
bone to none, or press **Auto-map**). Source bones nothing uses are listed too; their motion is dropped. "The bone
map was made for other skeletons. Press Auto-map." means you changed a mesh after editing the map.

#### Options tab

The preset group again, then every option behind it:

| Option | Choices | What it does | Set by preset |
|---|---|---|---|
| **Rest alignment** | on / off | Removes the difference between the two rest poses, so a limb pointing forward on the source points forward on the target. Leave on unless both rests are identical. | on in all three |
| **Limb IK (hands and feet held in place)** | on / off, with **Arms** and **Legs** | After the transfer, bends arms and legs so hands and feet land where they should. | Seated: arms and legs; Standing: legs only; Rotation only: off |
| IK chain rows | on / off and **pole** X, Y, Z | Run IK on that chain; the pole bias (metres) keeps a longer limb from folding sideways (arms: 0.15 m down). | |
| **Root motion** | **Anchor the pelvis** / **Hip height above the ground** / **Copy the source root** / **Keep in place** | Anchor: the target's pelvis lands where the source's was (a rider stays on the seat). Hip height: the target's hips stand as high above its own ground as the source's above theirs, scaled by leg length; held feet stay on the target's ground. Copy: the root's keys are copied as they are. Keep in place: no travel. | Seated: anchor; Standing and Rotation only: hip height |
| **Scale strides with the leg length** | on / off | With hip height, scales the travel and foot positions by the leg ratio too. Off keeps the source's ground speed, which matches how the game moves the character; on suits a much longer- or shorter-legged target that also moves faster or slower. | off |
| **Bone lengths** | **Target reference clip** / **Target bind pose** / **Source clip** | Where the target's bone lengths come from. The reference clip gives the character type's own proportions, which its other clips use. | target reference clip |
| **Extra bones** | **Reference clip pose** / **Bind pose** | The still pose of target bones the source has no counterpart for. | reference clip pose |
| **Resample rotations at** | off / N fps | Replaces every rotation track by evenly spaced samples (eases become 0). Off (recommended) keeps the source's key times and eases where possible; IK tracks are always resampled. | not part of a preset |
| **Rounding** | **Within unit length (recommended)** / **Reference (original tool)** | How rotation keys are rounded when saved. The recommended choice makes the game turn smoothly through every segment; Reference matches the files of the original retarget tool, and a few slow segments then snap in game. | not part of a preset |

The off-hand grip option sits under the preset group. The result recomputes a moment after any change.

#### Report tab

- **OUTPUT CHECKLIST**: Round trip (the result saves and reads back identically), Bone count (as the target mesh),
  Keys present, Key times, Unit quaternions, Sign continuity. Every line should be ticked.
- **PINNED CONTACTS (WHAT IK HELD, WORST DISTANCE)**: each hand or foot IK held, what it was held to, and the worst
  distance. A foot is only measured while the source's foot is on the ground, an off hand only while gripping. About
  0 cm is right; more means the limb was "fully stretched" (the target's limb is too short to reach, often in deaths
  lying flat with legs out: try another preset or fix the moment with IK afterwards). With no IK the tab says
  nothing was pinned.
- **HANDS, FEET AND HEAD FROM THE SOURCE'S (MODEL SPACE)**: how far unpinned joints land from the source's. These are
  proportions, not errors (a shorter character's head sits lower).
- **JOINTS**: per joint, the largest and mean difference relative to the pelvis, the largest in model space and the
  largest change of segment direction. IK moves elbows and knees on purpose, so limb directions differ by the
  proportions.
- **WHAT THE RETARGET DID**: notes (still bones, root placement, IK) and warnings (morph data dropped, IK chains
  skipped, a missing reference clip; without a stand clip as reference the ground is guessed and the character may
  float or sink).

#### Preview and buttons

The preview plays the result on the target mesh, with the source as a thin coloured skeleton in step (moved onto the
target's ground with hip height; the caption says by how much). **Side by side** shows the source mesh playing the
source clip next to it instead. Orbit and zoom as in the main viewport.

- **Retarget**: opens the result as a new, unsaved clip tab on the target mesh.
- **Save as…**: writes the result to a file now and opens it. It refuses a file that is open in a tab, and asks
  before writing into the game folder.
- **Cancel** (**Esc**): closes without making anything.

### Batch retarget

**Tools › Batch Retarget…** retargets many clips from one source rig onto one target rig with the same bone map,
and writes them to a folder.

**Clips & output tab.**

- The preset group, with **Automatic (per clip)** first: each clip gets its suggested preset, and the results say
  which.
- **ADD CLIPS FROM THE LIBRARY**: **Only clips for the source mesh** (only clips with its bone count), a filter, a
  list to tick, **Add checked**.
- **Every clip the tables give** an `entity.tbl` class, **Add class**: every state, action and weapon-specific clip,
  once each.
- **Add files…**, **Remove** (selected rows), **Clear**.
- **QUEUE AND OUTPUT NAMES**: each clip, its bone count and output name. A warning glyph marks a name over 59
  characters, another visible clip's name, a duplicate within the batch (the later one is written as `…_2.rfa`; add
  `{source}` to the pattern to keep them apart) or a wrong bone count. An ⓘ note marks a name already in the output
  folder.
- **OUTPUT**: **Folder** (never the game folder; **Browse…**) and **Name pattern**, default `af_{rig}_{clip}.rfa`.

| Token | Becomes |
|---|---|
| `{rig}` | The target profile's name (`A`, `female`, `merc`, `civilian`, or `generic`). |
| `{clip}` | The clip name after its first underscore (`park_jeep_driver` → `jeep_driver`). |
| `{source}` | The source clip's base name. |
| `{target}` | The target mesh's name. |
| `{sourcerig}` | The source profile's name. |

**Rigs**, **Bone map** and **Options** tabs: as in the [Retarget dialog](#retarget-dialog). The source mesh defaults
to the active clip's preview mesh, or `ult2_guard.v3c`.

**Running.** **Run** retargets every queued clip and writes the results. If any output already exists, it asks once
for the whole batch: **Replace**, **Keep existing** (those clips are skipped) or **Cancel**. **Stop** stops after the
clip in progress; what is done stays written. **Close** (**Esc**) closes, stopping a running batch first. A clip that
fails does not stop the others.

**Results.** Each clip's **Status**, **Preset**, **Output**, **Pinned contacts** ("0.02 cm (foot-l)", "nothing
pinned", or how many limbs were fully stretched) and warnings; a summary line counts them. Double-click a result to
open it on the target mesh. **Copy table lines** copies `entity.tbl` lines giving the new clips the slots their
sources have: for the class you last added with **Add class**, otherwise each clip's first `entity.tbl` use,
otherwise plain `+State:` lines named after the files. **Save report…** writes the settings and results (and the
table lines) as Markdown or text.

### Mesh editing

Character meshes (`.v3c`) and static meshes (`.v3m`) are edited in the **Structure** inspector tab, the **Mesh**
menu and, for bind poses, collision spheres and prop points, with the viewport's gizmos. Every change is one undo
step. A static mesh has no bones: its collision spheres and prop points belong to the whole model (bone -1), and the
bone commands are off. The triangles themselves are not edited in Cairn; change them in a modelling tool through
glTF or OBJ.

#### Structure tree

- **Header**: kind, version, counts and origin.
- **Submesh N: name** → **LOD n** (flags, vertex and triangle counts, batches, prop points) → **Batch b: texture**
  (one draw call with one texture) and **Textures (n)** (the LOD's texture list, with where each texture is found);
  **Materials (n)**.
- **Prop points (n)**, **Bones (n)** (as a hierarchy), **Collision spheres (n)**.

Selecting a node shows its facts and, for editable nodes, its editor in the pane below the tree (drag the splitter
to resize). Selecting a submesh, material, LOD, batch or texture highlights its geometry in the viewport; a LOD,
batch or texture node also switches the viewport to its LOD; selecting a sphere or prop point highlights it.
Clicking a joint, a collision sphere or a prop point in the viewport selects its node. **Del** removes the selected
sphere or prop point, **Alt+Up**/**Alt+Down** move the selected bone, **F2** renames (on a LOD texture entry, it goes
to the material's texture name).

#### Mesh editors

| Node | Fields | Notes |
|---|---|---|
| Bone | **Name**, **Parent**; **BIND POSE** in **Local** or **World** terms, **Children follow**, **Position (metres)**, **Rotation (degrees)**; **INDEX ORDER**: **Move up**, **Move down**, **Reorder…** | Renaming changes no clip (clips use indexes), but retarget, conform and glTF see the new name. A parent that would make a loop is refused. Moving the bind pose moves the skinned mesh; with Children follow off, children stay where they are in the model. **Children follow** is the same setting as the viewport toolbar's **Children** toggle. Index changes go through the reorder warning. |
| Collision sphere | **Name**, **Bone**, **CENTRE (METRES, IN THE BONE'S FRAME)**, **Radius**; **Add**, **Duplicate**, **Remove** | Names hold 23 characters. |
| Prop point | **Name**, **Bone**, **POSITION (METRES)**, **ORIENTATION (DEGREES)**; **Add**, **Remove** | Names hold 67 characters. Edits and removal apply to every LOD that has the point. |
| Material | **Texture** with **Browse…**, **All LOD entries**, **Emissive**; **STORED, NOT USED BY THE ENGINE**: **Reflection**, **Reflection map**, **Flags**, **Unknown 0**, **Unknown 1** | Texture names hold 31 characters. The LOD texture entries that carried the old name follow; with **All LOD entries** ticked, every entry of the material does (including names like `foo-mip1.tga`). Emissive 1 renders the material full bright. |
| LOD | **Distance** | The camera distance at which this LOD starts; each must be larger than the previous one's (LOD 0 is 0 in stock meshes). |
| Submesh | **Name** | Its trailer entry follows. |

Names accept Latin-1 characters only. **Esc** in a name box puts the stored name back; **Enter** commits.

#### Moving things in the viewport

The viewport toolbar's Select (**Q**), Rotate (**E**) and Move (**W**) tools and the space box work in mesh tabs
too. Select what to move (in the viewport or the tree), pick a tool, and drag a gizmo handle; the handles behave as
in [pose editing](#pose-editing-tools).

| Selected | Move (**W**) | Rotate (**E**) |
|---|---|---|
| A bone (a joint) | Moves the bone's bind (rest) pose. | Turns the bone's bind pose about its joint. |
| A collision sphere | Moves its centre; drag its outline, or the round grip on it, to change the radius. | Nothing: a sphere has no orientation (the badge says so). |
| A prop point | Moves it. | Turns it. |

**The space box.** **Local** uses the selected thing's own axes (a sphere has none and uses its bone's), **Parent**
the axes of what it is stored relative to (a bone's parent; a sphere's or prop point's bone), and **Model** the
character's axes. The bone editor's own **Local** / **World** switch only changes how its numbers are shown.

**Bone binds and the bind pose.** A bind edit changes where the skeleton sits inside the skin, not the skin itself.
So while a bone is selected with the move or rotate tool, the viewport shows the bind pose and the mesh stays still
while you drag. A preview clip is paused and hidden meanwhile and a "Bind pose" badge shows; pick Select (**Q**), or
select a sphere or prop point, and the clip comes back. The **Children** toggle (the bone editor's **Children
follow**) decides whether the bones below move and turn with the bone (on) or stay where they are (off).

**Several bones.** With several bones selected, a drag edits all of them: each turns by the same amount in its own
axes, and all move by the same distance. With **Children** on and one selected bone below another, only the bone
you selected last is edited; the badge says so.

**Spheres and prop points in a clip's pose.** They are drawn and dragged where they are in the pose the viewport
shows (the bind pose, or the preview clip at the playhead). Cairn works out the stored value so they end where you
dragged them; in other poses they follow the bone. A prop point's change goes into every LOD that has it.

**While dragging.** **Ctrl** snaps to 5° (rotate) or 1 cm (move and radius); **Esc** cancels and puts everything
back. A readout shows the distance, angle or radius. The editor pane's numbers follow the drag; the tree, its facts
and the Problems list update when you let go. Each drag is one undo step, named for what it did ("Move bone hand-l
bind", "Rotate prop point 'muzzle_1'", "Resize collision sphere 'head'").

**The badge** at the bottom left says what a drag will do (and what the stored values are relative to), or why there
is no gizmo: nothing movable selected, a collision sphere with the rotate tool, or a read-only mesh (a format Cairn
only reads and converts).

The tool and space are shared with clip tabs and remembered; **Children** is kept for the session. Typing in the
editor pane does all of this from the keyboard.

#### Mesh menu

| Item | What it does |
|---|---|
| **Choose Preview Clip…** | Opens the preview clip picker. |
| **New Clip for This Mesh…** | Opens the [New Clip dialog](#new-clip-dialog) for the mesh in front. |
| **Level of Detail** | Which LOD the viewport draws. |
| **Add Collision Sphere** | Adds a sphere (named `sphere`, radius 0.2 m, at the bone's origin) on the selected bone, or the selected sphere's bone, or the root; selects it. |
| **Duplicate Collision Sphere** | Adds a copy of the selected sphere. |
| **Add Prop Point** | Adds a prop point (named `prop`) on the selected bone (or the root), in every LOD; selects it. |
| **Remove Selected** (Del in the tree) | Removes the selected sphere or prop point. |
| **Rename Selected** (F2) | Puts the cursor in the selected node's name box: a bone's, sphere's, prop point's or submesh's **Name**, or a material's **Texture**. On a LOD texture entry it selects the entry's material and its **Texture** box. Greyed out on nodes without a name (header, LOD, batch). |
| **Reorder Bones…** | Opens the reorder dialog. |
| **Move Bone Up** / **Move Bone Down** (Alt+Up / Alt+Down in the tree) | Swaps the selected bone with its neighbour in the index order, through the reorder dialog. |

#### Reorder bones

Clips address bones by index, so changing a mesh's bone order makes every clip made for it play its tracks on the
wrong bones until the clip is conformed. The mesh itself looks and skins the same: parents, vertex weights, spheres
and prop points are remapped.

The dialog shows the warning, the **NEW ORDER** list (**Move up**, **Move down**, **Reset**; **Alt+Up**/**Alt+Down**
in the list) with each moved bone's old index, and **OPEN CLIPS PREVIEWING THIS MESH** with a tick box each. Ticked
clips are re-laid out for the new order in the same action (one undo step in each tab) and then preview the
reordered mesh, so they play as before. The button reads **Reorder** or **Reorder and conform**. Clips on disk that
are not open must be conformed separately: open each, then **Clip › Conform to Skeleton…** with the saved mesh.

#### Texture browser

**Browse…** in the material editor lists every texture in the mesh's folder, your search folders and the game's
archives. Type in **Filter** (**Down** moves into the list), pick one and press **Use texture** (**Enter**). The
material stores the name only; the game finds the file the same way.

### glTF options for clips and meshes

Cairn reads and writes glTF 2.0 using REDUX's conventions, so files move between the two tools and into Blender and
other glTF tools.

**What carries over.**

- An exported clip imported back onto the same skeleton, with the key extras, comes back exactly as it was. Mesh
  geometry, skeleton, collision spheres and prop points come back within floating-point precision.
- If another tool re-saved the file (the extras are gone), the motion comes back very closely, but the clip starts
  at frame 1 (or the **Start at** value), ramps and weights take the import defaults, and eased segments come back as
  extra keys.
- Morph (vertex) animation is never exported; such clips export their bone animation with a warning.

#### Export to glTF

**File › Export › glTF…** (**Ctrl+E**) for a mesh tab, or a clip tab (the clip is exported on its preview mesh; a
mismatched bone count is warned about but still exports).

| Section | Options |
|---|---|
| INCLUDE | **Skeleton only (no geometry)**; one tick box per LOD; **Collision spheres (N)**; **Prop points (N)**; **Textures as** PNG or TGA: each texture, found as the game finds it, written as a PNG, or as a TGA (a TGA texture keeps its own bytes; TGA is outside the glTF standard, so most viewers show no image, but Blender and Cairn read it). A `.glb` always holds PNG. Needs the game folder or a search folder; the format is remembered. |
| ANIMATIONS | Clips with the mesh's bone count: open tabs first, then the library (the tables' clips for the mesh first); a filter, **None**, **Tick shown**. A clip export always includes itself. A static mesh has none. |
| FORMAT | **.gltf + .bin + textures**: readable by REDUX, Blender and every viewer; keep the files together. **Single .glb**: one file with the textures inside as PNG; Blender and viewers read it, REDUX does not. |
| KEY EXTRAS | **Write RF key extras (rf_keys)**: stores the original keys so an unedited round trip is exact. REDUX ignores them either way. |
| OUTPUT | The file path (`.gltf` or `.glb`) and **Browse…**. Never the game folder. |

**Export** writes the file and keeps the dialog open with a **RESULT** list: the files written, what went in,
whether key extras were written, clips whose morph data was left out, textures not found, and other warnings.
Replacing an existing file (and its `.bin` and PNGs) is asked about first. **Stop** stops a running export; nothing
is written once stopped. **Close** (**Esc**).

#### Import Animation from glTF

**File › Import › Animation from glTF…** (**Ctrl+I**), or open or drop a `.gltf`/`.glb` (a file with both
animations and meshes asks **Import animation**, **Import mesh** or **Cancel**).

- **ANIMATIONS**: tick the ones to import (one clip each); the selected one plays in the preview.
- **TARGET MESH**: open tabs first (a clip tab offers its preview mesh), then library characters; a filter;
  **Browse…** for a `.v3c`.
- **OPTIONS**. A note says when the animation carries RF timing (a Cairn or REDUX export); then its start, end,
  ramps, weights and version come from the file and these are only fallbacks.

| Option | Default | Meaning |
|---|---|---|
| **Reference clip** | the character's stand clip | Bones the file has no node for hold this clip's first pose, or the bind pose. |
| **Bone weight** | 10 | Each bone's weight where the file has none. |
| **Start at** | frame 1 | Where the first key lands without a start time in the file. If an import looks offset in time, change this. |
| **Sample every** | 1 frame | The step for bones that must be resampled. |
| **RFA version** | **8** | The version where the file has none. |
| **Ramp in** / **Ramp out** | 0 | Fade times where the file has none. |
| **Reduce keys** | off | With **Rotation within** and **Position within**: drops keys that change the pose by less than this. Tracks restored from key extras are never reduced. |
| **Use RF key extras when present** | on | Restores a Cairn export's original keys exactly while they still match the glTF motion. Off converts the glTF keys instead. |

- **Bone map** tab: the same table as the [retarget bone map](#bone-map-tab), with the glTF node per bone. Names are
  matched exactly first, then with the stock rigs' naming rules, then by body part and side (`thigh_l` finds an
  upper-leg bone on the left). Bones with no node do not move: pick the right node, or rename the bones in Blender.
- **Report** tab: per bone, how its track was made: **Restored** from the key extras, glTF keys **converted** one
  for one, **resampled** (its node hangs off a different parent or has a different rest frame, or the file uses
  curves RF cannot store), or holding the bind or reference pose (no node). Notes list animated nodes no bone
  follows (their motion is dropped) and channels that were ignored (such as scale).
- **Import** opens each ticked animation as a new, unsaved clip tab on the target mesh, named after the animation.
  **Stop** stops (no clips are opened). **Cancel** (**Esc**). An import started while another dialog is open is not
  queued.

#### Import Mesh from glTF

**File › Import › Mesh from glTF…**.

- **BUILD**: **Character (.v3c)**, skinned to the glTF's skeleton, with collision spheres and prop points from
  `rf_csphere::` / `rf_prop::` nodes; or **Static mesh (.v3m)**, no bones, any skin ignored.
- **KEEP AN EXISTING SKELETON**: **Replace the geometry but keep the skeleton, spheres and prop points of** an open
  character mesh. The glTF's joints map to its bones by name (the `__rfbi` number an export adds to each name may
  stay), and clips made for that mesh keep working. The existing bind pose is kept for every bone and your vertices
  are taken as they are.
- **OPTIONS**: **Scale** (1 keeps the size; glTF and RF both use metres; 0.01 for centimetres); **Texture names**:
  **Name them .tga (recommended)** or **Keep the glTF's names** (the texture name comes from the image's file name,
  without its folder); **LOD distances** for **LOD 0**, **LOD 1**, **LOD 2** (defaults 0, 10, 50) where a node
  carries none.
- A preview of the built mesh and a summary (LOD 0 size, LOD distances).
- **PRE-FLIGHT**: every finding with its code and a fix hint ([MI codes](#gltf-mesh-import-findings)). "No findings"
  means nothing was converted, assumed or out of limits. Errors disable **Import**.

Batches are made per material, vertex weights are reduced to the 4 strongest bones and normalised, and LODs come
from REDUX extras or `_LOD0`/`_LOD1`/`_LOD2` object names (objects with the same name before `_LOD` form one
submesh).

Each submesh's offset (its pivot) comes from `rf_submesh_offset` when the glTF carries it (Cairn and REDUX exports
do). Otherwise a static submesh pivots on the origin of its lowest LOD's object, or, for an object at the origin, on
the centre of that LOD's bounding box; a character's submeshes pivot on the model origin. The geometry stays where the
glTF puts it either way.

**Import** opens the mesh as a new, unsaved tab (a static mesh saves as `.v3m`). **Cancel** (**Esc**).

### OBJ options for meshes

Wavefront OBJ carries positions, texture coordinates, normals and materials (in a `.mtl`), but no bones, weights,
collision spheres or animation. Cairn writes its own comment lines (`# rf_…`) so a mesh it exported comes back with
what OBJ cannot hold; other tools ignore them, and they are lost if another tool re-saves the file. Positions are in
metres, Y up, mirrored the same way as Cairn's glTF.

#### Export to OBJ

**File › Export › OBJ…** for a mesh tab (also **File › Convert to › Wavefront OBJ**).

| Section | Options |
|---|---|
| INCLUDE | **Level of detail**: one LOD, or every LOD as objects named `<submesh>_LOD<n>`. **Textures (as PNG beside the .obj)**: each texture, found as the game finds it, written as a PNG that the `.mtl` names (with its alpha as a separate map when it has one); off, the `.mtl` names the RF textures. **Write Cairn's metadata lines**: submeshes, LODs and LOD distances, render flags, double-sided faces, material properties and prop points. |
| OUTPUT | The `.obj` path and **Browse…**; the `.mtl` and PNGs go beside it. Never the game folder. |

A character is written in its bind pose, without its skeleton or weights; the result list says so. **Export** keeps
the window open with the files written and any texture that was not found.

#### Import Mesh from OBJ

**File › Import › Mesh from OBJ…** (also **Convert to** on an `.obj` packfile entry, which finds the `.mtl` in the same
packfile). The `.mtl` the file names is read from the `.obj`'s own folder or one below it; when it names a place
elsewhere, a file of that name beside the `.obj` is taken.

- **BUILD**: **Static mesh (.v3m)**, or **Character (.v3c)** with **Use the skeleton, spheres and prop points of** an
  open character mesh (every vertex follows its nearest bone, MI025); without one the mesh has no skeleton.
- **CAIRN METADATA**: **Restore from Cairn's metadata lines** (shown for a file Cairn exported): submeshes, LODs,
  render flags, double-sided faces, material properties, LOD distances and prop points come back. Prop points that
  were on bones are left out, as an OBJ holds no bones; with a character's skeleton, its own prop points are used.
- **OPTIONS**: **Scale** (1 keeps the size; 0.01 for centimetres, 0.0254 for inches); **The file is Z-up** (off for
  Blender, Maya and 3ds Max's default export, which write Y-up); **Texture names**: **Name them .tga (recommended)** or
  **Keep the .mtl's names**; **LOD distances** for objects named `_LOD0`, `_LOD1`, `_LOD2`.
- A preview of the built mesh, then **PRE-FLIGHT** with every finding ([OBJ findings](#obj-mesh-import-findings) and the
  [glTF findings](#gltf-mesh-import-findings) for limits). Errors disable **Import**.

Objects (`o`) and groups (`g`) become submeshes, polygons are triangulated, and negative and relative indices are
read. A texture name comes from the material's image (`map_Kd`), else the material's name plus `.tga`; faces without a
material get `default.tga`. An object name longer than the format holds is shortened (MI002 warning); a texture name
longer than 31 characters is an error.

### Exporter and PS2 mesh conversion

Walk-through: [Convert exporter and PS2 meshes](USAGE.md#convert-exporter-and-ps2-meshes). **Help › Exporter and
PS2 meshes** has the same facts in the app.

**Opening.** A file is recognised by its contents: an exporter mesh named `.v3m` still opens as one. Besides
**File › Open**, you can select one in a packfile and use **Open in Cairn**; the packfile preview pane shows it in
3D and the **Info** column summarises it. A file that could not be read opens with the reason in Problems, and
**Save** and **Save As** are off.

**Where the converted file goes.** **Next to the source** (for a packfile entry: beside the packfile), **into a
folder**, or **into the packfile** the mesh came from as a new entry (one undo step in the packfile's tab). **Next to
the source** is off when the source (or its packfile) is in the game folder: choose a folder. **Save As** on the tab
also writes the converted mesh, never over the file the tab was read from. **Convert meshes and animations…** in a
packfile converts many in one window and one undo step, with a report of what could not be converted and each remark
with the meshes it concerns. A PS2 mesh converts from its exporter twin when the packfile holds one, selected or not.

**What the conversion does** (checked against stock meshes made from the same exporter files):

- **Exporter meshes** convert the way the game's mesh compiler did: one smooth normal per position (hard edges are
  smoothed; files without usable normals get computed ones), each triangle's UVs moved by whole tiles into 0..1,
  corners whose UVs differ by less than 0.03 joined, materials naming the same texture drawn as one batch, LOD
  submeshes folded into the submesh that names them (at most three levels), bone names in lower case, a character's
  weights kept as they are. The report names each of these that applied.
- **PS2 meshes** lost their submesh names and their welded vertices in the PS2 build, and their weights are coarse
  (1/16 steps). When the same-named `.v3d`/`.vcm` is beside a `.rfm`/`.rfc`, Cairn converts that instead and says so.
  Texture names are kept; they name `.tga` files, which the packfile's **Convert to .tga…** makes from the PEG
  texture packs.
- **Red Faction II** `.rfm`/`.rfc` files (version 0x114, the PC game's) open with their textures from the `.peg` packs
  beside them: the mesh's own pack, its base model's and same-named skin packs first. Converting translates each
  texture name to the Red Faction texture REDUX's tables match it with (names without a match stay, and the report
  lists them); **Keep the Red Faction II texture names and write the textures from the .peg packs beside the mesh
  (.tga)** keeps the names and writes each texture as a `.tga` beside the output (an animated one as its first
  frame). A static object with more than 7 textures in a LOD is split into submeshes. A character becomes one submesh
  (the game keeps only the last submesh of a `.v3c`): above 7 textures, the fewest needed are combined into
  `<mesh>_atlas.tga` (`_atlas2` for a second), written beside the output in either mode from the `.peg` packs. A texture
  goes in an atlas only with UVs inside 0 to 1, an image in the packs and no animation, and only with textures of the
  same material settings; sources are not scaled, an atlas side stays within 1024 pixels, and UVs are inset half a
  texel. If that cannot reach 7, the conversion stops with the names. A Red Faction II character opens in
  its bind pose. The report lists what is
  approximated: material settings (only the texture, the see-through flag and an environment map name are kept), LOD
  switch distances, bone orientation, prop points, weights rounded to bytes. glTF export keeps the Red Faction II
  texture names, with the textures as PNG. Early prototype versions (5, 8, 9, 10) open with the reason (LEG001).
- Damaged files open with the reason in Problems (LEG001) and cannot be converted.
- The "texture has alpha" material flag, which the old compiler set by reading the texture file, is not set; the game
  does not read it.

### Red Faction II animation conversion

Walk-through: [Convert Red Faction II animations](USAGE.md#convert-red-faction-ii-animations).

**The format.** Red Faction II's `.rfa` files carry version 9. The header, the bone offset table and the vertex (morph)
animation are laid out as in version 8; the keys are shorter: a rotation key is its time and four 16-bit quaternion
components (no eases), a position key its time and the point (no control points). Cairn reads every clip of the game
to its last byte, and never writes version 9.

**Opening.** A Red Faction II clip opens read-only in a clip tab: **Save** and **Save As** are off, edits are refused,
and the banner's **Convert…** converts it. **Problems** lists what converting approximates (LEG100, information). The
**Clip** inspector shows version 9. The packfile list calls it **RF2 animation**, its **Info** column gives frames,
length and bones, and its details say it is a Red Faction II clip.

**The preview character.** A clip names no bones; the game matches bones by index. Cairn plays a Red Faction II clip on
the Red Faction II character (`.rfc`) with its bone count that fits it best, converted on the fly with its textures:
first one beside the clip (the rest of its packfile group, or its folder), then one of the groups of the Red Faction
II install the clip belongs to, then one of the other open packfiles. A character you pick from **Preview mesh**
(remembered for the clip) wins over this choice. The best is, in order: a head-only character for a head-only clip (`*_hud*`); the
longest name the clip's name starts with (the character's name or its bones' prefix, at least three letters, or an
abbreviation such as `fp_sr_` for `fp_sniper_rifle`); the skeleton whose bind pose is closest to the clip's bone
offsets; the shorter name. Without one, no library mesh is taken by itself (a Red Faction mesh would play it mangled):
the viewport says so, and a mesh picked from **Preview mesh** (with **Other game** for a Red Faction mesh) plays it. With the
`--preview <name>.rfc` diagnostic option a named character is used.

**The conversion** (File › Convert to › **Red Faction clip (.rfa)**, the banner, the packfile's **Convert to** and
**Convert meshes and animations…**):

- Every key is kept. Rotation keys get no eases; position keys get control points a third of the way to their
  neighbours, so each segment is a straight line. How Red Faction II blends its keys is not documented; most of its
  keys are 1/60 s apart, so the choice hardly shows.
- A rotation key a hair longer than 1 is shortened (by less than 0.01 degrees), as Red Faction stops interpolating
  between two such keys.
- The header (times, ramps, tolerances) and the vertex animation are copied. The vertex animation numbers the vertices
  of the Red Faction II mesh the clip was made for; the mesh conversion keeps that numbering, so it plays as made on
  the character converted from that mesh.
- The output keeps the clip's name and goes next to the source (for a packfile entry: beside the packfile), into a
  folder, or into a packfile Cairn can change. A taken name gets a free one unless **Replace** is ticked; a Red Faction
  II clip (the file or packfile entry converted, or any other) is never replaced, even with **Replace**: the converted
  clip gets a free name.
- The converted clip is checked like any clip; its errors and warnings join the report.

### Red Faction for N-Gage model conversion

Walk-through: [Convert Red Faction for N-Gage models and characters](USAGE.md#convert-red-faction-for-n-gage-models-and-characters).
Levels are under [Red Faction for N-Gage levels](#red-faction-for-n-gage-levels).

**The format.** An `.xff` is an X-Forge scene: chunks one after another to the end of the file, each a 12-byte header
(16-bit type, 16-bit version, 32-bit id, 32-bit payload size) and its payload. All values are little-endian; names
are a byte of length and Latin-1 characters. Chunks refer to each other by id. The types Cairn reads:

| Type | Chunk |
|---|---|
| 2, 3 | Group node, object node: parent, name, position, rotation (a quaternion) and scale |
| 4 | Mesh instance: its node and its submeshes (vertex buffer, index list, face attributes, material, texture) |
| 5, 6, 7 | Camera, light (most fields unknown), helper (`Dummy01`, `IK Chain01`: a position only) |
| 8, 9 | Particle emitter (names a `.pr3`), sprite (names a texture) |
| 12 | Collision: a box with a transform, or the mesh of another node |
| 1001, 1002 | Vertex buffer (positions and normals), index list (a triangle list of 16-bit indices) |
| 1003, 1004 | Material (the blend is known, the other fields are not), texture (a file name in the archive) |
| 1005 | Animation track: a node in the tree whose child it moves, with evenly spaced keys |
| 1006 | Prefab: places another `.xff` (the levels place their doors, enemies and items this way) |
| 1008 | Face attributes: a colour and UVs for each triangle corner |
| 1009 | Property: text on a node (`room`, `portal:<area>`) |
| 2000 and up | Game-object markers: the player, items, enemies, spawn points, triggers and the rest |

Cairn is strict about the framing (a file cut short, or a chunk running past the end, is refused) and lenient inside
it: a chunk it does not read, or one that does not match its layout, is kept as bytes and counted under **Raw
chunks** in the details. References that do not resolve are listed and left out. Cairn never writes `.xff`.

**Which module opens it.** A scene with a level marker (areas, the level end, spawn points, triggers and the other
level-only types), or `room` volumes and no object marker of its own, is a level and opens in the Levels module. A
scene with an enemy or player marker and parts moved by tracks is a character. Everything else is a model. The
packfile preview, **Convert to** and the batch commands follow the same rule.

**Space.** The N-Gage scenes use Red Faction's axes (left-handed, Y up, +Z forward) but the opposite front faces.
Converting multiplies positions by the scale (2.35 Red Faction metres per N-Gage unit by default: the size that makes
the N-Gage player Red Faction's, measured from the game's sizes, not stated anywhere), reorders each triangle's corners
(A, B, C) to (A, C, B) with their colours and UVs, and reverses the normals. Rotations are kept.

**Animation timing.** Times are in milliseconds. A track's keys are `floor(1000 / rate)` ms apart from time 0 (33 ms
at 30 keys a second); before its first key a track holds the first, after its last the last, and a looping track
wraps back into its range. Positions are interpolated in straight lines and rotations along the shortest arc (whether
the game does exactly that is not known; on the shipped keys the difference is under a degree). The game has no
clips: each character has one walk loop, which it plays faster or slower with the character's speed.

**The conversion:**

- A **model** becomes a `.v3m` with one submesh per mesh node, in the pose at the start of its tracks; a node with
  more than 7 textures continues in a submesh named `<name>_2`.
- A **character** becomes a `.v3c` with one submesh (the game keeps only the last submesh of a `.v3c`). Each track
  that moves geometry becomes a bone, named after the part it moves, its parent the nearest such track above it;
  helpers without geometry (`IK Chain01`, `Dummy01`) are left out. Parts no track moves hang from an added bone
  `root`. Every vertex is weighted fully to its part's bone. The bind pose is each track at its start. Beyond 50
  bones, the rest move with the nearest kept bone (no shipped character comes close). The bosses' nano shield
  (`g_nanoshield` in `enemy_capek` and `enemy_masako`, a sphere drawn only while the shield is up) is left out, as a
  `.v3c` cannot hide a part; the report says so. Opened in Cairn, the `.v3c` plays the clip beside it.
- The **clip** `<name>_walk.rfa` is one looping version 8 clip starting at frame 1, as stock clips do: keys at the
  shortest track's interval from 0 to the longest track's length, plus its end; each track sampled from its own start
  with the hold and wrap rule above; each bone relative to its parent; weight 10, no ramps. The game's own tracks
  run at most 1,920 ms (59 keys); a scene whose tracks declare a range needing more than 2,000 keys a bone converts
  without its clip, and the report says why.
- **Vertices** are split where position, normal or UV differ (the N-Gage UVs are stored per triangle corner).
- **Materials** keep their texture and blend; everything else in them is unknown and dropped. Every face is
  single-sided, as in the N-Gage files (they hold reversed copies where both sides show).

| N-Gage blend | Becomes |
|---|---|
| One, zero | Opaque |
| Source alpha, inverse source alpha | Alpha-blended: the texture's alpha decides (the N-Gage game also took alpha from the vertex colours, which are dropped) |
| One, one | Additive (the additive render state on its batches) |
| Zero, inverse source colour (darkening overlays) | Alpha-blended, which does not darken; reported |
| Any other pair | Opaque; reported with the pair |

- **Vertex colours** (the baked lighting) are dropped. Parts drawn only in their vertex colours get a cell of a
  generated `<name>_colours.tga` (each part's average colour, 8-pixel cells) and UVs at its centre; that file is
  always written beside the mesh.
- **Textures** keep their names, except that a `.pcx` is named `.tga` (Red Faction's tools take `.tga`). **Write the
  textures the meshes name beside them** copies each from the same archive or folder, a `.pcx` decoded and written as
  a 24-bit `.tga` under that name (one that cannot be decoded is reported and not written). A name longer than 31 characters is shortened
  (`<stem>_1.tga`) and the copy written under the new name. A 16-bit `.tga` whose header declares an alpha bit that no
  pixel sets is copied with its header's alpha-bit count cleared, pixels unchanged, so it draws opaque as in the
  N-Gage game; tabs, previews and the glTF and OBJ PNGs read such files the same way (as the Levels module does).
  Only the textures an N-Gage scene names are changed. Textures that cannot be found are named in the report;
  five are missing from the game's own archive too (`txtr_enviro_guard_*_mip2.tga` and `txtr_fcanister1.tga`).
- **Not converted:** collision shapes, helper points (they could be prop points), cameras, lights, sprites and
  particle emitters.
- The result is checked like any mesh and clip; their findings join the report (LEG100 in the tab).

**Options.** The Convert window's **Red Faction for N-Gage** section: **Scale** (metres per N-Gage unit, 0.01 to 100,
default 2.35) and **Write the textures the meshes name beside them (from the same archive or folder, a .pcx as .tga)**
(on by default). Both are remembered between runs, and a conversion made without the window uses them too, as in the
Levels module. A scale outside 0.01 to 100 (the same range as the Levels module's) keeps **Convert** off. The archive
is read only, so conversions from it go next to it or into a folder.

### Table usage panel

The **Table usage** tab of the bottom panel reads the game's `entity.tbl`, `weapons.tbl`, `pc_multi.tbl` and
`fpgun.tbl` (a copy in an earlier search location is read before the stock one). To edit
tables, use the [Tables](USAGE.md#tables-tbl) module.

**For a clip**: **Table lines** (every line naming the clip: table, class, state or action, slot, weapon block, line
number, sound) and **Meshes that play it** (with a warning badge when a mesh's bone count differs). Double-click (or
**Enter**) a mesh to preview the clip on it.

**For a mesh**: each class that uses it, with its clip list (states and actions, line numbers, a badge with each
clip's bone count or "not in the library"). Double-click a clip (or right-click › **Open**) to open it; right-click
› **Preview on this mesh** plays it on the mesh without opening it.

**Copy table line** (button, right-click, or **Ctrl+C** on a row) copies the selected line, or a whole list for a
group row, or, for a clip no table uses, a new `+State:` line. Choose the **Layout**: **entity.tbl** (tab indent,
aligned columns) or **weapons.tbl** (no indent, columns sized to the values). Clips are written as `name.mvf`.

**Empty states** explain themselves: no game folder or search folder (with a **Settings…** button), no tables
found, tables that could not be read, a clip no table plays ("as it stands this clip is never used"), a mesh no
table gives clips, a static mesh.

### Clip and mesh problem codes

The **Problems** tab lists what the checker found in the file in front, errors first. Checks run after every change;
some need the preview mesh, the library or the tables, and appear once those have loaded. Each row shows the
message, the help text, a location link (click to select the bone, jump to the key's time, or focus the field or
mesh node), the code and any quick-fix buttons (each one undo step). The filter buttons show or hide errors,
warnings and suggestions; the status bar's counts open this tab (click again to hide the panel); **Up**/**Down**/
**Enter** on a row select what it points at. With nothing to report it says "No problems — *file* will load as
intended."

Quick fixes that need a dialog open it: for a wrong preview mesh, **Choose another preview mesh…**; for a clip that
does not fit a skeleton, **Conform to skeleton…** (with the mesh the problem names, or else the preview mesh,
already picked); for a missing texture, **Locate the file…** (the material's texture browser: the texture you pick
becomes the material's texture name; not on a read-only mesh); for name problems, **Save as…**.

#### Clip errors

The game will misbehave.

| Code | Problem | Quick fix |
|---|---|---|
| RFA001 | The version is not 7 or 8; the game plays only those. | Convert to version 8 |
| RFA002 | The clip's bone count differs from the preview mesh's; the game matches by index and plays it wrong. | Choose another preview mesh…; Conform to skeleton…; or use Retarget |
| RFA003 | A bone has no position keys, so it collapses onto its parent's joint. | Add the missing keys (from the rest pose when the preview mesh fits) |
| RFA005 | Key times are not strictly increasing (out of order or duplicated). | Sort the keys and drop duplicate times |
| RFA006 | A key lies outside the clip's start–end range. | Set start and end to the first and last key; or Drop the keys outside the range |
| RFA007 | More than 50 bones. | Conform to skeleton… |
| RFA008 | The end is before the start. | Set start and end to the first and last key |
| RFA009 | The clip cannot be saved as it is (usually morph data that does not match the version). | Strip the morph (vertex) animation |
| RFA010 | The morph data moves a vertex the preview mesh's LOD 0 does not have (Alpine Faction refuses such a clip). | Choose another preview mesh…; Strip the morph (vertex) animation |
| RFA011 | A value is not a number. | Set the weight to 10 (for a weight); Strip the morph data (for morph); otherwise retype it in the Key inspector |
| RFA012 | A rotation key is all zeros: the bone and everything below it collapse. | Give the key a rotation in the Key inspector, or delete it |
| RFA013 | A table plays this clip on a mesh with a different bone count. | Conform to skeleton… (that mesh picked); or change the table, or retarget the clip |
| RFA014 | The file name is longer than 59 characters and can crash the game. | Save as… a shorter name |
| RFA015 | A bone has exactly one rotation key; the game reads past it and can snap to garbage. | Hold the rotation with a key at the start and the end |
| RFA016 | Morph data the game cannot time (no keyframes, or a version 7 clip with no length). | Strip the morph (vertex) animation |

#### Clip warnings

The clip loads, but not as intended.

| Code | Problem | Quick fix |
|---|---|---|
| RFA004 | A bone has no rotation keys, so it gets no rotation relative to its parent. | Add the missing keys |
| RFA020 | A position key's control point is at (0, 0, 0): the bone swings through its parent's joint between keys. | Set the control points to Auto (Linear) |
| RFA021 | A rotation key is not unit length, so the game scales the bone's mesh too. | Normalise the quaternions |
| RFA022 | Ramp in plus ramp out is longer than the clip: as an action it never reaches full weight. | Set the ramps to *n* in, *m* out (values that fit) |
| RFA023 | Bone lengths differ from the character's other clips (more than 2 cm and 10 %): it will stretch the character. A new clip started from the bind pose often shows this. | Set the bone lengths from the reference clip |
| RFA024 | Another clip with the same name is visible to the game; only one is ever loaded. | Save as… a new name |
| RFA025 | A bone weight above 10 removes every state from that bone. | Set the weight to 10 |
| RFA026 | The clip starts and ends at the same time although it has keys. | Set start and end to the first and last key |
| RFA027 | A ramp is negative, so the game never ramps that end. | Set the ramps to *n* in, *m* out (the negative one becomes 0) |
| RFA028 | Two rotation keys are visibly apart but stored so that the game snaps between them instead of turning. | Re-quantise the keys within unit length |

#### Clip suggestions

Harmless tidy-ups.

| Code | Problem | Quick fix |
|---|---|---|
| RFA030 | Consecutive rotation keys point opposite ways (opposite hemispheres). The game turns the short way anyway; other tools may not. | Make the keys sign-continuous |
| RFA031 | A rotation key's unused padding is not zero. | Clear the pad words |

#### Mesh errors

| Code | Problem | Quick fix |
|---|---|---|
| V3C001 | The format version is not the one the game reads. | Re-export |
| V3C002 | More than 50 bones. | Merge or remove bones in the source and re-export |
| V3C003 | A bone's parent is not a bone of the mesh, or itself. | Make the bone a root |
| V3C004 | Bone parents form a loop. | Reparent one bone of the loop |
| V3C005 | A collision sphere follows a bone that does not exist. | Attach it to the root bone |
| V3C006 | A prop point is attached to a bone that does not exist. | Attach it to the root bone |
| V3C007 | A vertex is weighted to a bone that does not exist. | Re-skin (re-export or rebuild through glTF import) |
| V3C008 | A submesh has no LODs or more than 3. | Re-export with 1 to 3 |
| V3C009 | More than 7 textures in one LOD. | Combine textures into an atlas; a static mesh can also be split into submeshes |
| V3C010 | A triangle uses a vertex its batch does not have. | Re-export |
| V3C011 | A batch uses a texture slot the LOD does not have. | Re-export |
| V3C012 | The header's submesh or sphere counts disagree with the file. | Set the header counts to the sections' |
| V3C013 | A value is not a number. | Retype it, or re-export |
| V3C014 | The mesh cannot be saved (a count or size the format cannot hold). | Split into more batches or submeshes |
| V3C015 | A morph map entry points outside its batch. | Re-export |

#### Mesh warnings

| Code | Problem | Quick fix |
|---|---|---|
| V3C020 | A character vertex's weights do not add up to a full weight. | Normalise the weights in the source and re-export (glTF import normalises them) |
| V3C021 | A texture was not found in the mesh's folder, the search folders or the game (it shows grey). | Open search settings…; Locate the file… |
| V3C022 | A name fills its field with no room for the terminator. | Shorten the name |
| V3C023 | Two bones share a name (retarget, conform and glTF cannot tell them apart). | Rename bone *n* to *name*_2 |
| V3C024 | A collision sphere's radius is zero or negative. | Set the radius to 0.1 m |
| V3C025 | LOD distances are not increasing. | Sort the LOD distances |
| V3C026 | The file name is longer than 59 characters. | Save as… |
| V3C027 | The mesh has no submeshes: it holds no geometry, so the game draws nothing for it. | Re-export the mesh |
| V3C028 | A `.v3c` has more than one submesh: the game keeps only the last, so the others do not appear. A warning, not an error, since the file still loads. | Use the fix to merge them (it also makes an atlas beside the mesh when the result would use more than 7 textures), or re-export as one object |
| V3C029 | Triangles have planes facing the other way from their own winding (no stock mesh has one), so one of the two is reversed: when the mesh looks inside out, it is the triangles. | Reverse the triangles (and normals) to face the way their planes do; or Recompute the planes from the triangles |
| V3C030 | A submesh's bounding box has its minimum above its maximum on an axis, usually from an exporter that mirrored the mesh after measuring it. | Swap the bounding box's corners |

#### glTF mesh import findings

Shown in the **PRE-FLIGHT** list of **Import Mesh from glTF**. Errors disable **Import**.

| Code | Kind | Finding | What to do |
|---|---|---|---|
| MI001 | Error | More than 50 bones (or more than 255). | Remove or merge helper bones, or keep an existing mesh's skeleton. |
| MI002 | Error | A name is too long or not plain Latin letters (bones and spheres 23 characters, submeshes 23, textures 31, prop points 67). | Rename it in your 3D tool. |
| MI003 | Error | More than 3 LODs. | Keep at most three; name them `_LOD0`, `_LOD1`, `_LOD2`. |
| MI004 | Error | More than 7 textures in one LOD (or more than 255 materials). | Merge materials or bake them onto a shared texture. |
| MI005 | Info | A material's geometry was split into several batches. | Nothing; it is automatic. |
| MI006 | Warning | Vertices with no bone weights were bound to the mesh node's bone or the root (they will not bend). | Weight-paint them if they should follow another bone. |
| MI007 | Warning | Vertices weighted to more than 4 bones were reduced to the 4 strongest. | Limit influences to 4 in your 3D tool (Blender: Weights › Limit Total). |
| MI008 | Warning / Info | Points or lines were skipped; strips or fans were converted. | Only triangles are imported. |
| MI009 | Info | Missing normals were generated. | Export normals if the smoothing looks wrong. |
| MI010 | Warning | Vertices have no texture coordinates. | Add a UV map. |
| MI011 | Warning | A joint matches no bone of the kept mesh; its vertices go to the nearest matched parent. | Rename the joint, or weight its vertices to an existing bone. |
| MI012 | Info | Geometry replaced; the existing skeleton, spheres and prop points are kept. | Nothing. |
| MI013 | Error | No triangle geometry. | Export the mesh objects too, not only the armature. |
| MI014 | Warning | LODs were renumbered. | Check the order; name objects `_LOD0`… to control it. |
| MI015 | Warning | Weights to joints that are not bones were dropped. | Weight only to deforming bones. |
| MI016 | Info | A skinned file was built as a static mesh; the skin is ignored. | Choose Character to keep the skin. |
| MI017 | Warning | A character was asked for but there is no skeleton. | Add an armature, or build a static mesh. |
| MI018 | Warning | The bind matrices do not fit; the bind pose was rebuilt from the nodes. | Apply transforms in your 3D tool and re-export. |
| MI019 | Info | Vertex weights that do not add up exactly were kept as stored. | Usually harmless. |
| MI028 | Warning | A character has more than one submesh; the game keeps only the last. | Join the objects before exporting, or merge them with the fix of V3C028 after importing. |
| MI099 | Error | The mesh could not be built. | The message names the limit; fix it and import again. |

#### OBJ mesh import findings

Shown in the **PRE-FLIGHT** list of **Import Mesh from OBJ**, beside the glTF codes above that apply to any mesh
(names, LODs, textures per LOD).

| Code | Kind | Finding | What to do |
|---|---|---|---|
| MI020 | Warning / Info | Lines, points, curves or other statements were ignored; vertex colours were dropped. | Nothing: only faces are geometry the game draws. |
| MI021 | Warning | The material library (`.mtl`) was not found or could not be read; texture names come from the material names. Also reported when an OBJ becomes a group file. | Keep the `.mtl` beside the `.obj` under the name its `mtllib` line gives. |
| MI022 | Info | A material has no texture map (its name is used), or faces have no material (they get `default.tga`). | Set a diffuse image (`map_Kd`) on each material in your 3D tool. |
| MI023 | Info | Polygons with more than three corners were triangulated. | Triangulate in your 3D tool first to control how they split. |
| MI024 | Info | Triangles with no area were kept; they draw nothing. | Merge vertices by distance in your 3D tool. |
| MI025 | Warning | OBJ has no bone weights: every vertex follows the nearest bone of the kept skeleton. | For real skinning, weight the mesh in your 3D tool and import glTF. |
| MI026 | Info / Warning | Cairn's metadata lines restored the mesh, or some were damaged and ignored. A file exported with one LOD also leaves out the materials only the other LODs use, and a mesh without bones the prop points that were on bones (a warning). | Nothing, or export from Cairn again. To keep prop points on bones, use a character's skeleton. |
| MI027 | Info | The file was read as Z-up, or scaled. | Nothing; it confirms the options. |
| MI028 | Warning | A character has more than one submesh; the game keeps only the last. | Join the objects before exporting, or merge them with the fix of V3C028 after importing. |

#### Exporter and PS2 mesh codes

| Code | Kind | Meaning |
|---|---|---|
| LEG001 | Error | The file is damaged or an early Red Faction II prototype; it cannot be converted. |
| LEG100 | Info | What converting this mesh or Red Faction II clip approximates (shown on every exporter, PS2, Red Faction II or Red Faction for N-Gage mesh tab and Red Faction II clip tab). |

### Animations and meshes settings

**Tools › Settings…**. APPEARANCE, 3D VIEWPORT MOUSE, RED FACTION FOLDER and SEARCH FOLDERS are on the **General** page and apply to
every module (see [The Cairn window](USAGE.md#the-cairn-window)); the sections below are on the **Animations and
meshes** page.

| Section | Options |
|---|---|
| LIBRARY | What double-click (or Enter) on a library entry does: **Preview on the current document (default)** or **Always open in a new tab**. |
| VIEWPORT | What every viewport shows (the viewport toolbar changes the same settings): **Mesh** (**Textured**, **Flat**, **Wireframe**, **Hidden**), **Skeleton**, **Bone names**, **Grid and axes**, **Collision spheres**, **Prop points**, **Root motion path**, **Edges on the mesh**, **Statistics**, **Full bright**, **Perspective**, **Bind pose**, **Background**. |
| TIME DISPLAY | **Frames** (30 fps), **Seconds**, **Ticks**. |
| RESOLVED SEARCH ORDER | Where the active file (or any open file) looks for meshes, tables and textures, in order. |

**OK** applies the settings (and rebuilds the library when the game folder or search folders changed); **Cancel**
discards them. File associations for `.rfa`, `.v3c`, `.v3m` and the exporter and PS2 meshes are set with the other
types under **Tools › File Associations…**.

### Saving clips and meshes

- Each tab keeps an undo history of its last 200 steps. Drags and runs of number-box steps are one step each.
- A file opened from inside a `.vpp` is never written back there: **Save** asks where to write a copy, and the
  suggested folder is never the game folder.
- A file with errors asks once before saving ("Save with errors": **Save anyway** or **Cancel**).
- A file that breaks a limit of the format cannot be written; the message says which.
- Saving onto a file open in another tab is refused (the two tabs would overwrite each other).
- New documents (a new clip, a retarget result, an import) stay marked unsaved until you save them, even after
  undoing back to their first state.
- **Save All** (**Ctrl+Alt+S**) saves every changed tab and lists any that could not be saved.
- No save, export, extract or retarget output defaults to the game folder, and writing a retargeted clip there asks
  first: that folder holds the game's own files (and the game loads assets only from packfiles, not loose files).
- If a file open in a tab changes on disk, an unchanged tab reloads it; a tab with unsaved changes shows **Reload**
  and **Keep mine**. If the file is deleted or renamed, the tab keeps its contents and shows **Keep editing**.
- Unsaved clips and meshes are covered by Cairn's crash recovery like any other tab (see
  [The Cairn window](USAGE.md#the-cairn-window)). Retarget profiles are kept in `%APPDATA%\Cairn\profiles`.

### Animations and meshes keyboard shortcuts

Shortcuts marked "(viewport)", "(timeline)" and so on work while that area has keyboard focus; click it first.
**F1** in a clip or mesh tab opens the RFA & V3C format reference; **Help › Keyboard Shortcuts** lists every
shortcut Cairn binds.

**Files and tabs**

| Keys | Action |
|---|---|
| Ctrl+N | New clip for a character mesh |
| Ctrl+O | Open clips or meshes |
| Ctrl+S / Ctrl+Shift+S / Ctrl+Alt+S | Save / Save as / Save all |
| Ctrl+W, or middle-click a tab | Close the tab |
| Ctrl+Shift+T | Reopen the last closed tab |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| Ctrl+E | Export to glTF |
| Ctrl+I | Import animation from glTF |

**Editing**

| Keys | Action |
|---|---|
| Ctrl+Z | Undo |
| Ctrl+Y or Ctrl+Shift+Z | Redo |
| Up / Down, wheel (Shift: ×10) | Step a number box |
| Enter / Esc | Commit a number box / put the old value back |
| F2 | Rename the selected bone, sphere, prop point, submesh or material texture |
| Del (structure tree) | Remove the selected sphere or prop point |
| Alt+Up / Alt+Down (structure tree) | Move the selected bone up / down in the index order |

**View and playback**

| Keys | Action |
|---|---|
| Ctrl+Shift+L / I / M | Show or hide the library / inspector / bottom panel |
| Ctrl+Shift+P | Play or pause from anywhere |
| Space (viewport, time bar, timeline) | Play or pause |
| Left / Right (viewport, time bar, timeline) | Step one frame |
| Shift+Left / Shift+Right (time bar) | Step ten frames |
| Home / End (viewport, time bar) | First / last frame |
| Alt+drag on the time bar | Scrub without snapping to frames |
| F1 | RFA & V3C format reference |

**Viewport**

| Keys or mouse | Action |
|---|---|
| Left-drag / middle-drag or Shift+left-drag / wheel | Orbit / pan / zoom towards the cursor |
| Click a joint / Ctrl+click | Select a bone / add or remove one |
| Click a collision sphere or prop point (mesh tabs, shown) | Select it; click the same spot again for the next thing under the cursor |
| Esc | Clear the bone selection (or cancel a gizmo drag) |
| F, or Ctrl+Shift+F | Frame the selection or everything |
| 1 / 3 / 7 | Front / side / top view |
| 5 | Perspective or orthographic |
| Q / E / W | Select / rotate / move tool (clip tabs: bones; mesh tabs: bone binds, spheres, prop points) |
| Drag a sphere's outline or grip (mesh tabs, move tool) | Change its radius |
| Ctrl while dragging the gizmo | Snap to 5° or 1 cm |
| Drag a library entry onto the viewport | Preview it |

**Timeline**

| Keys or mouse | Action |
|---|---|
| Click / Ctrl+click / Shift+click a key | Select / toggle / add |
| Drag on empty space | Box-select (Ctrl or Shift: add) |
| Drag a selected key (Alt: free) / Ctrl+drag | Move / copy the selected keys |
| Drag a ruler grip, or Alt+drag the first/last selected key | Scale the selection about the playhead |
| Double-click a key | Open it in the Key inspector |
| Click a mark in the "All keys" row | Select every key at that time |
| Drag a start/end triangle | Change the clip's start or end |
| Del or Backspace | Delete the selected keys |
| Ctrl+C / Ctrl+X / Ctrl+V | Copy / cut / paste at the playhead |
| Ctrl+Shift+V | Paste mirrored |
| K | Key the selected bones at the playhead |
| Ctrl+A / Esc | Select every key / clear the selection or cancel a drag |
| Home | Fit the clip into view |
| Ctrl+Plus / Ctrl+Minus, Ctrl+wheel | Zoom |
| Shift+wheel or middle-drag | Pan in time |
| Up / Down | Previous / next bone |
| Click a row name (Ctrl, Shift) / its arrow | Select bones / expand a branch |
| Double-click a row name | Select every key of that bone |

**Clip tools and retarget**

| Keys | Action |
|---|---|
| Ctrl+Alt+T | Trim / crop to range |
| Ctrl+Alt+H | Shift in time |
| Ctrl+Alt+R | Retime |
| Ctrl+Alt+V | Reverse |
| Ctrl+Alt+B | Resample (bake) |
| Ctrl+Alt+D | Reduce keys |
| Ctrl+Alt+F | Offset the selected bones |
| Ctrl+Alt+G | Compare with another clip |
| Ctrl+R | Retarget the active clip |
| Alt+Down on a bone map row's source box | Change that bone's source |

**Library, table usage and problems**

| Keys or mouse | Action |
|---|---|
| Double-click or Enter | Preview on the tab in front (see [Animations library](#animations-library)) |
| Ctrl+double-click, Ctrl+Enter or middle-click | Open in a new tab |
| Esc (filter box) | Clear the filter |
| Double-click or Enter (Table usage row) | Preview the clip on a mesh row / open a clip row |
| Ctrl+C (Table usage row) | Copy the table line (on a list row, the whole list) |
| Click a row, or Up / Down / Enter (Problems) | Select what the problem points at |

## Effects (VFX)

### Effect format primer

- **Sections.** An effect is a list of sections: meshes, particle systems, dummies (named points other things attach
  to), lights, spacewarps (forces that act on particles) and materials. Objects may name a parent; the hierarchy is
  for authoring and is what the outliner shows, but the game does not combine parent and child transforms: every
  stored transform is absolute.
- **Time.** Effects run at 15 frames per second. Times are stored in ticks, 320 per frame and 4800 per second. The
  header's end frame should match the longest object.
- **Mesh animation.** A mesh can be static, keyframed (translation, rotation and scale keys), per-frame transforms,
  or morph (a full vertex set per frame). Meshes appear at their start frame and disappear after their end frame.
- **Loop and one-shot.** The file does not say how it plays; the game code that spawns it decides. Effects spawned by
  explosions and impacts play once; glows and other attached effects usually loop. A looping effect restarts from the
  first frame; a one-shot effect plays once and its meshes disappear; some callers hold the last frame.
- **Format versions.** Stock files use several versions of the format. Cairn opens, plays and saves all of them
  unchanged; editing needs the current version, and new effects are written in it.

### Effect menu and outliner

**Effect menu.**

- **Add** › **Primitive…** (plane, facing quad, facing rod, disc, ring, cylinder, cone, sphere or box), **Particle
  system**, **Dummy**, **Light**, **Spacewarp**, **Material**.
- **New from template** › Additive flash, Scrolling beam, Ring shockwave, Particle fountain.
- **Loop**, **One-shot**, **Hold last frame** (preview playback mode).
- **Convert to current format**.
- **Edit** › **Rename** (**F2**), **Duplicate** (**Ctrl+D**), **Delete** (**Del**), **Move up** (**Alt+Up**), **Move
  down** (**Alt+Down**), **Select all of this type**, **Isolate in preview**, **Show all in preview**.
- **Vertex mode** › **Vertex mode** (**Tab**), **Select all** (**Ctrl+A**), **Invert selection** (**Ctrl+I**),
  **Select connected** (**L**), **Grow selection** (**Ctrl+Plus**), **Shrink selection** (**Ctrl+Minus**), **Delete
  vertices** (**Ctrl+Delete**), **Merge to centre** (**M**).
- **Auto-key**, **Local axes**, **Pivot mode** (toggles).
- **Keys** › **Insert key (all tracks)** (**K**), **Insert translation key**, **Insert rotation key**, **Insert scale
  key**, **Delete keys at playhead**.

**File menu.** **File › Import › Effect** › **glTF as effect…**, **Geometry from mesh (V3M/V3C)…**, **Objects from
another effect…**; **File › Export › Effect as glTF…**.

**Outliner.** **Scene Root** with the objects by parent, then **Materials**. A check box shows or hides each object in
the preview. Right-click: **Rename**, **Duplicate**, **Delete**, **Parent**, **Move up**, **Move down**, **Select all of
this type**, **Isolate in preview**, **Show all in preview**, **Add**.

**Effects library** (left pane). Every `.vfx` in the game's packfiles and your search folders, with its source, the
tables that use it, frame count, object count and version. The filter matches names, sources and tables.

### Effect inspectors

| Tab | Fields, in order |
|---|---|
| **Effect** | Format version, End frame, Length, Playback mode; Contents: Meshes, Particle systems, Dummies / lights, Space warps, Materials, Sections. |
| **Object** (mesh) | Name, Parent; Flags; Timing (Frame rate, Start time, Frame count, Lengthen by, Animation with **Static** / **Per-frame** / **Keyframed** / **Morph** conversions); Facing (at the playhead): Width, Height, Apply size to all frames, Rod up (facing quads and rods); Material slots; Geometry (Vertices / faces, Bounds); Pivot. |
| **Object** (particle system) | Name, Parent; Emission (Start, Particle count, Lifetime, Lifetime variation, Emitter); Particle flags; Tail distance, Shrink and Fade at birth and death; Space warps; per-frame values (width, height, drop size, speed, speed variation, birth rate). |
| **Object** (dummy, light, spacewarp) | Name, Parent; Animation (Frame count); At the playhead (Position and the type's values). |
| **Material** | Materials (Add, Duplicate, Select users, Remove with reassignment); Appearance: Type, Additive, Texture 1 (and 2) with start frame, rate and playback, Fps, Colour, Specular, Gloss, Reflection; Opacity, Self-illumination (and Mix) tracks. |
| **Keys** | The keys selected in the timeline: time (frames or ticks) and value. |
| **Vertices** | In vertex mode: selection, positions, faces, UV offset / scale / scroll and rotation, Make morph mesh. |

### Effect viewport, timeline and shortcuts

**Viewport.** Orbit camera and grid. The bar above it has **Auto-key**, **Local axes**, **Pivot mode** and **Vertex
mode**. Click to select objects (or vertices in vertex mode); the gizmo moves (**W**), rotates (**E**) or scales (**R**)
the selection, **Q** hides it. With auto-key on, a gizmo drag on a keyframed mesh adds a key at the current frame.
Meshes are drawn with alpha-blended, additive and fullbright materials, animated textures, facing quads and rods
turned to the camera, and particles as sprites.

**Transport.** First / previous key / previous frame / play / next frame / next key / last, the loop toggle, the frame
readout and playback speed.

**Timeline** (bottom pane). One row per object with a bar for its active range; expand a row for its tracks (frame
transforms or translation, rotation and scale keys, and the opacity and self-illumination of its material). The
toolbar has Move / Rotate / Scale, **Key**, delete selected keys, expand all, **Auto-key** and **Local axes**; the
right-click menu inserts and deletes keys at the playhead. **Shift** at the start of a drag edits every frame of
per-frame data; **Alt** drags keys between frames.

**Shortcuts.** **W** / **E** / **R** / **Q** tools; **K** insert key; **,** and **.** previous and next frame;
**Shift+,** and **Shift+.** previous and next key; **Home** / **End** first and last frame; **F2** rename; **Ctrl+D**
duplicate; **Del** delete; **Alt+Up** / **Alt+Down** reorder; **Tab** vertex mode, **Esc** leaves it; **Shift+F**
vertex scope (current frame or all frames).

**Status bar.** Format version, frame count, object count, playback mode and the auto-key / axes state.

### Effect settings

**Tools › Settings… › Effects.** Editing: **Auto-key**, **Local axes** and **Pivot mode** (the same switches as the menu
and bars). Layout: reset the object list and inspector widths.

### Effect glTF exchange

- A current-format effect exported by Cairn loads in REDUX, and importing that file again gives back the identical
  `.vfx`.
- Files written by REDUX import identically.
- `.gltf` + `.bin` is the form REDUX reads; `.glb` is also offered.
- A plain glTF from Blender imports as new objects: node animation is sampled at 15 frames per second, morph targets
  become morph frames, and materials are matched by name, with their textures renamed to `.tga`. Skins, cameras and
  PBR material values are not carried.

### Effect preview accuracy

Exact: geometry, morph frames, keyframe and per-frame motion, visibility windows, facing quads and rods, material
tracks and animated textures, and particle births, lifetimes, sizes, fades and gravity (particles are simulated with
a fixed seed, so they look the same every time but not exactly like any one run in the game).

Approximate:

- Forces from spacewarps: particles under a spacewarp move only roughly as in the game.
- Streak (drop) particles are drawn as round sprites, not stretched along their motion.
- All particles are drawn fullbright, and a particle system sorts as one against meshes.
- Particle speeds: the game's speed unit is not fully confirmed, so travel distances may differ.
- Blending approximates the game's renderer; check additive and alpha materials in the game.

### Effect problem checks

The **Problems** tab reports: format versions the game cannot load; faces that refer to missing vertex records (the
game crashes on these); indices out of range; textures that cannot be found; parents that are not in the file (shown
as information, since they may be bones or props outside the effect); timing that does not add up, including an end
frame that does not match the longest object; duplicate or empty names; particle systems naming spacewarps that do not
exist; unused materials. Double-click an entry (or press **Enter**) to select what it refers to; **Fix** applies a
quick fix as one undo step.

| Code | Kind | Problem | What to do |
|---|---|---|---|
| VFX001 | Error | A version the game does not load (it loads 0x30000 to 0x40006). | Export the effect again. |
| VFX002 | Error | A version from 0x40000 to 0x40004, which the game refuses. | Save the file as version 0x40006. |
| VFX003 | Info | An older version, which the game loads and Cairn does not edit. | Convert it to edit it. |
| VFX004 | Error | A face uses a face-vertex record its mesh does not have; the game crashes. | Export the mesh again. |
| VFX005 | Error | A face or record names a vertex the mesh does not have; the game crashes. | Export the mesh again. |
| VFX006 | Error | A face's material is not one of its mesh's slots. | Choose an existing slot. |
| VFX007 | Error | A mesh's slot names a material that does not exist. | Choose an existing material. |
| VFX008 | Error | A particle system names a material that does not exist. | Choose an existing material. |
| VFX009 | Warning | A texture was not found. | Add it, correct the name, or check the search folders. |
| VFX010 | Info | A name the game replaces with the texture of the object the effect is on. | Nothing. |
| VFX011 | Warning | A texture that is not `.tga` or `.vbm`. | Use one of those: the game looks the name up as written. |
| VFX012 | Info | A parent that is not in the file; it may be a bone or prop point outside it. | Nothing; it has no effect on playback. |
| VFX013 | Warning | A mesh's frame count does not match its start, end and frame rate. | Correct it: the game plays the stored count. |
| VFX014 | Warning | A mesh starts after the effect ends and is never drawn. | Move it earlier or extend the end frame. |
| VFX015 | Info | The end frame is not that of the longest object. | Check that the effect stops or loops where it should. |
| VFX016 | Warning | An empty or repeated object name. | Give every object its own name. |
| VFX017 | Warning | A particle system names a spacewarp that is not in the file. | Correct the name. |
| VFX018 | Info | A particle value outside the range of the stock effects. | Try it in the game. |
| VFX019 | Info | A material nothing uses. | Remove it. |
| VFX020 | Info | A feature no stock effect uses. | Try it in the game; the preview may be approximate. |
| VFX021 | Error | A value that is not a finite number. | Export the effect again. |
| VFX022 | Warning | Faces with no area. | Remove them in the modelling tool. |
| VFX023 | Warning | A mesh without vertices or faces. | Remove it or export it again. |
| RFE001 | Info | A part of a Red Faction II effect was converted exactly. | Nothing. |
| RFE002 | Info | A part of a Red Faction II effect was approximated. | Compare the converted effect with what the message says. |
| RFE003 | Info | A part of a Red Faction II effect was left out: Red Faction has nothing for it. | Nothing. |

### Red Faction II effects

**Format.** `.rfe` ("FEFR", version 3, then a u32 1), read as the PC game's loader reads it: duration (s) and bounding
radius; 24-byte texture names; materials (texture, blend bits, track 1 and the opacity track, both keyed in seconds);
mesh objects (facing 0/1/2, material, position, rotation and scale keys spread evenly over the duration, one static
Red Faction II mesh body each); emitters (shape, flags, material, slots, radius, streak, speed variance, launch cone,
lifetime and its variance, fade and size envelopes, width and height, spawn cone, acceleration, position and rotation
keys, birth rate and speed tracks in seconds). The file must end after the last emitter. Six stock Botmatch files
(`fan`, `fan2`, `fire_tiny`, `gib2`, `stm_red_lg`, `stm_red_md`) use an older layout the PC game refuses; Cairn says
so and stops. Damaged files are refused with the offset; so is a duration over 600 s (the stock effects last at most
16.67 s).

**Tab.** Read-only: no edits, **Save** and **Save As** off. Banner with **Convert…**; facts on the right (textures
with the pack each was found in, materials, mesh objects, emitters, preview approximations); transport at 30 fps with
loop. Textures are searched in `<name>_vfx.peg`, `<name>.peg`, the other packs of the folder or
packfile that hold them, `always_loaded.peg` (Permanent_data), then the rest of the install (pack directories are
indexed once per session for each folder or packfile, known by its full path).

**Preview.** Exact: mesh keys (n keys over the duration, lerp and short-way slerp, T·R·S, the game's matrix
convention), material tracks, the 1/30 s particle step, birth rate per second, launch speed, life and speed variance,
gravity (9.8 m/s²), the constant acceleration, rectangle (local X by Z) and sphere spawns, launch along local −Y, the
launch and spawn cones (uniform over the cap), fade and size envelopes, particle size twice the radius, the first
opacity value for particles, facing meshes (both modes turn the mesh's local +Z to the camera: facing 1 points it at
the camera with local Y nearest the keyed Y, facing 2 turns about the keyed Y axis), meshes drawn from both sides.
Approximated: blend bit 1 ignored, bit 4 drawn additive; track 1 as self-illumination; emitter flag bit 2 ignored; streak length
(streak / 30 s of travel); particle colour and lighting (drawn unlit); the per-particle random value; `.vbm` textures
at 15 fps; random sequences.

**Conversion to `.vfx`** (version 0x40006; Convert to, the banner, **Convert effects…**):

| Red Faction II | Red Faction | |
|---|---|---|
| Mesh body, mesh keys | Mesh with keyframes at the key times (whole ticks), straight-line tangents, no ease | exact |
| Material texture, opacity track, blend bit 2 | Texture (translated or kept), opacity every 1/30 s, additive | exact |
| Track 1, blend bit 4, facing 1 / 2 | Self-illumination, additive, facing quad of the mesh's X by Y size / facing rod; facing 2 lying flat across its axis: a plain mesh | approximated |
| Rectangle / sphere shape, slots, radius, lifetime ± variance, gravity, envelopes, speed | Type 0 / 1, count, drop size, lifetime ticks ± variation, flag 0x2, fade and shrink, frame speed | exact |
| Birth rate, emitter keys | Per tick, per 1/15 s frame | approximated |
| Launch cone, rectangle speed variance, sphere spawn cone, streak | Per-axis speed variation, whole sphere, drops with a tail | approximated |
| Acceleration, blend bit 1, flag bit 2, per-particle random value | (none) | dropped |

A facing mesh flat in its local XZ or YZ plane is edge-on to the camera in the game, so it never shows there; it
converts the same way and the report says so. Red Faction II draws effect meshes from both sides, Red Faction only
their front faces (an axis-facing mesh kept as a plain mesh gets its back faces added). The end frame rounds an odd number of 1/30 s up (the last pose holds
1/30 s). Every approximation of the effect is
in the window and in the converted tab's **Problems** as notes RFE001 (exact), RFE002 (approximated) and RFE003
(dropped). Outputs never replace the source or a Red Faction II file; a taken name gets `name (2).vfx`. Textures:
translated to Red Faction names (REDUX's tables, default) or kept, written as `.tga` from the packs (first frame of
an animated one); textures not found are named in the report. Into a packfile, a texture it already holds (or that
an earlier effect of the same batch added) is not added again unless **Replace** is set; the `.vfx` takes a free
name. In a batch, an effect that fails is listed in the summary and the rest are converted.

## Packfiles (VPP)

### Packfile menus and toolbars

**Packfile menu.** **Add files…**, **Add folder…**; **Extract selected…** (**Ctrl+E**), **Extract all…**, **Extract as
PNG…** (the selected images, and every texture of selected `.peg` entries, as PNG files; animations as numbered
frames); **Remove** (**Del**), **Rename** (**F2**), **Replace…**, **Select all of type** (every entry with the selected
entry's extension); **Sort by** › **Name**, **Type**, **Size** or **Original order** (reorders the entries inside the
packfile, one undo step); **Convert images to DDS…** (**Ctrl+Shift+D**); **Convert to .tga…** (selected `.peg`
entries); **Convert meshes and animations…** (the selected meshes Cairn converts, and Red Faction II animations);
**Convert sounds…**; **Convert levels…** (the selected `.rfl` and `.rfg` entries); **Validate** (checks the packfile now, including whether added files changed on disk).

**Right-click menu.** **Open** (**Enter**), **Open with…**, **Open in Cairn**; **Extract to…** (**Ctrl+E**), **Extract
here** (once the packfile has been saved somewhere), **Copy name** (the selected names as text); **Rename** (**F2**),
**Replace…**, **Convert to DDS…**, **Convert to .tga…** (when the selection holds a `.peg`), **Convert to** (one
selected entry: every conversion for its type, as in **File › Convert to**), **Convert meshes and animations…**,
**Convert sounds…**, **Convert levels…**, **Remove** (**Del**); **Select all of this type**. **Open in Cairn** is offered for the types
Cairn opens.

**Toolbars.** Above the list: **Add files…**, **Add folder…**, **Extract…** (the selection, or everything when nothing
is selected), **Remove**, **Rename**, the filter box and the type filter. With a packfile in front, the main toolbar
adds add-files and extract buttons and **Autoplay sounds**.

**File types panel** (left pane). Every group and type in the packfile with its count and a check box, **Show all
types**, and how many entries are shown. A **Problems** group appears while the packfile has a problem it can filter
by: **Names longer than 31 characters (n)** lists the textures, sounds and fonts whose names the game cuts off. It
disappears (and is unticked) once no entry has the problem.

**Keyboard** (file list focused). **Enter** opens the selection in its Windows programs, **Ctrl+E** extracts,
**Ctrl+C** copies as files, **Del** removes, **F2** renames, **Ctrl+A** selects every entry shown; typing letters
jumps to the first entry whose name starts with them. Double-click opens an entry.

**Filter box.** Matches part of a name, ignoring case; `*` and `?` work as wildcards. **Esc** clears it. While a filter
is on, the toolbar and the File types panel say how many entries are shown ("120 of 2,568 shown").

### Packfile file list columns and Info

| Column | Shows |
|---|---|
| **Name** | The entry name. |
| **Type** | A plain description, such as "Targa image" or "Character mesh". PS2 types: **PS2 texture pack**, **PS2 static mesh**, **PS2 character mesh**, **PS2 sound effect**, **PS2 music**. In a Red Faction II packfile group: **RF2 texture pack**, **RF2 level**, **RF2 static mesh**, **RF2 character mesh**, **RF2 animation**, **RF2 effect**, **RF2 table**, **RF2 music**, **RF2 cutscene script**. Red Faction for N-Gage types: **X-Forge scene** (`.xff`), **X-Forge particle system** (`.pr3`), **X-Forge archive** (`.cfl`), **PCX image** (`.pcx`), **FastTracker 2 music** (`.xm`). |
| **Size** | The size; the tooltip has the exact byte count. |
| **State** | Empty for an entry as saved; **added**, **replaced** or **renamed** for a pending change. The tooltip says where new data comes from, or the old name. |
| **Info** | One line read from the file's header, filled in shortly after the packfile opens. The tooltip shows the whole line; sorting by Info compares numbers by value. Pending entries are read from their source files. |

| Type | Info, for example |
|---|---|
| Level (`.rfl`) | `Regicide by --ReWiReD-- (Tuesday, August 06, 2002 at 01:30:23)`: name, author and save time in your time zone |
| Targa image (`.tga`) | `256x256, 24-bit, RLE compressed` (or `uncompressed`; `8-bit paletted`, `8-bit greyscale`) |
| DDS image (`.dds`) | `512x512, DXT1, 10 mipmaps` (`cube map` when it is one) |
| Volition bitmap (`.vbm`) | `128x128, 8 frames, 15 fps`; a single frame shows its pixel format |
| PNG, JPEG, Photoshop | `256x256, 24-bit`; `.psd` adds its channels |
| Sound (`.wav`, `.aif`, `.ogg`, `.mp3`) | `22,050 Hz, 16-bit mono, 1.2 s`; `44,100 Hz stereo, 3:05` (MP3 adds its bitrate) |
| PS2 sound (`.vse`, `.vmu`) | `22,050 Hz mono, 1.4 s, PS ADPCM`, with `, loops` for a looping sound |
| Mesh (`.v3m`, `.v3c`) | `3 submeshes, 1,234 triangles`; `30 bones, 560 triangles, 3 LODs` (triangles of the most detailed LOD) |
| Animation clip (`.rfa`) | `79 frames, 2.6 s, 45 bones` (`morph` when it carries vertex animation) |
| Effect (`.vfx`) | `16 frames, 1.1 s, 7 objects` |
| Animated texture (`.atx`) | `8 frames, 100 ms each, loop` |
| Table (`.tbl`) | `weapons table, 30 entries`; `level info, 3 settings`; otherwise its kind and line count |
| Text, font, editor group | `67 lines`; `69 glyphs, 49 px high`; `3 groups` |
| PS2 texture pack (`.peg`) | `PEG v6: 28 textures (6 animated, 3 MPEG-2 compressed)` |
| A file converted from a `.peg` | `64x64, from PS2 8-bit indexed, 32-bit palette, 3 mips (level 0 kept)`; a frame adds `frame 2 of 12`; a background `640x448, from PS2 MPEG-2 (6 tiles)` (adds `black below 25 transparent` when black was made transparent) |
| PCX image (`.pcx`) | `64x64, 8-bit paletted, RLE compressed` (or `24-bit`; `uncompressed`) |
| FastTracker 2 music (`.xm`) | `FastTracker 2 v1.04, 4 channels, 2:16`: format, channels, length |
| X-Forge scene (`.xff`) | `level, 76 meshes, 2,251 triangles, 12 textures, 3,333 ms animation`: kind (level, character or model), meshes, triangles, textures, the longest animation track |
| X-Forge particle system (`.pr3`) | `6 frames, 500 ms life, up to 3 particles` |
| An entry of a `.cfl` archive that cannot be read | `corrupt` or `compression not supported` |
| An entry of a `.cfl` archive the open did not check (CFL005) | `not checked` (it is not unpacked to fill the column) |

Types Cairn does not read leave the cell empty. Data that cannot be read as its type shows a dim *unreadable* (the
tooltip says why); an entry whose content is another type than its name says names it first (`DDS data: 512x512,
DXT1, 10 mipmaps` for a `.tga` that holds a DDS texture).

### Packfile preview and details panes

| Type | Preview |
|---|---|
| `.tga`, `.dds`, `.png`, `.jpg`, `.vbm`, `.pcx` | Image on a checkerboard: **Fit**, **100%**, wheel zoom, **Alpha**; mip level for `.dds`; play, pause and frame steps for an animated `.vbm`. |
| `.wav`, `.ogg`, `.aif`, `.mp3`, `.vse`, `.vmu`, `.xm` | **Play**, **Stop**, position slider, time, clickable waveform (none for `.mp3`). Compressed sounds (Ogg Vorbis, ADPCM `.wav`, the stock `.aif` files, PS ADPCM) play too; an `.xm` plays its render (see [XM music](#xm-music)). |
| `.vf` | A summary line, the sample text and every character drawn with the font. |
| `.tbl` | The table, read-only, highlighted and foldable. |
| `.txt`, `.log`, `.gltf` and other text | Numbered lines, the detected encoding, **Wrap** (on by default), **Find** (**Ctrl+F**, **F3** / **Shift+F3**), **Copy** (**Ctrl+C**: the selected lines, or everything). |
| `.v3m`, `.v3c`, `.v3d`, `.vcm`, `.rfm`, `.rfc` | The mesh with its textures, display toggles and orbit camera (exporter and PS2 meshes as they convert). |
| `.rfa` | The clip on a character mesh with the same bone count (from the packfile first, then the game). |
| `.vfx` | The effect playing. |
| `.atx` | The animated texture playing, with its alpha mask, wrapping, scroll, alpha cutoff and detail texture. |
| `.peg` | The pack's textures (size, format, mip levels, frames) above the selected one; an animated texture plays; MPEG-2 backgrounds show with black as transparent when that setting is on, or are marked as not converted when decoding is off. |
| `.rfl`, `.rfg` | The level or group file in 3D with its textures (from the packfile first), with the toolbar of a level tab (**Compiled**/**Brushes**, **Faces**, **Objects**, **Lighting**, **Fly**, **Frame**); object markers start hidden. |
| `.rfm`, `.rfc` (Red Faction II) | The mesh with its textures from the group's `.peg` packs. |
| `.rfa` (Red Faction II) | The clip playing on the Red Faction II character of the group that fits it best, converted on the fly with its textures (see [Red Faction II animation conversion](#red-faction-ii-animation-conversion)). |
| `.xff` (Red Faction for N-Gage) | A model or character as it converts, with its textures from the archive (a character plays its walk loop, with a play bar), or a level in 3D as a `.rfl` previews. |
| anything else | The first 4 KB in hex. |

Mesh, clip, effect, animated texture, PEG, table, font, bitmap, sound (all but `.mp3`), level and group file previews
have **Open in Cairn**. Entries over 48 MB wait for **Preview anyway**, because previewing reads the whole file into memory.

**Details pane.** **Name**, **Original name** (after a rename), **Type**, **Size**, **Game** (**Loaded by the game** or
**Not loaded by the game**), **Offset** in the packfile or **Source** (the file a pending entry comes from), **State**
and the entry's **Problems**; then the facts for its type: image size, format, mipmaps and alpha; sound codec, rate,
channels and duration; a mesh's submeshes, LODs, bones and materials; a clip's bones, frames and duration; an effect's
version, frames, objects and materials; a table's lines and encoding; a level's groups (Level, Properties,
Statistics, Alpine Faction, References, Preloads, Notes, Sections). A banner warns when an entry's content does not
match its name (for example a `.wav` that is really a web page). **Copy all** copies everything as text.

**Level references** say **in this packfile**, **in the game data**, **missing**, or, without a game folder or search
folders, **not checked**.

### Packfile bars and status bar

- **The packfile was changed on disk by another program**: **Reload** reads it again (pending changes are lost);
  **Keep mine** hides the bar, but saving stays blocked until you reload.
- **The packfile was deleted or renamed on disk**: use **File › Save As…**.
- **A work copy was changed outside the packfile**: **Update packfile** or **Ignore** (the bar returns if the copy
  changes again).
- **This packfile is from the PlayStation 2 version**: says what can be converted; **Dismiss** hides it. A `.peg`
  opened on its own says what saving writes instead.
- **Red Faction II packfile group**: names the group, its file count and whether it is packed or loose, and says it is
  read only. It stays while the tab is open.
- **X-Forge CFL3 archive** (Red Faction for N-Gage): names the archive and its file count, says it is read only, and
  how many files cannot be read. It stays while the tab is open.

**Status bar.** Entries, the size when saved (exact bytes in the tooltip), pending changes, the problem count (click
to open the problems) and, while saving or extracting, the progress (click to cancel).

### Packfile saving and extracting

**Saving.** Cairn checks the packfile (errors stop the save, warnings do not), writes the whole new packfile to a
temporary file in the target's folder (copying every entry from the original packfile, your added files or memory),
flushes it to disk, reads its entry list back to check it, and only then swaps it in for the old file. A cancelled or
failed save removes the temporary file. The packfile tab waits while it saves; the rest of Cairn stays usable. The undo
history is cleared after a save, because older steps refer to data in the replaced file.

**Extracting.** When files of the same name exist, Cairn asks once: **Overwrite**, **Skip existing** or **Cancel**.
Characters Windows does not allow in file names are written as `_`.

**Name clashes when adding.** **Replace**, **Keep both** (a free name such as `name (2).tga`), **Skip**; with several
clashes **Replace all**, **Keep both for all**, **Skip all** or **Decide for each…**; **Cancel** adds nothing. Names
are compared ignoring case, as the game does. An added file that changes or disappears before saving is reported, and
saving waits until you add it again or remove the entry.

### Packfile problem codes

**Errors** stop saving:

| Code | Meaning |
|---|---|
| VPP001 | An empty name. |
| VPP002 | A name longer than 59 characters. |
| VPP003 | Characters a packfile cannot store. |
| VPP004 | A `\` or `/` in a name. |
| VPP005 | The same name twice, also when only the case differs (identical copies, as in the stock `ui.vpp`, are only a note). |
| VPP006 | An entry over 1.5 GB. |
| VPP007 | A packfile too large for the format. |
| VPP008 | An entry that would start beyond 2 GB. |
| VPP010 | An added file that changed or vanished. |
| VPP011 | An entry whose data is missing from a damaged packfile. |
| VPP012 | The packfile changed on disk. |
| VPP016 | More entries than Alpine Faction accepts. |

**Warnings** do not stop saving:

| Code | Meaning |
|---|---|
| VPP009 | A type the game does not load, such as `.xm` music; for PlayStation 2 and Red Faction for N-Gage types it says where they come from. |
| VPP013 | An empty packfile. |
| VPP014 | A name Windows cannot use as a file name, so it cannot be extracted as it is. |
| VPP015 | A name without an extension. |
| VPP017 | A 0-byte entry. |
| VPP020 | A name with letters outside plain ASCII. |
| VPP021 | An animation name with extra dots. |
| VPP023 | An upper-case `.OGG` extension. |
| VPP024 | A packfile file name longer than 31 characters. |
| VPP027 | A texture, sound or font name longer than 31 characters: the game cuts it off, so the file is not found. |

**Notes:**

| Code | Meaning |
|---|---|
| VPP025 | A full path longer than 127 characters. |
| VPP026 | A header that records a different size than the file has (saving rewrites it). |

### Packfile settings

**Tools › Settings… › Packfiles**:

| Setting | What it does |
|---|---|
| **Keep a .bak copy when saving over a packfile** | Keeps the previous version as `name.vpp.bak`. |
| **Ask before removing entries** | Asks before **Remove**. |
| **Folder for work copies** | Empty means `%LOCALAPPDATA%\Cairn\work`; each open packfile gets its own sub-folder, deleted when it closes. |
| **Decode PS2 MPEG-2 backgrounds** | On by default. Off lists the backgrounds as "MPEG-2 compressed background — not converted" and leaves them out of previews, conversions and PNG extracts. |
| **Treat black as transparent** | Off by default; with **Threshold** (0 to 64, 25 by default) and **Soft edge**. See [PEG conversion rules](#peg-conversion-rules). |

**Help › Packfiles › Packfiles: format and limits** summarises the format and the limits below.

### Packfile limits

These are the game's rules; Cairn checks them so you find out before the game does.

- **Entry names**: at most 59 characters, no `\` or `/`, and only characters of the Western European (Latin-1) set.
  Textures, sounds and fonts are cut off after 31 characters when the game looks them up.
- **The packfile's own file name**: at most 31 characters including `.vpp`, and at most 127 characters for the full
  path. The game does not load a packfile with a longer name.
- **Number of entries**: up to 1,048,576 in one packfile; no limit on the number of packfiles.
- **Size**: every entry must start within the first 2 GB, so keep packfiles under 2 GB. The game also refuses a
  packfile that holds a single file larger than 1.5 GB.
- **How the game finds a file**: by bare name, ignoring case (A to Z only). When two loaded packfiles hold the same
  name, the one loaded last wins, and inside one packfile the later entry wins, within Alpine Faction's rules on which
  folders may replace the game's own files.
- **The `.rfa` dot rule**: the game finds an animation by cutting its name at the first dot and adding `.rfa`. A table
  that names `walk.mvf` loads `walk.rfa`, and an entry named `walk.v2.rfa` can never be loaded as an animation.
- **Types**: textures may be `.tga`, `.vbm`, `.dds`, `.png`, `.jpg`, `.pcx` or `.atx` (a `.dds` is found in place of
  a requested `.tga` of the same name); sounds `.wav` or `.ogg`, and a sound is treated as Ogg Vorbis only when its
  name ends in lower-case `.ogg`. `.aif`, `.mp3`, `.mvf`, `.rfg`, `.psd`, `.gltf`, `.txt` and `.log` appear in some
  packfiles but the game never loads them, nor the PS2 version's `.peg`, `.rfm`, `.rfc`, `.vse` and `.vmu`, Red
  Faction for N-Gage's `.xff`, `.pr3` and `.cfl`, or `.xm` music.

### DDS conversion options

**Packfile › Convert images to DDS…** (**Ctrl+Shift+D**) converts the selected `.tga`, `.png` and `.jpg` entries, or
all of them when none is selected; other entries are skipped and listed. The window shows each image's size and alpha,
a before-and-after preview of the selected image (with zoom, mip level and **Alpha only**) and a size summary. The
choices are remembered.

| Option | Choices |
|---|---|
| **Format** | **Auto** (DXT1, DXT1 with 1-bit alpha or DXT5 from each image's alpha), **DXT1 (opaque)**, **DXT1 (1-bit alpha)**, **DXT3 (4-bit alpha)**, **DXT5 (smooth alpha)**, **A8R8G8B8 (32-bit)**, **R5G6B5 (16-bit)**, **A1R5G5B5 (16-bit)**, **A4R4G4B4 (16-bit)**. Only formats the game loads are offered. |
| **Mipmaps** | **Full chain**, **None**, or **At most N levels**. |
| **Mip filter** | **Box**, **Triangle**, **Lanczos (sharper)**; also used to resize. |
| **Quality** | **Fast**, **Balanced**, **Best (slow)** (block-compressed formats). |
| **Resize to a power of two** | **When the format needs it** (DXT needs sides that are multiples of 4), **Whenever a side is not a power of two**, **Never**. |
| **Rounding** | **Nearest**, **Next larger**, **Next smaller** power of two. |
| **Premultiply colour by alpha** | Off by default: the game expects straight alpha. Only for textures drawn additively. |
| **Output** | **Replace the originals in the packfile**, **Keep the originals too (add the .dds files)**, or **Write to a folder**. |
| **When a .dds exists** | **Replace it** or **Skip that image**. |

Converting into the packfile is one undo step; save the packfile to keep it.

### PEG conversion rules

**Convert to .tga…** (selected `.peg` entries) converts the ticked textures and puts the results where the `.peg` was,
as one undo step. With **Keep the .peg entries in the packfile** off, each `.peg` is replaced by its files; on, the
files are added after it so you can convert more of it later. The dialog's **Treat black as transparent**,
**Threshold** and **Soft edge** start as set in **Settings › Packfiles** and apply to that conversion only. A `.peg`
opened on its own is converted with the settings when it opens (every texture, no dialog); after the first save a
summary lists the textures left out.

- **A texture with one frame** becomes `name.tga`: 32-bit with alpha, full size (smaller mip levels are left out). A
  texture named `.vbm` becomes a `.tga` too; the game looks for a `.vbm` and then a `.tga` of the same name, so nothing
  that names it needs changing.
- **An animated texture** (most are named `.vbm`) becomes its frames, `name_00.tga`, `name_01.tga` and so on, plus
  `name.atx` listing them (Alpine Faction 1.4.0+). The game looks for an `.atx` before any other texture of that name.
  The PS2 files store no frame rate: Cairn uses the rate of the PC game's own `.vbm` of that name when the game folder
  has one, else 15 frames a second. Frame names are shortened to fit the game's 31 characters; when two long names
  shorten alike, the second animation's frames get a number (`explosion_big_fire_anim1_00.tga`) and its `.atx` lists
  them.
- **Colours** come out as the PS2 shows them: its alpha runs from 0 to 128 (128 is opaque) and becomes 0 to 255.
- **MPEG-2 compressed backgrounds** (full-screen menu pictures, the legal screen, the Extras pages, multiplayer
  previews, HUD portraits) are decoded into 24-bit `name.tga` files with no alpha, so the few UI strips and portraits
  come out as opaque rectangles. A background that cannot be decoded is left out and the summary says why. Only
  intra-coded MPEG-2 pictures (what every known PEG holds) are decoded.
- **Treat black as transparent** gives the backgrounds alpha the way the PS2 could when it decoded them: every pixel
  whose red, green and blue are all below the **Threshold** (0 to 64; 25 is the PS2 game's value) becomes transparent,
  and the backgrounds become 32-bit. **Soft edge** makes pixels up to twice the threshold half transparent. It applies
  to the preview, conversion and **Extract as PNG…**. The PS2 game only does this for a background whose PEG entry asks
  for it, which no known file does; a background that does ask is keyed at 25 even with the setting off.
- **The main menu's spinning planet** (150 numbered backgrounds, `plan-0001` to `plan-0150`) stays as 150 `.tga` files,
  and Cairn also writes `interface-bg-mm.atx` (named after the `.peg`; `plan.atx` when that name is taken) looping them
  at 30 frames a second, the rate the pictures declare; the PS2's real rate is not known. Numbered backgrounds count
  as frames only when there are at least 8 of one size, numbered one after another with at least 3 digits, so pages
  such as `extras01` to `extras26` stay stills. Nothing in the PC game asks for these frames.
- **Name clashes.** Only one texture of a name can stay. When several packs converted together hold a texture of the
  same name, or the packfile already has an entry of that name, identical copies are converted once; copies that
  differ keep the one with the most pixels (the one already in the packfile, or the first, when they are the same
  size). A larger texture replaces the entry already there (for an animation, its `.atx` and the frames it listed; the
  new frames get a number, such as `boom1_00.tga`). An old frame that another `.atx` still names (as a frame or an
  alpha mask) stays, and so does every old frame when another `.atx` cannot be read. An entry whose size cannot be read
  is kept, and animation frames never take a name an entry already has. The summary lists each case, for example
  "envirohand.tga: 2 different versions, kept 128×128 from a.peg, skipped 64×64 from b.peg".
- **PEG versions.** Version 6 (and version 4, from early PS2 builds) are read; any other variant is reported as an
  "unsupported PEG variant". Red Faction II's PC texture packs are version 6 too. A 0-byte `.peg` shows as empty.

### Red Faction II packfile groups

Walk-through: [Open a Red Faction II packfile group](USAGE.md#open-a-red-faction-ii-packfile-group).

**The format.** A `<name>.toc_group` in Red Faction II's `pc_media` folder has no signature: it starts with the group's
name and folder, two numbers (flags and a second value), then the file list. Flag value 2 marks a **packed** group: the
list gives each file's name, size and offset into one `<name>.packfile`, which holds the raw data with no header of its
own. Without it the group is **loose**: the list gives each file's name, size and path below the install. Other flag
bits are shown in the details as they are and not interpreted.

**Opening.** Cairn reads only the list, checking it strictly: names must be printable, counts must fit the file, paths
must stay below the install, and the list must end exactly at the end of the file; offsets and sizes must lie inside
the `.packfile`. A file that fails any check is refused with the reason and where it went wrong. A packed group's
`.packfile` is looked for in the group's folder (`pc_media\<name>\`), beside the `.toc_group`, then at the path the
group stores below the install (the parent of the `.toc_group`'s folder); the error lists the places tried. If the
`.packfile` changes on disk while the tab is open, previews and extraction refuse with a message until the group is
read again.

**What works.** The list with its filter, type panel, sorting and Info column; previews and details; **Extract**
(selected, all, here, by dragging, **Ctrl+C**); **Open in Cairn** (as work copies); **Convert to** on one entry,
writing into a folder; **Convert meshes and animations…**, **Convert sounds…** and **Convert levels…** into a folder.
With nothing selected, the details pane shows the group's facts: group name, packed or loose, flags, file count, total
size, folder, and the paths of the group file and its packfile.

**What is off.** Adding, removing, renaming, replacing, sorting entries, **Save** and **Save As**, dropping files on
the list, **Update packfile** for work copies, **Convert images to DDS…** and **Convert to .tga…** (which replace
entries). Cutscene scripts, videos and other types Cairn does not read are extract-only (effects, `.rfe`, open in
Cairn: see [Red Faction II effects](#red-faction-ii-effects)). When two
listed names differ only in case and hold the same data, extracting writes the file once.

**Problems** (the packfile rules for Red Faction do not apply to a group):

| Code | Kind | Meaning |
|---|---|---|
| RF2001 | Warning | A loose group lists a file that is not on disk; it cannot be extracted. |
| RF2002 | Info | Two listed names differ only in case: on Windows they are one file. |
| RF2003 | Warning | A loose file's size differs from the size the group lists; the file on disk is used. |
| RF2004 | Info | A listed file is empty (0 bytes). |

### Alpine Faction cache packs

Walk-through: [Look inside an Alpine Faction cache pack](USAGE.md#look-inside-an-alpine-faction-cache-pack).

**The format.** Alpine Faction keeps data it fetched or built in cache packs (`.cache`) in the game's `alpine_cache`
folder; `map_thumbs.cache` holds the map browser's level previews, one JPEG (at most 480 × 270) per level, named after
the level file in lower case (`dm01.rfl`). All values are little-endian. A 20-byte header (signature `AFCP`, version 1,
a 64-bit write ID and the entry count), then the index: per entry its name's length (16 bits) and bytes, a 64-bit tag,
its data size (32 bits) and the CRC-32 of its data (zlib's). The data follows the index, each entry's bytes in index
order with no padding, and ends at the end of the file. The game rewrites the whole pack whenever it saves it, with a new write ID. The tag is the
writer's own value for what the data was made from; the map thumbnails store 0.

**Opening.** Cairn reads only the index, as strictly as the game: the signature and version 1, names that are not
empty and are unique (compared byte for byte, so case counts), an index that fits the file, and data sizes that add up
to exactly what follows the index. A file that fails a check is refused with the reason (the game would discard it
and start a new pack). An entry whose data does not match its CRC is corrupt: the game does not use it, but the rest of
the pack is still valid, so Cairn lists it with a warning (ACP003). A `.cache` from another program is refused as not a
cache pack. Names are taken byte for byte
(Latin-1). An entry whose data is of a type Cairn recognises (JPEG, PNG, DDS, WAV, Ogg and the game's own formats) that
its name does not say is listed with that type's extension added (`dm01.rfl.jpg`), so previews, **Convert to** and
extraction treat it as what it is. If the pack changes on disk while the tab is open, previews and extraction refuse
with a message until it is read again.

**What works.** The list with its filter, type panel, sorting and Info column; previews and details (with the stored
name, tag and CRC of each entry); **Extract** (selected, all, here, by dragging, **Ctrl+C**); **Convert to** on one entry,
writing into a folder. With nothing selected, the details pane shows the pack's facts: format, write ID, entry count,
data and index sizes, how many entries are listed with their type added, how many are corrupt, and the pack's path. A cache pack is not a
packfile the game loads assets from, so its entries are not offered to other modules (meshes, clips, textures).

**What is off.** Everything that changes the pack: adding, removing, renaming, replacing, sorting entries, **Save** and
**Save As**, dropping files on the list, **Update packfile** for work copies, **Convert images to DDS…**.

**Problems** (the packfile rules for Red Faction do not apply to a cache pack):

| Code | Kind | Meaning |
|---|---|---|
| ACP001 | Info | Two listed names differ only in case: on Windows they are one file, so extracting both into one folder writes it once. |
| ACP002 | Info | An entry is empty (0 bytes). |
| ACP003 | Warning | An entry is corrupt: its data does not match its CRC, so the game does not use it. |

### Red Faction for N-Gage archives

Walk-through: [Open the Red Faction for N-Gage archive](USAGE.md#open-the-red-faction-for-n-gage-archive).

**The format.** Red Faction for N-Gage keeps every asset in one X-Forge CFL3 archive, `redfaction.cfl` (in the game's
`system\apps\6r09` folder). All values are little-endian. A 12-byte header (signature `CFL3`, the directory's offset
and its unpacked size), the data, and an 8-byte footer (the archive's size and `3CFL`). An archive may be appended to
other data: the footer gives where it starts, and offsets count from there. Every block of data is a 32-bit length and
that many bytes. The directory is a 32-bit compression value and a block; its records are each a file's unpacked size,
offset and compression (32 bits each), its name's length (16 bits) and the name. A **stored** entry's block is the
data itself; a **zlib** entry's block is its unpacked size (32 bits) and a zlib stream without its Adler-32 checksum
(the CFL3 writer leaves the streams short), so Cairn inflates the raw data and checks the size, not the checksum. CFL3
allows other compression values (plug-in compressors and ciphers); the stock archive uses only stored (its 80 `.txt`
files) and zlib (the other 1,125). Names are not unique: the stock archive lists 9 names twice, 3 of them with
different data.

**Opening.** Cairn checks the header, the footer, the version (another one is refused as "an X-Forge CFL archive of
version 'N'; Cairn reads CFL3") and that every offset, size and name lies inside the archive; a file that fails is
refused with the reason. The file is read in one go, and every entry is unpacked once when the archive opens (a block
of data several entries name, once), so entries that cannot be read are known at once: they stay listed, with the
reason in the details, the preview and the Info column. What the open unpacks is capped at 64 times the file's size
(at least 64 MiB, at most 1 GiB): an archive that lists more (a damaged one, or one made to exhaust memory) opens with
the entries past the cap not checked (**CFL005**); each is unpacked and checked only when it is read. A name listed
twice is listed twice; lookups by name (textures) use the first, while **Open in Cairn** and **Open with** open the
row's own copy (the second as `name (2).ext`).

**What works.** The list with its filter, type panel, sorting and Info column; previews and details; **Extract**
(selected, all, here, by dragging, **Ctrl+C**; entries that cannot be read are skipped, and the status says how many;
a name listed twice is extracted as `name (2).ext` beside the first); **Open in Cairn** (as work copies, which find
their textures in the archive); **Convert to** on one entry and **Convert meshes and animations…**, **Convert sounds…**
and **Convert levels…**, writing into a folder. An open archive is also a source for the Animations library and the
preview pickers. Each entry's details add **Compression** (`stored`, `zlib`, or `compression N (not supported)`),
**Packed size**, **Unpacked size** and **Offset**; **Game** says "Red Faction for N-Gage (read only in Cairn)". With
nothing selected, the details pane shows the archive's facts: format, entries, stored, zlib, unsupported, corrupt and
not checked (when any), packed and unpacked size, the directory, where the archive starts (when appended to other data), the names
listed twice, its path and the count of each type.

**What is off.** Everything that changes the archive: adding, removing, renaming, replacing, sorting entries, **Save**
and **Save As**, dropping files on the list, **Update packfile** for work copies, **Convert images to DDS…**. A CFL
archive inside another file cannot be opened: extract it first.

**Problems** (the packfile rules for Red Faction, such as name lengths and the types the game loads, do not apply):

| Code | Kind | Meaning |
|---|---|---|
| CFL001 | Warning | An entry uses a compression Cairn does not read (a CFL3 plug-in's compressor or cipher); it cannot be read. |
| CFL002 | Warning | An entry is corrupt: its data does not unpack to its listed size; it cannot be read. |
| CFL003 | Warning or Info | A name is listed twice. A warning when the copies differ (which copy the game reads is not known; Cairn reads the first, and extracting both into one folder keeps both), information when they are the same. |
| CFL004 | Info | An entry is empty (0 bytes). |
| CFL005 | Warning | Entries were not checked when the archive opened: checking every entry would unpack more than 64 times the file's size (at least 64 MiB, at most 1 GiB). Each is unpacked and checked only when it is read; the Info column shows `not checked`. |

The N-Gage archive's images are not checked against Red Faction's texture rules: its HUD and menu images of any size
get no "not a power of two" note.

### N-Gage particle systems and scenes

**Particle systems (`.pr3`).** Shown in the packfile list as **X-Forge particle system**, with an Info line and
details: format and version, frames, emission rate (per second), lifetime (ms), particles (at most N alive at once),
particle size at birth and death, start alpha, emitter offset, damping and gravity, each marked "likely" where the
meaning is inferred; **Converts to**: nothing (too few fields are understood to make a Red Faction emitter); the frame
textures in order, each "in this archive" or "not in this archive; missing" (a missing one is a warning); and, folded,
every other field raw under **Unknown fields** by file offset (integers in decimal and hex; value groups as "kind K,
a, b"). Read only, never converted. A damaged file shows the reason.

The layout: a 268-byte block, little-endian, then the frames.

| Offset | Field |
|---|---|
| 0x00 | `PS` and a big-endian 16-bit version, 3 (the game does not check it; Cairn reads version 3 only) |
| 0x04 | 32-bit value, unknown |
| 0x08 | 3 floats: emitter offset (likely) |
| 0x14 | 3 value groups (each a 32-bit kind and two floats; meaning unknown) |
| 0x38 | 3 floats: damping (likely) |
| 0x44 | 3 floats: gravity (likely) |
| 0x50 | 3 value groups, unknown |
| 0x74 | Float: emission rate per second (likely) |
| 0x78 | 32-bit: lifetime in ms (likely) |
| 0x7C | Value group, unknown |
| 0x88 | 32-bit: a particle count, unknown (the minimum or the burst) |
| 0x8C | 32-bit: the most particles alive at once (the game allocates that many) |
| 0x90 | Float, unknown (the game reads 0 as 1) |
| 0x94, 0x98 | Floats, unknown |
| 0x9C | 32-bit, unknown |
| 0xA0 | Float: start alpha, 0 to 255 (likely) |
| 0xA4 | Float, unknown |
| 0xA8 | Value group, unknown |
| 0xB4, 0xB8 | Floats: particle size at birth and at death (likely) |
| 0xBC | Value group, unknown |
| 0xC8 | Float, unknown |
| 0xCC | 3 value groups, unknown |
| 0xF0, 0xFC | 3 floats each, unknown |
| 0x108 | 32-bit, unknown |

The game turns every float into 16.16 fixed point. The frames are texture names, each followed by `|`; an empty name
(`||`) ends the list, and the shipped files end with `|||`. A name not followed by `|` at the end of the file is not
used by the game. Cairn reports values the game cannot use: a float outside ±32,767, a negative particle count, an empty
or unterminated list, a name over 255 characters, more than 256 frames, control characters.

**Scenes (`.xff`).** Shown as **X-Forge scene**, with the Info line and details: **Scene** (its kind, level,
character or model, and why; chunks; nodes; node types; animation: tracks, the longest one's length, the time range,
keys per second, looping; prefabs; raw chunks Cairn does not read; problems), **Geometry** (meshes, submeshes,
vertices, triangles, materials, textures), **Textures** (each in this archive or missing; sprite textures included),
**Markers** (by type number with its meaning where known, such as "3106 script trigger", "4202 enemy spawn (of type
3202)" or "3116 enemy trigger volume (likely)", with the count and names; "(unknown)" otherwise), **Prefabs** (each
placed scene, how many times, in the archive or missing) and **Particle systems** (the `.pr3` files its emitters run).
Missing textures and placed scenes are warnings; in the stock archive only `enemy.xff` and `ammo_flmthrwr.xff` have
any. A file opened loose lists the names without saying where they are. The format and the conversions are under
[Red Faction for N-Gage model conversion](#red-faction-for-n-gage-model-conversion) and
[Red Faction for N-Gage levels](#red-faction-for-n-gage-levels).

### PCX images and 8-bit text

**PCX images** (`.pcx`, ZSoft PCX versions 0 to 5) are read wherever Cairn reads a `.tga`: packfile previews and
Info, the textures of meshes, levels and their exports, animated texture frames, and images imported into bitmaps and
fonts. Cairn reads 8-bit images with the 256-colour palette at the end of the file (all the N-Gage textures), 24-bit
images, and 1-, 2- and 4-bit images of up to 16 colours from the header's palette, run-length encoded or not.
Images are opaque: no colour is made transparent. A PCX is recognised by its name only (its one-byte signature is
not enough). Damaged files are refused with the reason: data cut short, a missing palette, impossible sizes, or a
form not listed here. They convert like a `.tga`: **Convert to › DDS texture (.dds)**, **Convert images to DDS…** and
**Extract as PNG…**. Cairn never writes PCX.

Red Faction loads `.pcx` textures, and Alpine Faction finds a `.pcx` after a `.tga` of the same name, so in a
packfile a `.pcx` is **Loaded by the game** and gets the texture checks a `.tga` gets (names longer than 31 characters,
sizes that are not powers of two).

**8-bit text.** Text previews, the details' first lines and the Info column's line count read text that is not
valid UTF-8 as Windows-1252: Latin-1 with the characters at 0x80–0x9F (’ “ ” € …); the five bytes Windows-1252
leaves undefined keep their Latin-1 meaning. The preview's header says "Windows-1252". UTF-8 (with or without a
BOM) and UTF-16 with a BOM are read as before, and tables (`.tbl`) are not affected.

## Tables (TBL)

### Tables Cairn knows

The stock tables `weapons.tbl`, `entity.tbl`, `items.tbl`, `clutter.tbl`, `ammo.tbl`, `pc_multi.tbl`, `fpgun.tbl`,
`effects.tbl`, `emitters.tbl`, `explosion.tbl`, `vclip.tbl`, `sounds.tbl`, `foley.tbl`, `materials.tbl`, `hud.tbl`,
`hud_personas.tbl`, `personas.tbl`, `game.tbl`, `movemodes.tbl`, `ponr.tbl`, `credits.tbl`, `endgame.tbl`,
`strings.tbl` and `events.tbl`; a level's `<level>_text.tbl`; and Alpine Faction's own tables `<level>_info.tbl`,
`af_game.tbl`, `af_ui.tbl`, `af_client*.tbl` and `af_level_quirks.tbl`. Any other name opens as **Unknown table**,
checked for syntax only.

A new table (**File › New › Table**) opens as `Untitled.tbl` with a comment at the top, in the game's usual encoding
and line endings (ANSI, CRLF).

### Table menus and shortcuts

**Table menu.** **Go to Definition** (**F12**), **Find Usages** (**Shift+F12**), **Go to Entry…** (**Ctrl+Shift+O**),
**Compare with Stock**.

**Edit menu additions.** **Find…** (**Ctrl+F**), **Replace…** (**Ctrl+H**), **Go to Line…** (**Ctrl+G**), **Toggle
Comment** (**Ctrl+/**, adds or removes `//` on the selected lines), **Quick Fixes…** (**Ctrl+.**), **Complete**
(**Ctrl+Space**). Right-click in the editor for **Go to definition**, **Find usages**, **Cut**, **Copy** and **Paste**.

| Keys | Action |
|---|---|
| **Ctrl+Space** | Complete fields, values, names and files |
| **Ctrl+.** | Quick fixes for the problem at the caret |
| **F8** / **Shift+F8** | Next / previous problem |
| **F12**, **Ctrl+click** | Go to definition |
| **Shift+F12** | Find usages |
| **Ctrl+Shift+O** | Go to entry |
| **Ctrl+G** | Go to line |
| **Ctrl+F** / **Ctrl+H** | Find / replace bar |
| **F3** / **Shift+F3** | Find next / previous |
| **Ctrl+/** | Toggle `//` comment on the selected lines |
| **Ctrl+Z**, **Ctrl+Y** | Undo, redo (a quick fix or **Replace all** is one step) |

**Find bar.** **Enter** finds the next match, **Shift+Enter** the previous, **Esc** closes; **Match case**;
**Replace** replaces and finds the next; **Replace all** is one undo step.

**Highlighting.** Comments (`//`, `/* */`) italic; section headers bold; field names, strings, numbers, `true` /
`false`, keywords such as `XSTR` and brackets each coloured; file names underlined; names of entries in other tables
dotted-underlined; problems wavy-underlined in the colour of their kind.

### Table panels, status bar and settings

**Outline** (left pane). Sections with their entry counts, entries with error and warning marks, **Filter entries**,
the caret's entry highlighted; click or **Enter** jumps.

**Reference preview** (right). The file or name at the caret: preview above (the packfile module's previews), details
below (the name asked for, where Cairn found it, size and type, which tables use it), with **Go to definition** and
**Open in Cairn**. Its split is remembered. A table opened from a packfile looks up the files it names in that
packfile first.

**Problems** (bottom pane). One row per problem: kind, **Ln** and **Col**, message, a button per quick fix.

**Usages** (bottom pane). Columns **Table**, **Entry**, **Line**, **Field**, **Text**, **Location**. A table open in a
tab is listed once, as the tab.

**Compare** (bottom pane). Columns **Change**, **Section**, **Entry**, **Field**, **Stock**, **This table**; **Only
changes**; **Compare again**. A table the game does not have says it looks like a custom table; without a game folder
there is nothing to compare with.

**Status bar.** The table's title (**Weapons**, **Entities**…, or **Unknown table**; the tooltip describes it), the
entry count, error and warning counts (click to open **Problems**), **Ln** and **Col**, the encoding (**ANSI
(Windows-1252)**, **Latin-1**, **UTF-8**, **UTF-8 with a byte-order mark**) and the line endings (**CRLF**, **LF**,
**CR**, with **(mixed)** when the file mixes them; they stay mixed). Both are kept on save.

**Bars above the text.** **The file was changed outside Cairn.**: **Reload** (undoable) or **Keep mine**. **The file
was deleted or renamed on disk. Save writes it again.**: **Dismiss**.

**Settings › Tables.** PROBLEMS: **Report errors**, **Report warnings**, **Report information**. EDITOR: **Open
completion while typing**, **Wrap long lines**.

**Help › Tables › Table syntax** summarises how tables are written and read.

### How the game reads tables

These are the game's rules; Cairn checks them so you find out before the game does.

- **Fields are read in a fixed order.** For each table the game asks for its sections and fields one after another,
  always in the same order, and each field only at its own place. A field in the wrong place, misspelt or unknown is
  not skipped: the game stops loading with an error box ("Expected … but found …") naming the table and the line.
  Optional fields may be left out, but those you write must keep the order. Field names ignore case, but every space
  counts: `$Fire  Wait:` with two spaces is a different, unknown field.
- **Some fields are read only when another allows it.** The lines under `$Glow:` are read only when it is `true`, and
  `$Weapon Icon:` only after `$Weapon Type:`. Written when they are not read, they stop the game like any misplaced
  field.
- **Where the game skips.** `entity.tbl` and `clutter.tbl` search for the start of the next entry, so text between
  entries is ignored there. Most other tables need their `#End`: without it the game stops. Anything after the last
  `#End` is never read.
- **Comments.** `//` runs to the end of the line, and `/* */` encloses a block. The game ends a `//` comment only at a
  carriage return, so in a file with Unix (LF) line endings a `//` comment swallows everything after it. Keep tables
  in CRLF.
- **No byte-order mark.** The game reads tables as plain bytes; a UTF-8 byte-order mark sits in front of the first
  header and the game stops. Save tables as ANSI (or UTF-8 without the mark). The game reads every byte as one
  character.
- **Strings** are in double quotes, on one line, with no escapes, at most 254 bytes (some fields allow less). A bare
  word where a string is expected stops the game.
- **Numbers** are plain decimals: `-1`, `0.5`, `.5`. No exponents (`1e3`) and no leading `+`: the game reads up to
  that point and stops on the rest. Booleans are `true` or `false` (also `yes` / `no`), never `1` or `0`.
- **Lists and flags** go in brackets with quoted items separated by spaces, not commas: `("alt_fire" "underwater")`.
  An unknown flag name stops the game; an unknown weapon, sound or effect name does not, but the game then has
  nothing to use.
- **One file, by name.** The game finds a table by its bare file name and reads the whole file: there is no merging.
  A modded `weapons.tbl` replaces the stock one entirely.
- **Alpine Faction's own tables are line based.** `<level>_info.tbl` (per-level options, read when that level loads)
  and the `af_*.tbl` files are read line by line between `#Start` and `#End`. Each line is `$Option: value`; names must
  match exactly, including case; order is free and a later line wins; quotes are optional; `//` is a comment only at
  the start of a line. A value Alpine Faction cannot read is ignored, not fatal.
- **Level text** (`<level>_text.tbl`) holds a level's voice lines and subtitles, numbered 0 to 63, with no section
  headers. `events.tbl` is read by the level editor, never by the game.

### Where the game accepts a table

- A mod's packfiles (`mods\<name>`, started with `-mod <name>`) may replace any table.
- Packfiles in `client_mods` may replace only `strings.tbl`, `hud.tbl`, `hud_personas.tbl`, `personas.tbl`,
  `credits.tbl`, `endgame.tbl`, `ponr.tbl` and HUD message files (`*_text.tbl`). Level packfiles in `user_maps` may
  replace the same tables only when the player turns on **Allow clientside mods in legacy directories** in the
  Alpine Faction launcher. The other tables need a mod.
- A table with a name the game does not already have (such as a level's `<level>_info.tbl`) is not a replacement and
  loads from any of these folders.
- With a language other than English, Alpine Faction reads `localized_credits.tbl`, `localized_endgame.tbl` and
  `localized_strings.tbl` instead of the plain names.

### Table problem codes

| Code | Kind | Problem | What to do |
|---|---|---|---|
| TBL001 | Error | A string without a closing quote. | Add a `"` at its end. |
| TBL002 | Error | A block comment without `*/`: the rest of the file is commented out. | Add `*/` where the comment should end. |
| TBL003 | Error | A bracket that is not closed, or brackets nested deeper than any table needs. | Add the closing bracket. |
| TBL004 | Error | A closing bracket with nothing to close. | Remove it or add the opening bracket. |
| TBL005 | Error | A section without `#End`: the game stops reading there. | Add `#End` after its last entry. |
| TBL006 | Warning | `#End` outside a section. | Remove it, or add the section header it was meant to close. |
| TBL007 | Warning | A field name without its colon. | Field names end with `:`, for example `$Name:`. |
| TBL008 | Error | Text outside any field. Unusual Unicode spaces count as text. | Put it after a field name, or make it a `//` comment. |
| TBL009 | Error | A `//` comment ended by a line break without a carriage return: the lines after it are commented out too. | Use CRLF line endings. |
| TBL010 | Error | A UTF-8 byte-order mark: the game stops at it. | Save the file without it. |
| TBL101 | Error | An unknown section. | Correct the name or remove the section. |
| TBL102 | Error | A required section is missing. | Add it. |
| TBL103 | Error | A field the game does not read here: it stops with an error. | Correct the name or remove the field. |
| TBL104 | Error | A field out of the order the game reads. | Move it to its place. |
| TBL105 | Error | A value of the wrong type. | Write the kind of value the message names. |
| TBL106 | Warning | A value out of range. | Use one within the range the message gives. |
| TBL107 | Warning | A value the field does not accept. | Use one it accepts. |
| TBL108 | Error | A required field is missing. | Add it at its place in the entry. |
| TBL109 | Info | Two entries with one name; only one is used. | Rename or remove one. |
| TBL110 | Error | A field repeated: the game stops at the second one. | Remove the extra one. |
| TBL111 | Error | A field without a value. | Write one. |
| TBL112 | Info | More entries than the game keeps; the rest are ignored. | Remove some. |
| TBL113 | Info | Characters after a value that the game skips. | Remove them. |
| TBL114 | Error | A repeat count that does not match the lines after it. | Make the two agree. |
| TBL115 | Error | Text longer than the game takes. | Shorten it. |
| TBL116 | Error | Too many items in a list: they overwrite other memory in the game. | Remove some. |
| TBL117 | Error | A field the game does not read because another value rules it out: it stops with an error. | Remove it, or change the value it depends on. |
| TBL118 | Warning | A field the game skips, with the rest of the entry, because another value rules it out. | Remove it, or change the value it depends on. |
| TBL119 | Error | A row with the wrong number of values, which shifts every row after it. | Give it the number the message states. |
| TBL120 | Warning | An option value Alpine Faction cannot read as written, and ignores. | Write the name and value exactly as the option expects. |
| TBL201 | Warning | A file was not found (information when the stock table names it too). | Check the spelling, or add the file to a search folder or packfile. |
| TBL202 | Warning | A name that no entry of its table defines (information when the stock table names it too). | Use the name of an entry. |

## Fonts (VF)

### Font toolbar and menu

| Control | What it does |
|---|---|
| **Glyphs** | Zoom of the glyph grid (1× to 6×). |
| **Backdrop** | What glyphs are drawn on: **Dark** (default: the stock fonts are white), **Checker** or **Light**. |
| **Sample** | The text drawn below; characters are taken in the game's code page (Windows-1252). |
| **All characters** | Draws every character of the font, 16 to a line, instead of the sample. |
| **Zoom** | Zoom of the sample (1× to 8×). |

The **Font** menu and the **Replace Glyph…**, **Export Sheet…** and **Import Sheet…** toolbar buttons appear while a
font is in front.

| Command | Shortcut | What it does |
|---|---|---|
| **Replace Glyph from Image…** | **Ctrl+R** | Replaces the selected glyph with a picture file. |
| **Paste Glyph Image** | **Ctrl+Shift+V** | The same with the picture on the clipboard. |
| **Add or Remove Characters…** | | Changes the first and last character. |
| **Change Height…** | | Adds or cuts rows of every glyph. |
| **Pixel Format** | | Converts to 4-bit monochrome, 8-bit indexed or RGBA 4444. |
| **Export Image Sheet…** | **Ctrl+Shift+E** | Writes the PNG and JSON sheet. |
| **Import Image Sheet…** | **Ctrl+Shift+I** | Reads an edited sheet back. |

**Pixel format conversions.** Monochrome to indexed or RGBA 4444 looks the same in the game (an indexed font gets a
white palette like the stock fonts); colours to monochrome keep only the transparency; a colour font with more than
256 colours loses some when it becomes indexed. A version 0 font becomes version 1 when it stops being monochrome.

**Replace Glyph from Image.** **Coverage from** applies to monochrome fonts and indexed fonts whose palette is white
with transparency (like the stock ones). **Threshold** 0 keeps soft edges; 1 to 255 makes each pixel solid or clear.
RGBA 4444 rounds each channel to 4 bits; an indexed font takes the nearest palette colour.

**Export Image Sheet.** When the `.json` (or the `.png`) is already there, Cairn asks before replacing it, since
metrics you edited in it by hand would be lost.

### Font facts and status bar

**Inspector facts.** **Version** (0: the older header, monochrome only; 1), **Format**, **Height**, **Glyphs**,
**Characters** (first and last code), **Default spacing** (the gap for characters the font lacks), **Widest glyph**,
**Kerning pairs**, **Pixel data** and **Texture**: the size of the texture the game builds for the font when it loads
it, and how much of it the glyphs use. Indexed fonts also show their **Palette**, 256 colours in a 16 × 16 grid (hover
a colour for its number and value; unused colours have a thin border).

**Glyph details.** **Character**, **Code**, **Width**, **Spacing**, **Pixel offset**, **Kerning index**, **User data**,
and every **Kerning** pair the glyph takes part in.

**Status bar.** Format version and pixel format, glyph count, height, the selected character, and the number of
errors and warnings (click to open **Problems**).

### Font pixel formats

| Format | Stored per pixel | How the game shows it |
|---|---|---|
| 4-bit monochrome | 1 byte, coverage 0 (clear) to 14 (solid) | White, more or less see-through. Values above 14 count as 14. |
| 8-bit indexed | 1 byte, a palette index | The palette colour (`0xAARRGGBB`), keeping the low hex digit of each channel. |
| RGBA 4444 | 2 bytes, 4 bits each of alpha, red, green, blue | As stored. |

The game turns every font into a texture with 4 bits per channel; Cairn shows the colours that texture has.

### How the game spaces text

Each character is drawn at the pen position with its own width, then the pen moves right by the character's
**spacing**. A **kerning pair** adds an offset (usually negative) when one particular character follows another. A
character the font does not have moves the pen by the default spacing and draws nothing; a line feed starts a new
line one font height lower. The game finds a kerning pair only when the pairs are sorted by first, then second
character, and the first character's kerning index points at its first pair. It never applies a pair that involves
glyph number 128 or later.

### Font image sheet format

The PNG is a grid of 16 cells per row with a 1-pixel line around every cell. Every cell is as wide as the widest glyph
plus the extra width, and as high as the font; cell *n* (glyph *n*, counting from 0) starts at
x = 1 + (n mod 16) × (cell width + 1), y = 1 + (n div 16) × (cell height + 1). Each glyph is drawn at the top left of
its cell, its width × the font height; the rest of the cell and the lines are the guide colour (opaque magenta) or
clear.

| Format | Pixel colour |
|---|---|
| 4-bit monochrome | Grey on black, coverage *v* as grey *v* × 255 / 14 (or white with that transparency). |
| 8-bit indexed | The palette colour as stored; a palette of white with transparency (the stock fonts') is written like monochrome. |
| RGBA 4444 | Each 4-bit channel widened to 8 bits (`A` becomes `AA`). |

The JSON file (`"kind": "cairn-vf-sheet"`) holds `font` (`version`, `format`: `mono`, `indexed` or `rgba4444`,
`height`, `firstCharacter`, `defaultSpacing`), `layout` (`columns`, `cellWidth`, `cellHeight`, `gap`, `monoStyle`,
`guide`), `glyphs` (one per character in order: `code`, `char` for reading only, `width`, `spacing`, `userData`),
`kerning` (`left` and `right` character codes, `offset`) and, for indexed fonts, `palette` (256 colours as hex
`AARRGGBB`). On import every value comes from the JSON file: widths up to the cell width, spacings, user data, kerning
(sorted again), the default spacing, the palette and the character range (the glyphs must run from `firstCharacter`
without gaps). A pixel is converted to the font's format as in **Replace Glyph from Image**; a pixel whose colour is
exactly what the export wrote keeps its value, so an exported sheet imports back unchanged.

### Font problem codes

| Code | Meaning |
|---|---|
| VF000 | The file cannot be read (not a font, an unsupported version or pixel format, cut short, or impossible sizes: a height over 1,024 pixels, a glyph over 4,096 pixels wide, or far more pixels than the file holds). |
| VF001–VF006 | Header values the game cannot use: height 0, no characters, a first character outside 0–255, no default spacing, a version 0 font that is not monochrome, a palette of the wrong size. |
| VF010 | A glyph's pixels lie outside the pixel data; the game would draw whatever lies beyond. |
| VF020 | Bytes after the end of the font (ignored by the game, kept by Cairn). |
| VF030, VF031, VF033 | Character range notes: a first character other than space, glyphs past code 255 that can never be drawn, characters that draw nothing. |
| VF040–VF045 | Kerning: a pair names a glyph the font lacks, a pair the game never applies (out of order, or a glyph number of 128 or more), a wrong kerning index, a duplicate pair. |
| VF046 | Kerning the game applies to two characters that have no pair: its lookup runs past the first character's last pair and uses the next pair in the table. The message names both pairs and how far the text moves. Give the two characters a pair of their own. |
| VF050–VF055 | Glyph metrics: negative width (read as 0) or spacing, spacing 0, a glyph wider than the texture, pixels of the wrong size, a spacing of thousands of pixels (text with it is too wide to draw). |
| VF060 | **Font too big**: the glyphs do not fit the font's texture (at most 256 × 256); the game stops with "Font too big!" when it loads the font. |
| VF061 | The font is taller than its texture but its glyphs fit one row: the game's check does not catch it, writes past the texture, draws the characters wrongly and can crash. |
| VF070–VF073 | Pixel and layout notes: coverage above 14, palette colours that change in the game, unused pixel data, unused header fields that do not match. |

## Volition bitmaps (VBM)

### Bitmap settings

**Tools › Settings… › Volition bitmaps**:

| Setting | What it does |
|---|---|
| **Frame rate** | The frame rate **New VBM** starts with (15 fps until changed). |
| **Pixel format** | The pixel format **New VBM** starts with: **Suggested from the images** (565 for opaque images, 1555 for on/off transparency, 4444 for soft transparency) or always 1555, 4444 or 565. |
| **Make mipmaps for new bitmaps** | **New VBM** starts with mip levels down to 16 pixels on the shorter side, as the game's own textures have (off: no mipmaps). Frames added to or replaced in an existing bitmap always get that bitmap's mip levels, made again from the new image. |
| **Filter** and **Fit** | How images of another size are resized: **Nearest (sharp pixels)**, **Bilinear (smooth)** or **High quality** (Lanczos); **Stretch to the frame**, **Keep aspect (transparent padding)** or **Crop the centre**. Also what the resize window last used. |
| **Ask each time, with a preview** | Off: images of another size are resized with the filter and fit above without asking. |

### Bitmap facts

**Size**, **Format** (pixel format), **Version**, **Frames**, **Length** (frames divided by the frame rate), **Mip
levels** (and the smallest level's size), **Pixel data** and **File size**. The status bar shows the size, pixel
format, frames and frame rate, and the number of errors and warnings (click to open **Problems**).

### Bitmap menu and shortcuts

| Command | Shortcut |
|---|---|
| **Play / Pause** | **Space** |
| Previous / next frame | **,** / **.** |
| **Replace Frame…** | **Ctrl+R** |
| **Add Frames…** | **Insert** |
| **Copy Frames** / **Paste Frames** | **Ctrl+C** / **Ctrl+V** |
| **Duplicate Frames** | **Ctrl+D** |
| **Remove Frames** | **Delete** |
| **Move Earlier** / **Move Later** | **Alt+Left** / **Alt+Right** |
| **Reverse Frame Order**, **Pixel Format**, **Mip Levels** | |
| **Export Frames…** | **Ctrl+Shift+E** |
| **Convert to ATX…** | |

Also **File › New › Volition bitmap**, **File › Export › VBM Frames as Images…** and **File › Export › VBM as ATX…**.

**Copying between bitmaps.** Between bitmaps of the same size, pixel format and mip levels, pasted frames keep their
exact data; otherwise they are resized and converted like any image. If the Windows clipboard is busy or cannot be
read, frames copied in Cairn still paste.

**Export Frames.** Names are `stem_00.tga`, `stem_01.tga`… numbered from 0, the way **Import VBM** names frames. TGAs
are 32-bit when the bitmap has transparency and 24-bit otherwise; PNGs always keep the alpha channel.

**Convert to ATX.** A bitmap opened from a packfile offers your last import folder, never the work copy's folder.

### Bitmap pixel formats and versions

| Format | Bits per pixel | Transparency |
|---|---|---|
| 1555 | 5 bits each of red, green and blue | 1 bit: each pixel is opaque or clear |
| 4444 | 4 bits each of red, green, blue and alpha | 16 levels |
| 565 | 5 bits red, 6 green, 5 blue | none |

Version 1 bitmaps store the 1555 transparency bit inverted (set means clear); version 2 store it the standard way.
Every stock 1555 bitmap is version 1, so Cairn writes new 1555 bitmaps as version 1 and 4444 and 565 bitmaps as
version 2. Edits keep a bitmap's version. Converting a pixel to 16 bits keeps the top bits of each channel, as the game
does. Mip levels are made with a box filter.

### Bitmap problem codes

| Code | Meaning |
|---|---|
| VBM001 | The file cannot be read (not a VBM, an unknown pixel format, or not even one frame complete). It opens read-only and cannot be saved. |
| VBM002 | The file stops early: the complete frames are shown, and saving keeps only those. |
| VBM003 | Bytes after the last frame (ignored by the game, kept by Cairn). |
| VBM004 | The header's mip count does not fit the size; it is read as the most the size holds and corrected when saved. |
| VBM005 | More than 255 frames: the game keeps the frame count in one byte. |
| VBM006 | A side is not a power of two: fine for interface images, not for textures on level geometry and meshes. |
| VBM007 | An animated bitmap with a frame rate of 0. |
| VBM008 | A version other than 1 or 2. |
| VBM009 | The header's frame count is 0 or negative (read as 1). |
| VBM010 | A version 2 1555 bitmap: no stock file uses it, so check it in the game. |

## Sounds (VSE, VMU, WAV, OGG)

### Sound details pane

| Row | What it shows |
|---|---|
| Format | The file type (PS2 sound effect, PS2 music, WAVE, Ogg Vorbis, AIFF). |
| Codec | PS ADPCM, PCM, Microsoft or IMA ADPCM, Vorbis, IMA4. |
| Sample rate | The rate the sound plays at; for a PS2 sound also the exact rate the console plays (its pitch value). |
| Channels | 1 (mono) or 2 (stereo). |
| Bit depth | The stored sample size: 16-bit, 8-bit, 4-bit ADPCM (decoded to 16-bit). |
| Duration, Samples | The length, and the number of samples per channel. |
| Loop, Loop from | The loop region and where it comes from (the PS2 header and frame flags, a `smpl` chunk, Ogg comments). |
| Size | The file's size. |
| Header and layout | Every header field of a PS2 sound (sound time, key-off time, envelope, data size, pitch, flags, blocks). |
| About this format | What is special about the format, for example how a `.vmu` stores its two channels. |

For an `.xm` the **Sound** heading describes the render (FastTracker 2 module, XM module, 44,100 Hz, stereo, 16-bit)
and a **Module** heading lists what the file says; see [XM music](#xm-music).

**Sound menu and shortcuts.** **Play** / **Pause** (**Space**), **Stop**, go to start (**Home**), **Loop** (**L**),
**Convert…** (**Ctrl+Shift+E**). The waveform zooms with the mouse wheel (**Shift**+wheel scrolls); the toolbar shows
how many samples one pixel holds.

### PS2 sound formats

- **`.vse`** (sound effect): mono, 11,025, 22,050 or 44,100 Hz. The current 24-byte header holds the sound time and
  key-off time in milliseconds, an envelope, the data size, a loop start, the pitch and flags (bit 1: looping); an older
  12-byte header (duration, data size, pitch) pads its data with silence, which Cairn drops when it lies past the
  header's duration. The sound data is PS ADPCM: 16-byte frames of 28 samples, each with a filter, a shift and loop
  flags. A one-shot sound ends on a frame flagged "end" followed by a never-played end marker; a looping one ends on a
  "loop end" frame. Sounds longer than 64 KB carry loop flags every 4,096 frames for the console's streaming buffer;
  Cairn reads them as such, not as loops.
- **`.vmu`** (music): stereo, 44,100 Hz, a 12-byte header (block count, pitch with bit 15 set for music that loops,
  block time, loop start). Left and right alternate in 16 KB blocks; the last, shorter block is split in half.
- **Pitch**: the console stores a rate as a pitch value (rate × 4096 / 48,000, rounded down), so a 22,050 Hz sound
  plays at 22,043 Hz. Cairn plays and converts at the standard rate and says so.

The PS2 version's `RF_PS2.VPP` holds about a thousand `.vse` files and two `.vmu` pieces of music.

### Sound conversion details

- **WAV** is 16-bit PCM. **Keep loop points** writes the loop into the WAV's `smpl` chunk.
- **Ogg Vorbis** is encoded with the Xiph.Org reference encoder (libvorbis 1.3.7, variable bitrate), quality q-1 to
  q10 (default q5, about 160 kbit/s for 44.1 kHz stereo). **Keep loop points** writes `LOOPSTART` and `LOOPLENGTH`
  comments (in samples). The file always gets a lower-case `.ogg`.
- A format the sound is in already is not offered (a 16-bit WAV to WAV, an Ogg Vorbis to Ogg Vorbis). A WAV in another
  coding (24-bit, ADPCM) converts to a 16-bit WAV, named `name (converted).wav` so it never takes its source's place.
- **Next to the source** means the sound's own folder, or for a packfile entry the packfile's folder; it is off when
  that is the game folder.
- **What the conversion changes** lists the source's lossy coding (and, for Ogg Vorbis, the re-encoding), the
  console's exact playing rate, the loop, and header fields WAV and Ogg cannot hold.
- **Batch conversion (Convert sounds…)** leaves out sounds already in the chosen format, sounds whose converted name
  another selected sound also makes (`x.wav` and `x.aif` both give `x.ogg`: the `.wav` is converted), and sounds whose
  converted name the packfile or folder already has, unless **Replace** is ticked; then Cairn lists them and asks
  first. A damaged sound is listed and the others go on; each kind of remark is reported once with the number of sounds
  it concerns.
- An **`.xm`** converts from its render: the WAV is exactly what the tab plays, and the report says the output is a
  recording of the module (its patterns and instruments are not kept) and, for a module with several songs, that only
  the first was converted (SND031).

### XM music

Walk-through: [Play and convert XM music](USAGE.md#play-and-convert-xm-music).

**What opens.** Any FastTracker 2 module (`.xm`, a file starting with `Extended Module: `), in the Sounds module,
read-only; Red Faction for N-Gage's nine songs are XM files. Other module formats are not opened. Cairn never writes
`.xm`: **Save As** writes a WAV, and the game does not load module music (VPP009 in a packfile).

**How it plays.** Cairn renders the module with libopenmpt 0.8.9 (BSD-3-Clause; `cairn-openmpt.dll`, shipped beside
the Ogg Vorbis encoder's `cairn-vorbis.dll` and built from the pinned source release by `native/openmpt/build.ps1`):
the first song, once, at 44,100 Hz, 16-bit stereo, without dither, so every render is the same. The render stops at
15 minutes (SND030). The waveform, **Play**, **Loop** (the whole render) and the packfile preview all use the render.

**Module details** (the **Module** heading of the details pane):

| Row | What it shows |
|---|---|
| Title, Artist, Tracker | As the file names them (Artist only when present). |
| Format | The format and its version, such as `FastTracker 2 v1.04`. |
| Module channels, Patterns | The module's channel and pattern counts. |
| Orders | The song's order list length, and the order it restarts at when not 0. |
| Instruments, Instrument samples | The counts. |
| Songs | Only when the module holds more than one. |
| Song length | As libopenmpt measures it (the render may run a fraction of a second longer, to the end of the last row). |
| Frequencies | Linear or Amiga. |
| Start speed | Ticks per row and BPM. |
| Rendered by | The libopenmpt version, 44,100 Hz stereo. |

In a packfile, an `.xm` entry is **FastTracker 2 music**, its Info column shows the format, channels and length, and
its details list the title, tracker, format, channels, patterns, orders, instruments, samples and duration.

If `cairn-openmpt.dll` is missing, an `.xm` is refused with "The XM player (cairn-openmpt.dll) is missing from this
installation; reinstall Cairn to play .xm music."

### Sound settings

**Tools › Settings… › Sounds**:

| Setting | What it does |
|---|---|
| Format | WAV (16-bit PCM) or Ogg Vorbis: what **Convert** offers first. |
| Ogg Vorbis quality | q-1 to q10 (default q5), with the nominal bitrate for 44.1 kHz stereo beside it. |
| Where the files go | Into the packfile, next to the source, or a folder: what **Convert** offers first. A sound not from a packfile falls back to the next choice. |
| Keep loop points | Writes the loop into a WAV's `smpl` chunk, or as `LOOPSTART`/`LOOPLENGTH` comments in an Ogg. |

Replacing files of the same name is not a setting: tick **Replace** in the Convert window each time.

### Sound problem codes

| Code | Meaning |
|---|---|
| SND002 | The header's data size differs from the data in the file (cut short, or extra bytes). |
| SND003 | Frames with an out-of-range filter or shift, decoded as the console does. |
| SND004 | Bytes at the end that do not make a whole 16-byte frame (ignored). |
| SND005 | A one-shot sound without an end flag: it may be cut short. |
| SND006 | An unusual envelope value (information). |
| SND007 | An implausible pitch value: the sound plays at 22,050 Hz. |
| SND008 | The header's time and the data's length differ by more than 50 ms (information). |
| SND009, SND010 | A `.vmu` whose block count or last block does not match its data. |
| SND011, SND012 | The older 12-byte header; silent padding dropped (information). |
| SND013 | The file holds no sound data. |
| SND014 | Streaming-buffer loop flags in a sound that does not loop (information). |
| SND015 | The two channels of a `.vmu` end at different frames. |
| SND016 | The looping flag and the sound time disagree (information). |
| SND020, SND021 | Samples wider than 16 bits; loop points outside the sound. |
| SND030 | An `.xm` plays for longer than 15 minutes (it may never end); the render stops there (warning). |
| SND031 | An `.xm` holds several songs; only the first is played and converted (information). |

## Levels and groups (RFL, RFG)

Walk-through: [Levels and groups](USAGE.md#levels-and-groups-rfl-rfg). **Help › Levels and groups (.rfl, .rfg)** has
a summary in the app.

### Level tabs and menu

Levels (`.rfl`: Red Faction and its pre-release versions, Alpine Faction, Red Faction II; and Red Faction for N-Gage's
`.xff` levels) and group files (`.rfg`) open read-only: **Save** and **Save As** are off and nothing in the tab changes the file. A file without the level or
group file signature is refused when it is opened; the rest is read after the tab opens. Levels up to 1 GB open.

**Level menu** (with a level or group file in front): **Convert…** (**Ctrl+Shift+E**), **Frame all** (**F**), **Fly
camera** (**V**). **File › Import › Group file from glTF, OBJ or mesh…** converts a `.gltf`, `.glb`, `.obj`, `.v3m`
or `.v3c` on disk to a group file and opens it. **File › Import › Group file from Cube engine map…** does the same
for a Cube engine map (`.ogz`, `.cgz`; see [Cube engine maps](#cube-engine-maps)).

**Toolbar** above the preview: **Compiled** and **Brushes** (levels only), **Faces**, **Objects**, **Lighting**,
**View**, **Fly**, **Frame**, the counts (triangles drawn, textures, missing textures), **Convert…**.

**Facts** (left pane, **Copy all**). A level: **Level** (name, author, save time, format version, which game loads
it), its properties and statistics, **Alpine Faction** settings, **References** (every file it names: in this
packfile, beside the level, in the game data, or missing), **Preloads**, **Geometry** (compiled and brush triangles,
brushes by kind, movers, face classes), **Groups** (with their movement), **Lightmaps**, **Notes**, and **Reading**
(each section and how it was read; anything kept as stored or damaged is flagged). A Red Faction II level gets the
same rows (here and in the packfile details pane): its properties add the editor's light-bake sun (colour,
direction, intensity, spread), the **Hardlight** colour and intensity and the **Lightmap multiplier**; its rooms have
no sky or liquid count; its statistics count the RF2-only objects (coronas, mirrors, destructible brushes,
conversations, spline paths and others); **Sections** names each RF2 section, and those whose layout is not known
show their record count only ("count only; layout not known") or are skipped. Its textures are looked up in its
`.peg` packs (in this packfile) and the install's shared packs (in the game data); other files, and textures in no
pack, are listed without a location and never called missing. A group file: **Group file**
(format version, which editor loads it, groups, brushes, faces, triangles, objects, Alpine data), **Groups**,
**Objects** by type, **Textures** with where each was found, and **Reading**. Problems are listed at the top.

**Status bar.** The format and version, and the counts.

**Keys** in the preview:

| Keys | Action |
|---|---|
| Left-drag | Orbit |
| Middle-drag, **Shift**+left-drag | Pan |
| Wheel | Zoom (in fly mode: step forward or back) |
| Click | Show the face or object under the pointer |
| **Esc** | Clear the shown face or object |
| **F** | Frame the whole level |
| **Home** | Reset the view |
| **1**, **3**, **7** | Front, side, top view |
| **V** | Fly camera on or off |
| **W**, **A**, **S**, **D**, **Q**, **E** | Fly forward, left, back, right, down, up (**Shift** faster, **Ctrl** slower). While flying these keys belong to the camera: **Ctrl+W** does not close the tab. |
| **Ctrl+Shift+E** | Convert |

### Level preview

The preview is built in the background, one batch per texture, and draws the front of each face only, as the game
does. A level opened from a packfile takes its textures from that packfile first, then the search folders and the
game; a Red Faction II level from its `.peg` packs (its own, then the install's shared packs). A missing texture
draws in a flat colour.

| Face class | Faces |
|---|---|
| **Ordinary faces** | In none of the classes below. |
| **Portal** | Joining two rooms; the game does not draw them. Hidden at first. |
| **Detail** | Of detail brushes. |
| **Sky** | Showing the sky. |
| **Invisible** | Colliding but not drawn. Hidden at first. |
| **Holes** | Detail faces whose texture has holes shots pass through. |
| **Liquid surface** | The surfaces of liquid rooms, drawn see-through. |
| **Alpha** | Drawn with their texture's transparency. |
| **Full bright** | Drawn without lighting. |
| **Scrolling** | Whose texture scrolls. |

A face in several classes is hidden when any of its classes is unticked. **Both sides of each face** draws backs too.

| Objects | Markers |
|---|---|
| **Lights** (shown at first) | Lights. |
| **Player start and respawn points** (shown at first) | The player start, respawn points. |
| **Items** (shown at first) | Items. |
| **Entities**, **Clutter**, **Triggers and events** | Those objects. |
| **Other objects** | Sounds, emitters, regions, nav points, cameras, Alpine meshes and the rest. |

**Lighting**: **Full bright** (each texture at its own colours), **Level ambient light** (the level's ambient colour;
full-bright faces stay bright), **Shaded** (a light from the camera's side). Lightmaps are not drawn.

**View**: **Faces**, **Faces and edges** (each face's outline, each edge once, over the faces and hidden behind nearer
ones; the triangles a face is split into are not outlined) or **Edges only** (the outlines alone, a wireframe), and
**Statistics** in the lower right corner: **Faces**, **Triangles**, **Vertices** (distinct corner positions),
**Edges**, **Rooms** (compiled geometry) or **Brushes**, **Movers**, **Textures** (with the missing ones) and
**Objects**. The edges are placed again each time the camera moves (about 4 ms for L1S1's 14,000 edges).

**Size limit.** Above the triangle limit (300,000 at first; **Settings › Levels & groups**) the preview says how many
triangles the level has and waits for **Build the preview**. Hiding face classes or switching geometry changes the
count. The face classes, markers, lighting, both sides, edges and statistics are remembered for the next level.

### Level convert window

**Level › Convert…**, **File › Convert to**, an entry's **Convert to**, or **Packfile › Convert levels…** for a
selection. Only the sections that apply to the sources and the chosen format are shown.

| Section | Options |
|---|---|
| **Format** | **glTF (.gltf + .bin, textures beside it)**, **glTF binary (.glb, textures inside)**, **Wavefront OBJ (.obj + .mtl, textures beside it)**, **Static mesh (.v3m)**, **Group file (.rfg)** (levels). |
| **Geometry** (levels) | **Compiled geometry (what the game draws)**, the default for glTF, OBJ and static meshes; **Brushes (what the level editor works on)**, the default for group files; **Include the movers**. Group files have only brushes. |
| **Faces to include** | The face classes of the preview; portal and invisible faces are left out at first. For a group file this applies to compiled geometry only (brushes stay whole). |
| **Objects to carry** | Lights, Items, Clutter, Entities, Triggers, Events, Spawn points, Nav points, Regions, Sounds, Effects and decals, Cameras, Alpine meshes, Coronas, Keyframes; **All**, **None**. For glTF and group files. |
| **Textures** | **Write the textures as PNG files** beside the output (**Put the textures inside the .glb** for `.glb`); off writes the names only. |
| glTF | **Keep each brush's position and rotation on its node** or **Move the vertices into world space**; **Write the lightmap coordinates (TEXCOORD_1)**. |
| OBJ | **Write triangles instead of the faces' polygons**; **Write Cairn's comment lines** (face and brush flags Cairn reads back). |
| **Static mesh** | **One submesh per brush, room or mover**, or **One submesh for the whole level**. |
| **Red Faction II** | See [Red Faction II level options](#red-faction-ii-level-options). Shown when a source is a Red Faction II level. |
| **Red Faction for N-Gage** | **Red Faction metres per N-Gage unit** (2.35), **Default scale**, **Copy the textures beside a static mesh or group file**. Shown when a source is an `.xff`. See [Red Faction for N-Gage levels](#red-faction-for-n-gage-levels). |
| **Cube engine** (*game* **map**) | **Red Faction metres per map unit** (per cube for Cube and AssaultCube), **Default scale**, **Smallest cube kept** (`.ogz` only), **Copy the textures beside the group file**, **Material maps and scrolling** (`.ogz` only), **Name prefix**, **Objects to carry** (Lights, Items and flags, Spawn points, Jump pads, Teleporters, Map models). Shown for a Cube engine map, in place of Geometry, Faces to include and Objects to carry; the format is always **Group file (.rfg)** and **Where** offers next to the source or a folder. See [Cube engine maps](#cube-engine-maps). |
| **Brushes** (meshes, glTF, OBJ) | **Solid when closed, else detail (recommended)**, **Always solid brushes**, **Always detail brushes**. Brushes Cairn wrote to glTF or OBJ keep their own flags. |
| **Level of detail** (`.v3m`, `.v3c`, glTF, OBJ) | LOD 0 (the most detailed) to LOD 5; a submesh with fewer LODs uses its last one. A glTF or OBJ file Cairn wrote from a mesh holds each submesh once per LOD; only the chosen LOD becomes a brush. |
| **Where** | **Into the packfile** (for a file opened from one: new entries, one undo step), **Next to the source** (never the game folder), **Into a folder**; **Replace** (off: a taken name gets a free one; on: Cairn asks before replacing). |

**What each format holds.**

- **glTF**: one node per brush (or per room and mover for compiled geometry) with its position and rotation, one
  material per texture and render state, REDUX's keys (`rf_type`, `rf_brush_uid`, `rf_texture`) and Cairn's own
  extras (solid flags, life, state, face flags, smoothing groups, scrolling, groups and moving groups). Objects are
  empty nodes with their fields; lights are also glTF lights. Textures are PNG images (`rf_texture` keeps the RF
  name). Coordinates are mirrored on X, as in Cairn's mesh glTF. Vertices are split where position, UV or normal
  differ.
- **OBJ**: one object per brush, room or mover, one material per texture; the `.mtl` names the PNG copy (or the RF
  name). With Cairn's comment lines, the brush uids, solid flags, transforms, groups and face flags come back when
  Cairn reads the file.
- **Static mesh**: built and checked as any mesh: submeshes split at 7 textures, batches split at the engine's size
  limits, names shortened to 23 characters (texture names over 31 characters are errors), and every mesh check shown
  in the report.
- **Group file**: see [Group files Cairn writes](#group-files-cairn-writes).

### Group files Cairn writes

Cairn writes group files in the layout of version 300, the one Alpine Faction's level editor writes, and reads the
older versions too. A written group file reads back in Cairn as the same groups, brushes and objects.

**From a level.** The first group is named after the level and holds the brushes and objects that are in no group,
and every Alpine mesh and corona; then one group per group of the level, with its members, and moving groups with
their keyframes and mover brushes. Brushes keep their uids, flags, life, textures, texture coordinates, smoothing
groups and scrolling. Brushes lose their lightmaps (the editor lights the level again when it is built) and any
selection state. The compiled-geometry choice makes one detail brush per room, plus the movers. Not carried
(LC075): the player start, cutscenes and their paths, waypoint lists, nav point links, editor-only lights, the level's
properties and information, Alpine Faction's level settings and the preload lists.

**From glTF.** One brush per mesh node (nodes sharing an `rf_brush_uid` merge). The node's rotation and position place
the brush; scale, shear or a mirror is applied to the vertices (LC078). Cairn's extras bring back faces as polygons,
their flags, smoothing groups and scrolling, the brush's flags, life and state, groups and moving groups, and objects.
From other tools: triangles, an unlit material becomes full bright, a double-sided one is written both ways, glTF
lights become RF lights, and texture names come from `rf_texture`, the material's name or its image (`.png` and
`.jpg` give a `.tga` name).

**From OBJ.** One brush per object or group. Cairn's comment lines bring back uids, flags, transforms and groups;
REDUX's brush names (`Brush_<uid>_…`) give the uid and flags; smoothing groups (`s`) give smoothing; `illum 0` gives
full bright. Texture names come from the `.mtl`'s image, else the material's name.

**From a mesh** (`.v3m`, `.v3c`). One brush per submesh at its offset, from the chosen LOD; a character in its bind
pose; double-sided faces written both ways; emissive materials full bright.

**Checks before writing** (sources without stored brush flags): vertices at the same position are welded; faces with
no area or a repeated corner are dropped (LC072); faces with more than 16 corners are split into triangles (LC074);
smoothing groups come from the normals when there are none; a mesh is solid only when it is closed (every edge shared
by two faces, once each way) and faces outward, else it becomes a detail brush (LC071; a warning when **Always solid**
keeps it solid); a brush over 5,000 triangles is reported (LC073). Uids that are missing or repeated get new ones
(LC077).

### Red Faction II level options

The **Red Faction II** section of the Convert window, for Red Faction II levels (format version 295). Defaults are
REDUX's; **Defaults** puts them back, and the window remembers your values. A number below or at 0 turns red and turns
**Convert** off.

| Option | Default | What it does |
|---|---|---|
| **Translate the names to Red Faction textures** / **Keep the Red Faction II names and textures** | Translate | Translate renames each texture to the Red Faction texture REDUX's tables match it with; names without a match stay. Keep keeps the names; a static mesh or group file gets the textures from the level's `.peg` packs written beside it as `.tga`. glTF and OBJ always write the textures as PNG. |
| **Light intensity ×** | 1 | Multiplies every light's intensity. |
| **Light range ×** | 3 | Multiplies every light's range: Red Faction II's range is where light falls to half, Red Faction's where it reaches nothing. |
| **Apply the level's lightmap multiplier** | on | Multiplies every light's intensity by the level's lightmap multiplier. |
| **Fill lights where only baked light shows** | on | Adds up to eight lights where the level's baked colours show light that no light or corona explains. |
| **Jump pad strength ×** | 0.8083 | Red Faction II's gravity is stronger, so the same jump needs less push. |
| **A light for each coloured corona** | on | Red Faction II bakes coronas into its lighting; this adds a Red Faction light for each coloured one. |
| **Corona light range**, **Corona intensity ×** | blank | Blank fits them to the level's baked colours. |
| **Keep the coronas (as Alpine coronas)** | on | Keeps each corona as an Alpine Faction corona, with Red Faction II's halved cone angle doubled. |
| **Clutter as Alpine static meshes** | on | Places each clutter object as an Alpine mesh named after its mesh in the install's clutter table (convert those meshes too); clutter the table does not name is kept and reported. |
| **Geoable brushes without the detail flag** | off | Clears the detail flag of geoable detail brushes so Red Faction can geomod them. |
| **Leave out invisible trigger brushes** | on | Leaves out the breakable invisible brushes that only trigger events. |

Always: textures come from the level's own `.peg` packs and the install's shared packs, and the clutter table from the
install, when Cairn can tell which install the level belongs to (from its `.toc_group`, or by looking up from the
level's folder). Face flags are mapped to Red Faction's, scroll periods become scroll speeds, geoable brushes become
Alpine Faction geoable brushes, and Red Faction II-only brush flags are dropped. Entities, nav points, room effects and
a few other sections are not converted; item and event class names are kept as they are; vertex colours are not
written. The report lists each of these (LC090 to LC097).

### Red Faction for N-Gage levels

Walk-through: [Convert a Red Faction for N-Gage level](USAGE.md#convert-a-red-faction-for-n-gage-level). The `.xff`
format is under [Red Faction for N-Gage model conversion](#red-faction-for-n-gage-model-conversion).

**Opening.** A level `.xff` (Cairn tells it from a model by its content) opens read-only in a level tab, from the
archive (**Open in Cairn**, which reads the files it places and its scripts from the same archive) or from disk (the
same files from its folder). The status bar says "Red Faction for N-Gage level". The level is read at the scale last
used in the Convert window; a conversion with another scale reads it again.

**Facts.** **Level**: format, file size, single player or deathmatch (a level with respawn points), the scale.
**Geometry**: triangles, rooms (areas, room volumes, portals), brushes (one per mesh), face classes. **Placed as
geometry**: the doors, buttons, walls and props the level places. **Objects**: the player start, multiplayer respawn
points, entities by class ("4 placed, 10 spawned by volumes"), items, clutter, triggers and UnHide events. **Not
converted** (flagged), **Script triggers** (each with its script, and whether it is beside the level), **Textures**
(where each was found), **Missing files** (placed files not beside the level) and reading problems.

**Options** (the Convert window's **Red Faction for N-Gage** section; remembered with the other options, which a
conversion made without the window uses too):

| Option | Default | What it does |
|---|---|---|
| **Red Faction metres per N-Gage unit** | 2.35 | How big the level becomes, from 0.01 to 100 (the same range as the Meshes module's). 2.35 matches the N-Gage player's size to Red Faction's (measured from the game's sizes; the files do not say). **Default scale** puts it back. A number outside the range turns red and turns **Convert** off. |
| **Copy the textures beside a static mesh or group file** | on | Writes the textures the level uses beside a `.v3m` or `.rfg`, each `.pcx` decoded and written as the `.tga` the output names. glTF and OBJ get PNG copies instead. |

**Textures.** A 16-bit `.tga` whose header declares an alpha bit that no pixel sets (39 of the game's textures, among
them `txtr_mtl_dark_grating01.tga` and `txtr_mtl_panel08_X.tga`) draws opaque in the N-Gage game. Cairn shows it
opaque in the level's tab and preview, copies it beside a `.v3m` or `.rfg` with its header's alpha-bit count cleared
(pixels unchanged), and writes an opaque PNG for glTF and OBJ, as the Meshes module does; the report (LC102) names
these textures. A `.v3m` or `.rfg` names each `.pcx` texture as `.tga`, as Red Faction's editor and levels take
`.tga`, and its copy is the `.pcx` decoded and written as a 24-bit `.tga` (one that cannot be decoded is reported,
LC102, and not copied). Every other texture is copied as it is, and Red Faction levels' textures are never changed.

**Geometry.** Each mesh is placed in Red Faction space (see the space rules in
[Red Faction for N-Gage model conversion](#red-faction-for-n-gage-model-conversion)). One room per area of the level
holds its meshes, its bounds grown by the area's `room` volumes; meshes outside every area are in no room. Portals
come from the `portal:<area>` volumes, each joining its own area to the one it names.

Brushes follow Red Faction's own levels: RED's world starts solid and its build cuts rooms out of it with air brushes,
which RED stores with their faces pointing in. Each area's room is one air brush made of its own opaque faces (not
the placed scenes'):

- Corners within 1 cm are one corner, and a corner that lies on another face's edge is added to that face (on the
  nearest edge, if it lies on two). Faces with no area, and faces given twice or back to back, are left out.
- Faces join across their edges. Where more than two faces meet at an edge (a floor against a wall that goes on below
  it, a fin on a wall), each face joins the one facing it across the air in front of it. The room is the joined piece
  with the largest area; it may touch itself along an edge.
- Each hole is closed 0.25 m out from the room: a flat hole by a tunnel, a hole that bends round a corner by a low
  pyramid, and a hole that passes a corner twice as two holes. A doorway's reaches into the next room, so the two air
  brushes overlap. A doorway is a hole inside one of the area's portal volumes, or one whose corners meet another
  area's. Any other hole's is a recess, so glass, a grate or a placed door in the opening stays in front.
- Each side takes the texture of the wall beside its edge. A side in that wall's plane (a tunnel running on along a
  hallway, where it lies on the next room's wall) also carries on its texture coordinates and smoothing, so it looks
  the same whichever face RED keeps; other sides are mapped flat. A doorway tunnel's far end, inside the next room,
  is invisible (`mtl_invisible02.tga`); a recess's is textured like the wall.
- The result must be closed (every edge used as often one way as the other), face inward and be more wall than hole.
- An area whose largest piece faces outward has no walls of its own (only props, or see-through walls): it gets no
  air brush, and its meshes are detail brushes in the rooms around it. An area whose walls do not close becomes an
  invisible air box around its meshes (grown by its `room` volumes), 0.5 m larger on every side, and the report
  warns that RED's build removes the walls of any room the box overlaps. 406 of the 407 areas of the 35 levels are
  rooms; the other (level 05b's `room10`) has only props.

The faces left over become one detail brush per mesh node, at the middle of its bounds, through the same checks as
any model. These are props, decals, see-through and glowing parts, the placed doors and walls, and the meshes in no
area (signs and posters at the scene's root). A detail brush that lies wholly outside every air brush is reported
(LC100), because it would be in no room. The preview and the
glTF, OBJ and `.v3m` conversions leave invisible faces out by default. Faces whose stored normals bend away from the face share their mesh's smoothing group.
Parts without UVs have no texture.

| N-Gage blend | Face |
|---|---|
| Source alpha, inverse source alpha | Alpha |
| One, one (additive) | Full bright |
| Zero, inverse source colour (darkening) | Alpha (it does not darken) |
| Any other | Ordinary |

**Lighting.** The baked vertex colours are dropped and no lights are placed: add lights and build the lighting in the
editor. The report counts the flare sprites (`Light##`), which mark the lamps; the N-Gage lights' fields are not
known and they are not converted.

**Objects.** A table maps the scenes a level places to Red Faction classes:

| N-Gage file | Red Faction | Kind |
|---|---|---|
| `enemy_ug.xff` | `guard1` | Entity |
| `enemy_esg.xff` | `elite` | Entity |
| `enemy_rtg.xff` | `riot_guard` | Entity |
| `enemy_scmdr.xff` | `guard2` | Entity |
| `enemy_smbot.xff` | `Spike` | Entity |
| `enemy_mrchvy.xff` | `merc_heavy` | Entity |
| `enemy_mtnt.xff` | `mutant1` | Entity |
| `enemy_trrt.xff` | `Auto Turret` | Entity |
| `weapon_sntrygn.xff` | `Stationary Turret` | Entity |
| `enemy_scrtr.xff` | `Sea_Creature` | Entity |
| `enemy_sub.xff`, `vehicle_sub.xff` | `sub` | Entity |
| `enemy_mnr.xff`, `enemy_orn.xff` | `miner1` | Entity |
| `enemy_mdc.xff` | `medic1` | Entity |
| `enemy_hendrix.xff` | `comp_tech` | Entity |
| `enemy_gryphon.xff` | `admin_male` | Entity |
| `enemy_eos.xff` | `eos` | Entity |
| `enemy_capek.xff` | `Capek` | Entity |
| `enemy_masako.xff` | `masako` | Entity |
| `enemy.xff` | `env_guard` | Entity |
| `vehicle_atv.xff` | `Jeep01` | Entity |
| `item_healthpack.xff`, `item_armor.xff`, `item_envrost.xff` | `Medical Kit` (25), `Suit Repair` (25), `Miner Envirosuit` | Item |
| `ammo_pstl.xff`, `ammo_ssltrfl.xff`, `ammo_hvy.xff`, `ammo_snprrfl.xff` | `12mm_ammo` (32), `5.56mm_ammo` (42), `7.62mm_ammo` (99), `.50cal_ammo` (6) | Item |
| `ammo_rcktlnchr.xff`, `ammo_rldrvr.xff`, `ammo_flmthrwr.xff`, `ammo_cntrlbtn.xff` | `rocket_launcher_ammo` (6), `railgun_bolts` (8), `Napalm` (100), `riot_stick_battery` (100) | Item |
| `weapon_ultrpstl.xff`, `weapon_smg.xff`, `weapon_assltrfl.xff`, `weapon_shtgn.xff` | `Handgun` (16), `Machine Pistol` (32), `Assault Rifle` (42), `Shotgun` (8) | Item |
| `weapon_snprrfl.xff`, `weapon_rcktlnchr.xff`, `weapon_hvymchngn.xff`, `weapon_rldrvr.xff` | `Sniper Rifle` (6), `rocket launcher` (6), `heavy machine gun` (99), `rail gun` (8) | Item |
| `weapon_rtshld.xff`, `weapon_fsnrcktlnchr.xff`, `weapon_rmtchrg.xff`, `weapon_grnd.xff` | `riot shield`, `shoulder cannon`, `Remote Charge`, `grenades` (3) | Item |
| `exploding_barrel.xff` | `Oil Drum` | Clutter |
| `player.xff` | The player start | |

Item counts are in brackets (1 where none is given). Some rows are the nearest class rather than a true match (for
example `guard2` for the security commander, `miner1` for Orion, `sub` for the player's sub). Left out, and listed in
the report: `enemy_lrbt.xff` (a yellow robot), `enemy_dopefish.xff` (the Dopefish), `enemy_trpd.xff` (a torpedo),
`item_ammo.xff` (a generic ammunition box), `player_client.xff` and `player_server.xff` (multiplayer player models).
Any other placed character or level is listed as unmapped. Every object keeps the N-Gage node's name as its script
name.

- **Enemies.** An enemy the level places (an `enemy_*.xff` or the sentry gun) is an entity there from the start. An
  enemy spawn point (marker 42xx, spawning enemy type 32xx) is an entity of that type with **Start hidden** set. The
  enemy-group volume (3116) named after spawn points becomes a box trigger linked to one **UnHide** event, which links
  to every spawn point of that name, so they appear together when the player walks in. Placed enemies and spawn
  points are never merged. A spawn point without a volume stays hidden (a warning); a volume without a spawn point is
  left out.
- **Triggers.** Script volumes (3106) and the level end (2025, 3112) become box triggers at their volume, named after
  the volume. The report names the script each ran (`C<NN>_<name>.txt`, checked beside the level): Red
  Faction cannot run them, so link the triggers to events yourself; link the level end to a **Load_Level** event.
- **Respawn points.** Deathmatch spawns (3103) become multiplayer respawn points.
- **Player start.** From `player.xff`, at its position and rotation. A group file cannot hold it: the report gives
  the position.
- **Doors, buttons, walls and props** placed as their own files hold no animation (the N-Gage game moves them in
  code), so their meshes join the static geometry and the brushes.
- **Not converted:** instant-death and damage volumes, mode-change volumes and two volume types of unknown meaning,
  flare sprites, particle emitters, lights, and the left-out files above.

The table is built into Cairn: one row per placed file, with its kind, class, enemy type and item count.

### Cube engine maps

Walk-through: [Convert a Cube engine map](USAGE.md#convert-a-cube-engine-map). Maps are read and converted to a group
file only (**File › Import › Group file from Cube engine map…**); they do not open in tabs, have no preview, no file
association and no **Convert to** in a packfile, and Cairn never writes them.

| Game | File | Versions read | Checked against sample maps |
|---|---|---|---|
| Cube 2: Sauerbraten | `.ogz` (`OCTA`) | 1 to 33 | 6, 7, 8, 21, 24, 26 to 29, 31 to 33 (335 maps) |
| Tesseract | `.ogz` (`TMAP`, or `OCTA` from early Tesseract) | `TMAP` 0 and 1, `OCTA` 33 | `TMAP` 1 and `OCTA` 33 (14 maps) |
| Cube | `.cgz` (`CUBE`) | 1 to 5 | 3 to 5 (120 maps) |
| AssaultCube 1.0 to 1.3 | `.cgz` (`ACMP`, or `CUBE` in early maps) | 6 to 10 | 6, 8, 9 (1.0 to 1.2, 652 maps) and 10 (1.3, 44 maps) |

A version not checked against a sample map is read by the rules of the game's own source, and the report says so
(LC103). Sauerbraten versions 7 and 8 store deformed cubes in an older form that Cairn does not convert: their shapes
are approximate, and the report counts them. Lightmaps, PVS data and Tesseract's blend map are skipped. AssaultCube maps
older than 1.3 have their entities converted as AssaultCube 1.3 converts them when it loads them. A map whose gzip
checksum is wrong (some old Sauerbraten maps) still reads. A damaged map (cut short, or with records that do not fit)
is refused with the reason rather than filled in.

**Limits.** A map file up to 256 MB; an `.ogz` up to 256 MB once inflated and 16 million octree nodes; a `.cgz` up to
64 MB once inflated. A conversion that would make more than 250,000 brushes is refused (LC105, an error), naming the
detail level that would fit. Texture images up to 64 MB each. Configs: one map's config reading stops after 64 MB of
script, counting each run of every file and loop (a note in the report; what was read stands), with at most 4,096
files, 4 MB per file, 16 levels of `exec` and `loop`, 65,536 runs of one loop and 1,000,000 commands. Map models: a
model file up to 64 MB; an `.md3` up to 1,048,576 triangles and as many vertices over all its surfaces; a model with
more than 262,144 triangles to draw is not converted (listed in the report).

**Finding the install.** Cairn walks up from the map's folder to the folder that holds the game's default map settings
(`data\default_map_settings.cfg` for Sauerbraten and Cube, `config\default_map_settings.cfg` for Tesseract and
AssaultCube) and reads configs, images and models only inside it. Sauerbraten and Tesseract run the default settings
and the map's own `.cfg` (beside the map); Cube and AssaultCube up to 1.2 the default settings, the map folder's
`package.cfg` and the map's `.cfg`; AssaultCube 1.3 maps saved with an automatic map config (all the official ones)
use only the config stored in the map. The config reader follows `exec`, `loop`, `texture`, `texturereset`,
`texscale`, `texrotate`, `texoffset`, `texscroll`, `texcolor`, `setshader`, `setshaderparam`, Tesseract's texture
helpers, the map model commands and `skybox`; conditions, aliases and other commands are skipped and counted in the
report (LC107). Without an install the brushes still convert: the faces name `cube_<index>.tga` and no map models are
found.

**Options** (the Convert window's **Cube engine** section; remembered with the other choices, the scale for each game
on its own):

| Option | Default | What it does |
|---|---|---|
| **Red Faction metres per map unit** (per cube for Cube and AssaultCube) | Sauerbraten 0.125, Tesseract 0.09375, AssaultCube 0.375, Cube 0.4375 | How big the level becomes, from 0.001 to 10. Sauerbraten's is the game's own 8 units to a metre; the others are derived from each game's player size and are estimates. **Default scale** puts it back. A number outside the range turns red and turns **Convert** off. |
| **Smallest cube kept** (`.ogz` only) | 1 unit | 1, 2, 4, 8 or 16 units. Cubes smaller than this merge into the cube of this size around them: solid when at least half of it was solid, else empty, each side textured as its small cubes showed it. A `.cgz` always converts whole (a value remembered from an `.ogz` is not used for it). |
| **Copy the textures beside the group file** | on | Writes each texture the map (and its map models) use beside the `.rfg`, decoded from the game's image to the `.tga` the faces name: 24-bit, or 32-bit when a pixel is not opaque. Off writes the names only. |
| **Material maps and scrolling** (`.ogz` only) | on | Writes an `.atx` for each texture that has more than an image, which its faces name. Needs the textures copied. See below. `materialMaps` in `cairn-cli`. |
| **Name prefix** | the map's first four letters or digits, lower case, and `_` (`another_way.ogz`: `anot_`); empty after you last cleared it | Put before the name of every texture, skin and mesh the conversion names (the files written beside the `.rfg` and every reference to them: brush faces, mesh materials, placed meshes), so they do not clash with another installed map's files (the game finds files by name in all packfiles). Never put before stock Red Faction names (`sld_invisible01.tga`). Up to 8 letters, digits, `_` or `-`; anything else turns red and turns **Convert** off. Only whether it was cleared is remembered; the prefix itself comes from each map's name. |
| **Objects to carry** | all | **Lights**, **Items and flags**, **Spawn points**, **Jump pads** and **Teleporters** (Sauerbraten, Tesseract and Cube) and **Map models** (with Teleporters, also the teleporters' models). Kinds the map's game does not have are not offered. |

**Geometry.** The map is turned into Red Faction's axes (Y up). A `.cgz` is centred horizontally on the origin, with
heights kept; an `.ogz` is centred on the middle of its geometry (the report's LC103 names the map point that becomes
the origin), because RED's build leaves holes in geometry more than 1,024 m from the origin (single precision steps
there are larger than its 1e-4 tolerance; Sauerbraten's largest worlds reach 2,048 m). Every corner is computed once
from its grid point, so neighbouring brushes share their corners exactly. Brushes are written in this order, which RED
applies in turn to a world that starts solid:

- **Air brushes** carve the open space. Open cubes merge into boxes while every side keeps one texture (an `.ogz` air
  cube whose side meets walls of two textures is split until each side has one). A side takes the texture of the wall
  the game draws there; a side that meets no drawn wall takes a hidden neighbour's, else slot 1. In a `.cgz`, each
  corner cube is cut on its diagonal (an aligned block of 2×2 to 32×32 corners on one diagonal, as the games draw it),
  the diagonal wall textured from the solid side. Open squares and corner halves join into air brushes over convex
  footprints of up to eight sides (vertical prisms, their sides along the grid or its diagonals) while they keep one
  floor and ceiling height and texture and each side shows one wall texture: first into trapezoids row by row, then
  any two brushes sharing a whole side whose union stays convex. A straight diagonal wall is one face, except where
  the games restart its texture at every corner (diagonals drawn from their larger x), which keeps one face per corner.
  A side showing both a lower and an upper wall of different textures takes the lower one (reported). An `.ogz` air
  box is then cut in two (repeatedly) wherever one of its sides could collect more than 12 corners in RED's build,
  counting its four and every point inside one of its edges where a touching box's side meets it or a detail brush
  has a corner: RED adds those corners in its t-joint pass (and a few more the count cannot foresee), splits a face of
  more than 16, and can leave a hole where they run along one edge (reported, LC104).
- **Solid brushes** (`.cgz` only) fill back what the air carved too much: the heightfield slopes (each sloped square
  carved to its lowest floor or highest ceiling corner, then refilled by solid prisms over convex patches of
  triangles on one plane, joined along rows and across them, so a ramp is one prism).
- **Detail brushes** (`.ogz` only) fill back an `.ogz`'s deformed cubes: each convex one is a closed convex brush
  (runs of equal ones joined), concave ones are grouped per 64-unit cell with up to 2,000 triangles each (flat ones
  are open sheets). RED does not cut detail brushes, so they never seal a room; the carved boxes do. They are not solid
  brushes because RED cuts a solid's sloped plane through the faces around it in single precision, which leaves holes;
  with only axis-aligned air boxes on exact grid points in the cut, it leaves none. A detail brush's face that the map
  never shows, because the cube beside it is solid or covers it with its own face, keeps its place (the brush stays
  closed) but gets `sld_invisible01.tga`, which the game does not draw and RED gives no lightmap (LC104 counts these
  faces); a face only partly covered keeps its texture.
- **See-through brushes** (`.ogz` only), detail brushes too: cubes with the alpha material. To the air brushes they are
  open space, because the games draw the walls against them. Whole cubes join into boxes while every side keeps one
  texture (named `see-through <number>`); deformed ones are made as the other deformed cubes but never joined or
  grouped with ordinary ones. A side against another see-through cube, which the games do not draw, is invisible. RED
  marks a face as see-through from its texture's alpha channel on detail brushes only. When cubes merge at the detail
  level, the merged cube is see-through when more than half of what is solid in it is.

Faces with the sky texture (slot 0), and an `.ogz`'s air sides at the world's edge, are ordinary faces with Red
Faction's stock invisible texture `sld_invisible01.tga` and no face flags (no show sky); the texture is not copied,
counted or renamed, and a map's own image of that name takes a numbered name. In merging the sky still counts as a
texture of its own, so a sky side and a textured side never become one face.

In a `.cgz`, Cube's trigger doors (stored open) and `SEMISOLID` cubes are built solid, and the grid's two-cube border is
left solid.

**Textures.** A face's texture index is resolved through the configs to an image, as the game does: an index with no
slot uses slot 1 (Sauerbraten, Tesseract) and a slot the configs removed uses the game's "no texture" image (Cube's is
its crosshair image). The name is the name prefix, then the image's file name with `.tga`: the whole name is kept to
31 characters (the game keeps texture names in 31 and does not find a longer one) by shortening the file name's stem,
the prefix and extension kept whole, and numbered (`_2`) when two names would be the same, case ignored, always in the
same order; a mesh's name is kept to 31 characters the same way. A model skin with a generic name (`skin`, `diffuse`)
gets its folder's name first (`box_skin.tga`). Texture coordinates follow the games' world-aligned mapping with the
slot's scale, rotation and offset: 8 texels per unit in Sauerbraten, 16 in Tesseract, 32 per cube in Cube and
AssaultCube. A missing image is assumed 256 pixels wide and high (reported, LC107). A wall's `.tga` has no alpha channel,
whatever the image has: the games do not see through an ordinary cube (many images keep their shine there), and Red
Faction would. A model skin keeps its alpha, so an image used on both is written twice.

**See-through textures** (`.ogz`). A texture on a cube with the alpha material gets a 32-bit copy named after the image
with `_a` (`glass_a.tga`), within 31 characters. Its alpha is `texalpha`'s first number (0.5 when not set), times the
opacity an image gives each pixel when the shader reads one:

| Shader | Opacity from |
|---|---|
| `alphaworld`, `glowalphaworld`, `pulseglowalphaworld`; Sauerbraten's `bumpalphaworld` and `bumpspecalphaworld` | The brightness of the `s` image; without one the `a` image (its alpha channel, else its brightness); else the image's own alpha. In Tesseract a slot with an `n` image does not use the `a` image here. |
| `bumpspecmapalphaworld`; in Tesseract every `bump...alphaworld` | The red of the `z` image; without one the `a` image (in Sauerbraten only when the slot has an `s` image); else the `n` image's alpha. |
| Any other | None: the same opacity everywhere. |

A virtual slot's own `texalpha` replaces its slot's; equal results share a copy. When it comes to opaque everywhere the
faces name the ordinary `.tga`, as they do for `texalpha 0 0` in Sauerbraten, which draws such a cube with the ordinary
ones. When it comes to nothing they get `sld_invisible01.tga` and stay solid. Not carried, and counted in the report
and the level information file: `texalpha`'s second number (the opacity from behind; Red Faction draws no face from
behind) and Tesseract's `texrefract`. A texture that also has an `.atx` has the copy as its frame.

**Material maps and scrolling** (`.ogz`). What a texture slot has besides its image goes into an `.atx` for Alpine
Faction 1.6.0 and later. Its shader (`setshader`) decides which images count: one the shader does not use is left out.
A virtual slot's own parameters, scroll and colour replace its slot's.

| `.atx` | From | |
|---|---|---|
| `[normal]` `texture` | The `n` image | Green is turned round: the games' normal maps have green down the image, Alpine Faction's up. |
| `[specular]` `texture` | The brightness of the `s` image; without one, the image's alpha | Only for a shader with a specular map; one that shines evenly gives a section without `texture`. An image of one value goes into `strength`. |
| `[specular]` `strength`, `gloss` | `specscale` and, in Tesseract, `gloss` | Approximate. Sauerbraten: the mean of `specscale` / 12 (its usual 6 gives 0.5), gloss 32. Tesseract: `specscale` (at most 2) × 0.35, 0.5 or 0.65 and gloss 20, 88 or 128 for its gloss 0, 1 or 2. |
| `[height]` `texture` | The red of the `z` image; without one, the normal map's alpha | White is the surface. Turned round for a negative `parallaxscale`. |
| `[height]` `scale` | `parallaxscale`, its first number | Approximate: the depth of black as a part of one repeat, at most 0.25. The second number (a shift outwards) is left out. |
| `[glow]` | The `g` image, `glowcolor`, `pulseglowcolor`, `pulseglowspeed` | Colours above full brightness go into `strength` (at most 8). |
| `[render]` `scroll_u`, `scroll_v` | `texscroll` | Repeats per second, turned and mirrored with the texture's rotation. |
| `[render]` `color` | `texcolor` | A colour brighter than white (Tesseract) is dimmed to it. |

The image commands `mix`, `mad`, `dup`, `grey`, `colorify`, `normal`, `offset`, `rotate` and `reorient` in a map's name
are run; others are left out and counted. Specular and height maps are written as 8-bit greyscale `.tga`. Environment
reflections and second images (`decalworld`, `pulseworld`) are not carried, nor are the normal map and shine of a
see-through texture, which Alpine Faction does not show on see-through faces. The `.atx` is named after the image with
`_fx` (`wall_fx.atx`), within 31 characters, and never shares its name with an image; slots that come to the same `.atx`
share one, and all share the images. A texture with none of these keeps naming its `.tga`.

**Side files.** When the group file is written, each texture and mesh is checked against the folder: a file of the
same name and content is used as it is, and a file of the same name with other content is never written over: the
new file takes the first free numbered name (`wall_2.tga`, `box_2.v3m`, within 31 characters), and the group file,
the meshes (a teleporter's `.vfx` too) and the `.atx` files name it. When the conversion writes an `.atx`, an image and an
`.atx` of one name count as a clash too, since the game would use the `.atx` for both. The report's lines name the
files as planned; the report window's list of written files has the names used.

**Level information file.** Beside the group file Cairn writes `<group file name>_info.txt` (UTF-8, CRLF): what the
map says about itself, for the level properties a group file cannot carry. Its first line, `Cairn level information
for <map file>`, marks it as Cairn's own: a later conversion replaces a file of that name that starts with it; any
other file of that name is never written over, and the text takes the first free name `<name>_info_2.txt`, ... The
name is not an asset name: no name prefix, no 31-character limit. Sections, in this order, one item per line as
`name = value (converted value)`, or `name: not set (the game's default ...)` for a well-known item the map does not
set:

| Section | Contents |
|---|---|
| Source | File, game, signature and version, world size (units or cubes, and metres), the scale used, the map point at the group file's origin and the formula from a map point to Red Faction's X, Y, Z. |
| Title | `maptitle` (`.ogz`) or the header title (`.cgz`); a line saying the engines store no author field; AssaultCube 1.3's licence and comment (map info), and whether an artist key is stored. |
| Sunlight | `.ogz`: `sunlight` (RGB 0-255; up to 255 is a grey level), `sunlightscale`, `sunlightyaw`, `sunlightpitch`, and the direction to the sun in the map's axes and in Red Faction's (the engines' (-sin yaw · cos pitch, cos yaw · cos pitch, sin pitch), mapped as the geometry: Red Faction (X, Y, Z) = map (y, z, x)), and the direction the light travels. `.cgz`: not stored; AssaultCube's `shadowyaw` from the configs (the direction models' drop shadows fall, not a light). |
| Ambient and sky light | `.ogz`: `ambient`, `skylight` (Tesseract also `ambientscale`, `skylightscale`). AssaultCube: the header's ambient (0: the game's default grey 10). Cube 1: not stored. |
| Fog | `fog` in units (or cubes) and metres at the scale used, `fogcolour` as RGB; for a `.cgz` from the configs the game runs (AssaultCube 1.3: the embedded config). |
| Sky | `skybox` (and a sky the map's config sets), and the cloud and spin variables where present (`.ogz`); `loadsky` from the configs (`.cgz`). |
| Water | `.ogz`: `watercolour` (water is a material, so no level). `.cgz`: the header's water level (in cubes and as a Red Faction height in metres), AssaultCube's header water colour (RGBA) and the configs' `watercolour`. |
| Other map variables / header values | Every other `.ogz` map variable in file order, as stored and not converted; for a `.cgz` the other header values (revision, flags, timestamp, vantage point, embedded configs, unread header extras). |
| Entities | The map's entities counted by kind. |
| See-through geometry | `.ogz`, when a face of a cube with the alpha material shows a texture: how many such cubes, how many textures on them are see-through, invisible or opaque, and what was left out. |
| Material maps and scrolling | `.ogz`, when a texture has any: how many textures name an `.atx`, how many have each kind of map, scrolling or a colour and how closely it is carried, and what was left out. |
| Conversion | Brushes (air, solid, detail) and the objects placed. |

Sauerbraten maps before version 29 store lighting values in their header instead of map variables; they are listed
as the variables the game makes of them (`lightprecision`, `ambient`, `skylight`, `watercolour` and the others).

**Objects.** Each entity becomes the object in this table, exactly (the Red Faction object does what the entity does)
or approximately (the nearest counterpart). The report counts both and lists every pickup and the item it became.

| Entity | Games | Red Faction | Match |
|---|---|---|---|
| `light` | all | Light, with the entity's colour (one brightness gives a white light); range = the radius at the map's scale. Sauerbraten radius 0 (infinite): the world's width, at least 100 m. Tesseract radius 0 (off) and a `.cgz` radius of 0 or less: left out. A `.cgz` light keeps its stored height inside its cube. Every light is a steady one as the editor places it (below). | approximate |
| `spotlight` | Sauerbraten, Tesseract | Makes the nearest light within 100 units a spot light pointing at it, its cone twice the entity's angle; without a light near enough, left out. | approximate |
| `playerstart` | all | Multiplayer respawn point (bots allowed). Sauerbraten and Tesseract team 1 blue, team 2 red; AssaultCube team 0 (CLA) red, team 1 (RVSF) blue; else both teams. | exact |
| `flag` | Sauerbraten, Tesseract, AssaultCube | `flag_blue` or `flag_red` (Sauerbraten and Tesseract team 1 blue, 2 red; AssaultCube 0 red, 1 blue); a flag of no team is left out. | exact |
| `jumppad` | Sauerbraten, Tesseract, Cube | Push region with the jump pad (0x40) and mass independent (0x01) flags: a sphere of 12 units (2.5 cubes in Cube) pushing along the launch direction. The strength is the launch speed rescaled so the jump reaches the same height under Red Faction's gravity; how Red Faction's strength relates to speed is not known. | approximate |
| `mapmodel` | all | Alpine static mesh (below). | approximate |
| `teleport` | Sauerbraten, Tesseract, Cube | Sphere trigger (any player, unlimited, resets after 0.5 s) of the game's touch distance (16 units; 4 cubes in Cube), centred 1 m above the teleport (in a `.cgz`, above the floor of its cube), linked to its destination's event; script name `Teleporter` and the tag. Its model (below) as a spinning `.vfx` on an Alpine mesh. Without a destination of its tag: left out. | approximate |
| `teledest` | Sauerbraten, Tesseract, Cube | `AF_Teleport_Player` event 1 m above the destination (in a `.cgz`, above the floor of its cube), facing the destination's yaw; reset velocity on unless an `.ogz` destination keeps the speed; script name `AF_Teleport_Player` and the tag. Only the first destination of a tag in the file is used, as in the game; the others, and destinations no teleport uses, are left out. | approximate |
| `shells` | Sauerbraten, Cube | `10gauge_ammo` (8) | approximate |
| `bullets` | Sauerbraten, Cube | `5.56mm_ammo` (42) | approximate |
| `rockets` | Sauerbraten, Cube | `rocket_launcher_ammo` (6) | approximate |
| `riflerounds` | Sauerbraten, Cube | `.50cal_ammo` (6) | approximate |
| `grenades` | Sauerbraten, AssaultCube | `grenades` (3) | approximate |
| `cartridges` | Sauerbraten | `12mm_ammo` (32) | approximate |
| `health` | Sauerbraten, Cube, AssaultCube | `Medical Kit` (25) | approximate |
| `healthboost` | Sauerbraten, Cube | `Multi Super Health` (10, respawn 60 s) | approximate |
| `greenarmour` | Sauerbraten, Cube | `Suit Repair` (25) | approximate |
| `yellowarmour` | Sauerbraten, Cube | `Multi Super Armor` (10, respawn 60 s) | approximate |
| `quaddamage` | Sauerbraten, Cube | `Multi Damage Amplifier` (30, respawn 90 s) | approximate |
| `clips`, `akimbo` | AssaultCube | `12mm_ammo` (32) | approximate |
| `ammo` | AssaultCube | `5.56mm_ammo` (42) | approximate |
| `helmet`, `armour` | AssaultCube | `Suit Repair` (25) | approximate |

**Lights** have the values Red Faction's editor gives a newly placed light, as its stock levels and group files hold
them for steady lights: flags shadow casting, enabled and initial state on (2; 1 is off, 3 and 4 alternate), not
dynamic, no fade; on intensity 1, on and off times 1 s without variation, off intensity 0; tube width 4, linear
dropoff, no intensity at the range's end; a point light's field of view and dropoff 15 degrees (a spot light: its cone,
no dropoff).

Item counts are in brackets; items respawn after 20 s unless given. Not converted, and listed in the report with the
reason: map sounds, particles, environment map probes, Tesseract's decals, monsters, single-player triggers and
checkpoints, capture bases, physics boxes, barrels, platforms and elevators, AssaultCube's ladders, clip boxes and
player clip boxes. In a `.cgz`, pickups and map models stand on the floor of
their cube (raised by their elevation), and then items (CTF flags included) and respawn points are raised a further
1 m (Red Faction metres, whatever the scale) so they clear the floor; lights, map models and jump pads are not
raised. Entities the game itself does not load are left out.

**Script names.** Every object gets the script name Red Faction's editor gives a new object of its kind: lights,
items, flags and push regions their class name (`Light`, `Medical Kit`, `flag_blue`, `Push Region`, as in the stock
levels), respawn points `Multiplayer Respawn Point`, Alpine static meshes `Mesh`. A teleporter's trigger and event carry
its tag: `Teleporter 2` and `AF_Teleport_Player 2`.

**Teleporters.** The games teleport a player whose feet come within the touch distance of the teleport and put the
feet at the first destination of its tag in the file. Red Faction's sphere trigger tests the player's origin, and
`AF_Teleport_Player` puts the origin at the event, so both stand 1 m above the games' points (a standing player's
origin is about 1 m above the feet; derived, not measured). The event's orientation is the destination's yaw, mapped
as respawn points are; with reset velocity off (an `.ogz` destination that keeps the speed) Alpine turns the whole
velocity with the player, where the games keep the speed along the ground. The teleport's model is the game's own
(`teleporter`; Tesseract `game/teleport`), the map model slot a positive model attribute names, or none for a
negative one (Cube always draws its own). The games draw it 1 unit above the teleport, turning about the upright axis
at 100 degrees a second, so it becomes a looping `.vfx` (one per model, named as meshes are): each mesh keyframed with a
rotation key every quarter turn (0, 4,320, 8,640, 12,960 and 17,280 ticks, no easing) over 54 frames, the effect's
end frame, where it wraps to the first key's pose. The effect's origin is on the turning axis at the middle of the
model's height; the mesh object is not turned and does not collide; the game's slight bob is left out. A model the
install lacks is reported; the trigger and event are placed anyway. The sound a teleport plays is not carried, nor, in
Sauerbraten and Tesseract, is a map script that decides whether a teleport works (its `can_teleport` hook); the report
says so (LC109). `AF_Teleport_Player` needs Alpine Faction 1.0.0+, the mesh objects 1.3.0+. With **Teleporters** off in
Objects to carry, neither triggers nor events are made; with **Map models** off, no teleporter models.

**Map models.** The model a map model slot names is found as the game finds it (Sauerbraten and Tesseract try `md2`,
`md3`, `md5`, `obj`, `smd`, `iqm`; AssaultCube `md2` then `md3`; Cube `md2`) and its config is run (skins, scale,
translation, yaw, pitch and roll offsets, the `mapmodel` animation, collision-only meshes, culling). `.md2`, `.md3` and
`.obj` models convert; `.iqm`, `.md5` and `.smd` models, slots that name no model and models the install lacks are
listed (LC109) and not placed. Each model is written once as a `.v3m` named after its last folders (within 31
characters); a size set per placement (Tesseract's size, AssaultCube 1.3's slot scale) is built into the mesh, one
`.v3m` per size named `<model>_s<percent>.v3m`. Each placement becomes an Alpine static mesh (Alpine Faction 1.3.0+) at
its position and turn, colliding as a whole mesh unless the game gives it no collision. The mesh's origin is the
middle of its bounding box, and the object is moved by that middle turned as it is turned, so the mesh shows where the
game shows it: Red Faction gives an object the room its origin is in and draws it only there, and maps often place a
model's origin on or just under a floor; a placement whose origin is still inside solid (a solid cube or square, or
below a `.cgz` floor) is named in an LC109 warning. A model shows one still frame (its `mapmodel` animation's first
frame, else frame 0); only its first part is converted; meshes the game marks double-sided get double-sided faces;
normals are computed from the faces (within 60 degrees). AssaultCube and Cube's per-placement texture override is not
used.

**Also not converted**, and in the report: materials (water, lava, glass, clip, no-clip, game clip, death, no
global illumination; the cubes keep their shape), a `.cgz`'s water level and tag clips (LC106), and the sky box (LC108
names it; set the level's sky in the editor).

### Level conversion report codes

Every conversion ends with a report: the files written, the counts, and each finding with its code, errors first.
**Copy report** copies it as text.

| Code | Meaning |
|---|---|
| LC001 | Faces left out by the face classes you unticked. |
| LC002, LC003 | Faces skipped: a corner names a vertex that does not exist, or fewer than three corners. |
| LC004 | Faces with no area kept. |
| LC005 | Polygons triangulated. |
| LC006 | Vertices split where position, UV or normal differ. |
| LC007 | Normals made from the smoothing groups. |
| LC010, LC011 | A texture was not found, or could not be read. |
| LC012, LC013 | Textures written as PNG, or names only. |
| LC014 | Faces without a texture. |
| LC020 | Scrolling textures (kept in extras or comments, or dropped). |
| LC021 | Lightmap coordinates written or dropped; lightmap images are not written. |
| LC022 | Face flags the format has no place for (kept in extras or comments, or dropped). |
| LC023, LC024 | Full-bright faces; alpha and hole faces (for an N-Gage level, the material blends mapped to them). |
| LC025 | Brush data (solid flags, life, state) kept in extras or comments, or dropped. |
| LC026 | Red Faction II vertex colours not written; Red Faction for N-Gage baked vertex lighting dropped. |
| LC030, LC031 | Objects written; objects not written. |
| LC032 | An orientation that is not a pure rotation (the vertices are moved instead). |
| LC033 | Lights written as glTF lights. |
| LC034 | Groups and moving groups. |
| LC040, LC041 | Static mesh: submeshes split at 7 textures; batches split at the size limits. |
| LC042 | A name longer than the format holds. |
| LC043, LC044 | Static mesh: a mesh check finding; the mesh could not be built. |
| LC050 | The format is not available. |
| LC051 | The chosen geometry does not exist in the source (a group file has no compiled geometry). |
| LC052 | Nothing to convert. |
| LC053 | The source was read with problems. |
| LC060 | Cairn's comment lines in OBJ. |
| LC070 | What the group file holds, and what had to change to fit its layout. |
| LC071 | A mesh that is not closed, or faces inward, became a detail brush (or stays solid, with a warning). |
| LC072 | Faces with no area or a repeated corner dropped. |
| LC073 | A brush with more triangles than the level build handles well. |
| LC074 | Faces with more than 16 corners split into triangles. |
| LC075 | Level data a group file has no place for. |
| LC076 | Texture names taken from material names or image files. |
| LC077 | Missing or repeated uids given new ones. |
| LC078 | A node's scale, shear or mirror applied to the vertices. |
| LC079 | Alpine Faction data moved to the first group, or lost. |
| LC080 | The output is too large for the format. |
| LC081 | Face flags or smoothing groups that had to be assumed. |
| LC082 | Lightmaps of level brushes not carried. |
| LC083 | Double-sided faces written twice, once each way. |
| LC090 | Red Faction II texture names translated or kept, and textures written beside the output. |
| LC091 | Red Faction II lights rescaled. |
| LC092 | Red Faction II coronas turned into lights or kept as Alpine coronas. |
| LC093 | Fill lights added. |
| LC094 | Red Faction II ambient light, fog and other settings to set by hand. |
| LC095 | Red Faction II brush flags (geoable, Red Faction II-only flags, invisible trigger brushes). |
| LC096 | Red Faction II objects (clutter, jump pads, class names, sections not converted). |
| LC097 | Red Faction II face flags and scroll periods. |
| LC100 | A Red Faction for N-Gage level: its scale, rooms and brushes, portal boxes that are not portals, and placed files that were not found. |
| LC101 | Red Faction for N-Gage objects: how they were mapped (classes, spawn points, triggers, the player start's position for a group file), doors and walls placed as geometry, and what has no counterpart. |
| LC102 | Red Faction for N-Gage textures copied beside the output, not copied, or not found. |
| LC103 | A Cube engine map: its game, signature and version, title, size in metres and scale (and whether it is the game's), for an `.ogz` the map point at the group file's origin, the brush counts (air, solid, detail; for a `.cgz` the sloped and flat heightfield squares), notes from reading it (versions without a sample map, old forms read approximately), the name of the level information file written beside the group file, and refusals (a map that cannot be read, a bad scale, detail level or name prefix). |
| LC104 | Cube engine geometry approximated: cubes merged at the detail level, air cubes split for one texture per side, convex and concave cubes as detail brushes, faces of detail brushes the map never shows textured invisible, air boxes cut so no side collects more than 16 corners, corner cubes cut on their diagonal, heightfield slopes, sides with two wall textures, trigger doors and `SEMISOLID` cubes built solid, corner blocks the games draw no floor for and open cubes in the grid's border left solid, brushes placed at the origin. |
| LC105 | The brush count: above 5,000 (a provisional figure) a warning naming the detail level that would fit (none for a `.cgz`); above 250,000 an error, and nothing is written. |
| LC106 | Cube engine materials: the cubes with the alpha material made into see-through detail brushes; those not converted (water, lava, glass, clip and the rest, counted in cubes), a `.cgz`'s water level and tag clips. |
| LC107 | Cube engine textures: the configs read (a `.cgz`'s embedded one too), not found, and the commands skipped; names found, copied, missing (256 pixels assumed) or unreadable, and textures named by index when there is no install; the see-through textures carried, invisible or opaque, and what of them is not carried; the material maps and scrolling carried in `.atx` files, not carried, and missing; the name prefix and how many files written beside the group file carry it; the texture, skin and mesh names cut to 31 characters or numbered (old → new, the first 8 and how many more). |
| LC108 | The Cube engine sky: the map's skybox (not converted) and the number of faces where the map shows the sky, textured `sld_invisible01.tga`. |
| LC109 | Cube engine objects: what each entity became, exactly or approximately; pickups and their items; light, spot light and jump pad notes; teleporters placed (triggers, events, velocity, the Alpine version they need) and what of them is not carried (sounds, map scripts), teleports without a destination, destinations unused, tags with several destinations, teleporter objects whose origin is inside solid, teleporter models placed (the looping effects) or not placed by reason; map models placed, the meshes written, their sizes, still frames, skins and collision, placements whose origin is inside solid, and those not converted by reason; entities not converted and those the object filter left out. |

### Levels and groups settings

**Tools › Settings… › Levels & groups**:

| Setting | What it does |
|---|---|
| **Ask before building a preview of more than this many triangles** | 300,000 at first. |
| **Lighting** | How the preview lights faces at first: **Full bright**, **Level ambient light**, **Shaded**. |
| **Draw both sides of each face** | Off at first. |
| **Edges** | Whether the preview draws the faces' edges at first: **Faces**, **Faces and edges**, **Edges only**. |
| **Show the statistics** | Off at first. |
| **Where the files go** | **Into the packfile, as new entries (one undo step)**, **Next to the source file (or its packfile)**, **Into a folder** with **Browse…**. A level opened from a packfile, or a batch from a packfile's list, goes into the packfile; other levels fall back to the next choice. |

The Convert window remembers its other choices (format, geometry, faces, objects, format options, Red Faction II
options, Red Faction for N-Gage options, the Cube engine options with a scale for each game and whether the name prefix
was cleared, and the brush kind and LOD for meshes).

## Command-line reference

Walk-through: [Command line (cairn-cli)](USAGE.md#command-line-cairn-cli). `cairn-cli help <command>` lists every
argument; `cairn-cli help --json` gives all commands and arguments as data.

### Command-line exit codes

| Exit code | Meaning |
|---|---|
| 0 | Success. `check` also ends with 0 when it finds problems, unless `--fail-on` is given, and for a format Cairn knows but has no checks for. |
| 1 | The command ran and failed: a result with errors was refused, a file cannot be converted or is of no known format, a filter matches nothing, `resolve` found no file, or an entry was not extracted. |
| 2 | A wrong command line: an unknown command, option, target or rule code, or a value that does not fit. |
| 4 | A file could not be read or written: it does not exist, exists already, has changed since its SHA-256 was taken, was changed without `--if-hash`, or is in the game's folder. Also when the game folder is needed and not known: `resolve` finds nothing without one, and `--mod` needs one that has the mod. A file or folder given with `--settings`, `--game-dir`, `--search` or `--install` that does not exist ends every command so, before any file is looked at. |
| 5 | `check --fail-on` found a problem at or above that severity. |

A batch of `convert` ends with 0 when no file failed, 4 when every failure was a file error, else 1. Skipped files do
not count as failed.

### Command-line output

- **Text** goes to standard output and errors to standard error. **With `--json`** standard output holds one JSON object
  and nothing else, also for an error: `{"error":{"exitCode":4,"message":"…"}}`. A refused `write`, `fix`, `convert` or
  `pack` can have more fields beside `error`, such as the errors a new text would add (`added`) or the names that clash
  (`clashes`).
- **JSON is plain ASCII** (other characters as `\u2014`), paths use `/`, and numbers and dates look the same on every
  computer.
- **The output budget.** `--max-chars` (24,000 unless given, from 1,000 to 10,000,000) limits the output. Only lists are
  cut, at their end, so the JSON stays valid; `notes` go before `findings`, and problems are sorted worst first, so the
  least important go first. A cut
  result has `truncated: true`, `cut` (what was kept, such as `findings: 2 of 34 kept`) and `hint` (which argument
  narrows it); a cut `list` also has `next` (the `--offset` to go on with). `total` and `counts` also cover what was cut.
- **`check`**: `path`, `sha256` (of a single file), `files`, `counts`, `total`, `findings`, `notes` (what could not be
  checked) and `notChecked` (files without rules). `counts` covers all problems that match `--codes`; `--min-severity`
  only shortens the list.
- **`write` and `fix`**: `changed`, `created`, `dryRun`, `sha256` (of the file on disk now, for the next `--if-hash`),
  `sha256Before`, `backup`, `before` and `after` (counts), `added` and `removed` (problems), `notes` (as in `check`),
  for text `diff`, `encoding` and `newLine`; `fix` also `applied` and `notApplied`.
- **`resolve`**: `found`, `game` and `cairn` (the copy each uses), `same`, `copies` (each with `usedByGame`, and `why` when
  the game does not use it), `notes`, `gameLoadOrder`, `cairnSearchOrder`, and for a level's file `level` with `hidden`.
  `found`, `same`, `usedByGame` and `hidden` are `true`, `false`, or the text `"unknown"` when no game folder is known.
- **`convert` and `extract`**: `files` (each `path`, `bytes`, `replaces`), `findings`, `total`, `bytes`. A batch has
  `results` instead, each with a `status`: `converted`, `skipped`, `failed` or `notWritten`, and a `reason`.
  `resultErrors` counts the findings that are errors in the file `convert` made; it is left out when there are none, and
  does not change the exit code.
- **`rules`**: `rules`, each with `code`, `formats` (every format that reports it, by the `id` that `info` gives),
  `severity`, `title` and `help`.
- **`info`**: `formats` has one row for the extensions of a format that allow the same (`can`), so an `id` can come twice.
- **`pack`**: `entries`, `added`, `replaced`, `removed`, `kept`, `leftOut`, `findings`, `sha256`, `backup`.

### Findings and their ids

A problem has the same shape for every format. What does not apply is left out.

```json
{
  "id": "ATX005@broken_example.atx:16:10",
  "code": "ATX005",
  "severity": "error",
  "message": "\"888_rgba\" is not a pixel format the game knows, so it will refuse to load this texture. Did you mean \"888_rgb\"?",
  "help": "Valid formats are: 565, 565_rgb, …",
  "file": "broken_example.atx",
  "location": { "line": 16, "column": 10 },
  "fixes": [ { "id": "ATX005@broken_example.atx:16:10/0", "title": "Replace with \"888_rgb\"" } ]
}
```

- **`severity`** is `error`, `warning` or `info`.
- **`location`** depends on the format: `line` and `column` for text, `bone`, `track` and `key` for clips, `node` for
  meshes, `section`, `material` and `face` for effects, `glyph` for fonts, `entry` for packfiles.
- **`archive`** is the packfile that holds the file, when there is one.
- **`manual`** lists what a person has to do, such as `Locate the missing file: rock02.tga`.
- **`id`** is the code, the file's name and the place; a second problem of the same kind at the same place ends in `#2`.
  When a folder is checked, the path below it stands in place of the name: `ATX005@atx/broken_example.atx:16:10`. `fix`
  takes both forms.
- **A repair's id** is the problem's id with `/0`, `/1` and so on. `fix --fix` takes it, or the problem's own id when it
  has one repair.
- Ids belong to the file as it was checked. After any change, check again.
- When `convert` makes a mesh from glTF or OBJ, the problems of that mesh carry the new file's name, so `fix` on the new
  file takes their ids. What `convert` says about the conversion itself names the source.

### Line edits for write

`write --edits` takes a JSON array:

```json
[ { "start": 12, "count": 2, "lines": ["first new line", "second new line", "third"] } ]
```

- The `count` lines from line `start` become `lines`, of any number. `count: 0` puts them in before `start`; one past the
  last line adds at the end. Without `lines`, the old lines are deleted.
- Every number is a line as `read` shows it, before any of the edits. Edits may not overlap.
- Lines that stay keep their own line ending; new ones get the file's usual one.

### How convert and extract name files

- `--out` is a folder, made when it does not exist. For a conversion that makes one file it may also be that file's
  path, with the target's extension. A conversion that makes several files, such as glTF, needs a folder.
- A batch writes everything into one folder. When two sources would make a file of the same name, the better source is
  used (a `.wav` before an `.ogg`) or else the first, and the other is skipped with the reason. Levels and Red Faction II
  effects get a free name instead, such as `a (2).obj`.
- **Cube engine maps:** textures and models that are there already with the same content are not written again
  (`"reused": true`), one with other content is never replaced and the new file gets a numbered name, and the level
  information file of an earlier conversion is replaced. `--overwrite` concerns the group file only.
- `extract` uses only the entry's name. A name that is a path or a device name is refused (CLI020). Of several entries with
  one name, the one the game uses is written (CLI021).
- For option values, `--options` takes a JSON object; `conversions <file>` lists the names, choices, ranges and defaults.

### What pack refuses

| Case | Result |
|---|---|
| `--out` is a kind of archive Cairn only reads (`.cache`, `.toc_group`, `.packfile`, `.cfl`, `.peg`) | Exit code 1 |
| `--out` has another extension than `.vpp`; neither `--base` nor `--add` is given; `--remove` without `--base` | Exit code 2 |
| `--remove` names an entry the base does not have | Exit code 4 |
| `--base` is an archive that is only read | Exit code 1; `extract` its files and `--add` them |
| The result holds PlayStation 2 or Red Faction II files (`.peg`, `.rfm`, `.rfc`, `.vse`, `.vmu`) | Exit code 1 |
| Two files of one name | Exit code 1, unless `--clash` is `replace` (the last one given) or `keep` (the first) |
| Any error of the [packfile problem codes](#packfile-problem-codes) | Exit code 1 |

Warnings, such as a type the game does not load, are reported and do not stop it. When the base holds a name several
times, `--clash replace` replaces the last copy, the one the game uses, and `--remove` takes out every copy.

### Text encodings of tables and ATX

`read` and `inspect` name the encoding and the line endings; `write` and `fix` keep both. Text with characters the
encoding cannot hold is refused.

**Tables (`.tbl`)** are decoded the same way on every computer:

1. a file with a UTF-8 byte-order mark is UTF-8 (the game stops at the mark: TBL010);
2. one with nothing but ASCII characters counts as ANSI (Windows-1252);
3. one that is valid UTF-8 is UTF-8;
4. any other is ANSI (Windows-1252), or Latin-1 when it has bytes that Windows-1252 leaves undefined.

**Animated textures (`.atx`)** are UTF-8 for the game. A file with a byte-order mark (UTF-8, UTF-16, UTF-32) is read by
it, else as UTF-8. A file that is not valid UTF-8 is read in the code page `--codepage` names, or without it that of the
computer's regional settings, as in the app; `check` then has a note, since a wrong guess shows wrong letters. The app
saves such a file as UTF-8, `cairn-cli` keeps its encoding.

### Command-line problem codes

Beside the codes of each format, `cairn-cli` reports these. `cairn-cli rules <code>` explains any code.

| Code | Kind | Problem | What to do |
|---|---|---|---|
| CLI001 | Error | The file cannot be read as its format. | It is damaged, cut short, or not what its name says; the message gives the reason. |
| CLI002 | Error | The file could not be opened. | It is missing, in use, or may not be read. |
| CLI003 | Error | The check failed: a defect in Cairn, not in the file. | Report it with the file. |
| CLI010 | Info | A note about a conversion: how the result was made. | Nothing. |
| CLI011 | Warning | A conversion changed something. | Another option or target may keep it. |
| CLI012 | Warning | A conversion left something out. | The message says what, and why. |
| CLI013 | Error | A conversion could not be done. | The message gives the reason; another option or target may do. |
| CLI020 | Error | An entry was not extracted because of its name. | Rename the entry in the packfile first. |
| CLI021 | Warning | Several entries have one name; only the copy that is used was taken. | Remove or rename the others. |
| CLI022 | Error | An entry could not be read. | The packfile is damaged, or a file it lists is missing. |
| IMG001 | Warning | A side of a `.tga`, `.vbm` or `.pcx` is not a power of two. | Resize it when it is a texture of a level or mesh; images of the interface can be any size. |
| IMG002 | Warning | A texture of a `.peg` cannot be decoded. | The pack's other textures are not affected. |
| MED001 | Warning | The content is not of the type the name says. | Give the file the extension of its content, or convert it. |
| MED002 | Info | A part of the file was not checked. | Nothing: it is a limit of Cairn, not a fault of the file. |
| LVL001 | Info | Cairn has no checks for levels and group files. | Run `glacier-cli lint` on the level. |
| LVL002 | Info | A level of another game: read and converted only. | Nothing. |
