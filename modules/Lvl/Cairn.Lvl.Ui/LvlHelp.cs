using System.Windows;
using System.Windows.Documents;

namespace Cairn.Lvl.Ui;

/// <summary>The help topic of the levels and groups module.</summary>
internal static class LvlHelp
{
    public static FlowDocument Build()
    {
        var doc = new FlowDocument { PagePadding = new Thickness(16), FontFamily = new System.Windows.Media.FontFamily("Segoe UI"), FontSize = 13 };
        doc.SetResourceReference(FlowDocument.ForegroundProperty, "App.Text");
        doc.SetResourceReference(FlowDocument.BackgroundProperty, "App.PaneBackground");
        void Heading(string text) => doc.Blocks.Add(new Paragraph(new Run(text)) { FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        void Para(string text) => doc.Blocks.Add(new Paragraph(new Run(text)) { Margin = new Thickness(0, 0, 0, 6) });
        doc.Blocks.Add(new Paragraph(new Run("Levels and groups")) { FontSize = 20, FontWeight = FontWeights.SemiBold });
        Para("The Levels & groups module opens Red Faction levels (.rfl: Red Faction, Alpine Faction and Red Faction II; and Red " +
             "Faction for N-Gage's .xff levels) and the " +
             "level editor's group files (.rfg) in read-only tabs. A tab lists the file's facts on the left and shows its geometry in 3D " +
             "on the right. Cairn never changes a level or a group file: Save is off, and File > Convert to… (or Level > Convert…, " +
             "Ctrl+Shift+E) makes other files from it. Alpine Faction's level editor is the tool for editing levels.");
        Heading("Facts");
        Para("For a level: its name, author, format version and the game it loads in, the level's properties (ambient light, fog, " +
             "geomod), statistics and object classes, Alpine Faction's settings, every file the level refers to with where it is " +
             "found (beside the level, in the game data, or missing), the preload lists, the brushes, movers and groups, and how each " +
             "section of the file was read. For a group file: its groups with their brushes, objects and movement, the objects by " +
             "type, and the textures with where each is found. Anything that did not read cleanly is listed and flagged. A Red Faction " +
             "II level gets the same facts, with its sun, hardlight and lightmap multiplier among the properties and its textures " +
             "found in its .peg packs; files it names that Cairn cannot look up are listed without a location, never as missing.");
        Heading("The 3D preview");
        Para("Compiled shows the geometry the game draws (the rooms and the movers); Brushes shows the editor's brushes. Group files " +
             "only have brushes. Faces chooses which face classes are drawn: ordinary faces, portal, detail, sky, invisible, holes, " +
             "liquid surface, alpha, full bright and scrolling. Portal and invisible faces start hidden because the game does not draw " +
             "them. Liquid surfaces are drawn see-through. The game draws the front of each face only, so a room seen from outside " +
             "shows its inside; Faces > Both sides of each face draws the backs too.");
        Para("Lighting: Full bright draws every face at its texture's colours; Level ambient light draws them at the level's ambient " +
             "colour; Shaded adds a light from the camera's side to show the shapes. Lightmaps are not drawn. Textures are found " +
             "beside the file first (the rest of its packfile for a level opened from one), then in the game data; a face whose " +
             "texture is missing is drawn in a flat colour, and the toolbar counts the missing textures.");
        Para("View: Faces and edges draws each face's outline over the faces (nearer faces hide the edges behind them); Edges only " +
             "draws the outlines alone, as a wireframe. Statistics shows the counts in a corner: faces, triangles, vertices, edges, " +
             "rooms or brushes, movers, textures and objects.");
        Para("A Red Faction II level's textures come from the .peg texture packs beside it (in its folder or its packfile), then " +
             "from the shared packs of the Red Faction II install it belongs to, when Cairn can tell which one that is.");
        Para("Objects chooses the object markers: lights, the player start and respawn points, and items at first; entities, clutter, " +
             "triggers and events, and the other objects (sounds, emitters, regions, nav points, cameras, Alpine meshes) on request. " +
             "Walls hide the markers behind them. Click a face to see what it belongs to (room, brush or mover, with its uid), its " +
             "texture, classes, flags, smoothing groups and scroll speed; click a marker to see the object. Esc clears the selection. " +
             "The preview in a packfile's list starts without markers.");
        Para("Camera: drag with the left button to orbit, the middle button (or Shift and the left button) to pan, and the wheel to " +
             "zoom. F frames the whole level, Home resets the view, and 1, 3 and 7 look from the front, side and top. Fly (V) turns " +
             "on the fly camera: drag with either button to look around, W A S D to move, Q and E to go down and up, Shift to go " +
             "faster and Ctrl slower; the wheel steps forward and back. Tools › Settings… › General › 3D viewport mouse inverts " +
             "the orbit and the fly-mode mouse look along either axis.");
        Para("A level with more triangles than the preview's limit (300,000 at first) asks before it is built: building a very large " +
             "level takes longer and uses more memory.");
        Heading("Converting");
        Para("A level or group file converts to glTF (.gltf with a .bin, or one .glb), Wavefront OBJ (.obj with a .mtl) or a static " +
             "mesh (.v3m). The Convert window chooses the geometry (compiled or brushes), the face classes to include (portal and " +
             "invisible faces are left out at first), the objects to carry (glTF), whether textures are written as PNG files (inside " +
             "a .glb), and each format's own options: glTF keeps each brush's position and rotation on its node or moves the vertices " +
             "into world space and can write the lightmap coordinates; OBJ can write triangles and Cairn's comment lines (face and " +
             "brush flags that Cairn reads back and other tools ignore); a static mesh has one submesh per brush, room or mover, or " +
             "one for the whole level. The output goes into the packfile the file came from (as new entries, one undo step in the " +
             "packfile's tab), next to the source, or into a folder. A name that is taken gets a free name unless Replace is ticked; " +
             "Cairn asks before replacing anything. Texture images are named after the textures, so an image of the same name beside " +
             "the output is written over.");
        Para("A level also converts to an editor group file (.rfg) for Alpine Faction's level editor: its brushes with their flags, " +
             "textures and scrolling, its groups and moving groups, and the objects chosen. The level's own settings, its player " +
             "start and its compiled geometry have no place in a group file; the report lists what was left out.");
        Para("Red Faction II levels add their own choices: texture names translated to Red Faction's (the default) or kept, with " +
             "the Red Faction II textures written beside a static mesh or group file; and, folded below, how its lights and coronas " +
             "become Red Faction lights, whether its clutter becomes Alpine meshes, the jump pad strength and what happens to its " +
             "special brushes. The defaults are REDUX's; Defaults puts them back.");
        Para("Meshes (.v3m, .v3c), glTF (.gltf, .glb) and OBJ files convert to group files too: File > Convert to… on a mesh tab, " +
             "Convert to on such a packfile entry, or File > Import > Group file from glTF, OBJ or mesh… for a file on disk (the group " +
             "file then opens in a tab). Each mesh node, OBJ object or submesh becomes a brush. A closed mesh whose faces point " +
             "outward becomes a solid brush and anything else a detail brush, unless the window says always solid or always detail; " +
             "brushes Cairn wrote to glTF or OBJ keep their own flags. For a mesh, the level of detail can be chosen.");
        Para("After a conversion the report lists the files written, the counts, and what was approximated, dropped or split, and " +
             "any engine limit the output breaks (for example a static mesh's texture limit), each with a code. In a packfile, " +
             "select levels and group files and use Convert levels... to convert them all with the same options.");
        Heading("Red Faction for N-Gage levels");
        Para("Red Faction for N-Gage's levels are .xff scenes in its redfaction.cfl archive. Open the archive with File > Open and " +
             "use Open in Cairn on a level_*.xff, so that the doors, walls and scripts it places and its textures are found in " +
             "the archive (a loose .xff needs them beside it). Cairn tells a level from a model by its content; models and " +
             "characters open in the Meshes module. The compiled geometry is the level's meshes, one room per area. The brushes " +
             "are made as Red Faction's rooms are: RED's world starts solid and air brushes cut its rooms, so each area's own " +
             "walls, floors and ceilings become one air brush, joined where their corners meet; each doorway becomes a short " +
             "tunnel into the next room, so neighbouring rooms overlap, and any other hole a short recess. A tunnel's sides " +
             "carry on the walls beside them, and only a doorway's far end is invisible. Props, " +
             "decals, see-through parts and placed doors and walls are detail brushes. An area with only props has no air brush " +
             "of its own. The facts list the rooms, brushes, the files placed as geometry, the objects by class, what is " +
             "not converted, the script triggers and the textures.");
        Para("A level converts to glTF, OBJ, a static mesh or a group file. The Convert window's Red Faction for N-Gage section " +
             "sets the Red Faction metres per N-Gage unit (2.35 by default, measured from the game's sizes, from 0.01 to 100 as " +
             "in the Meshes module; Default scale puts it back) and whether the textures are copied beside a .v3m or .rfg. A " +
             ".v3m or .rfg names each .pcx texture as .tga, as Red Faction's editor and levels take .tga, and the copy is " +
             "written as that .tga. Some 16-bit .tga textures declare an alpha bit that no pixel sets; the N-Gage game " +
             "draws them opaque, and so does Cairn, in the tab, the preview, the copies (written with no alpha in their header, " +
             "the pixels the same) and the glTF and OBJ images. The archive is read only, so conversions go next to it or into " +
             "a folder.");
        Para("What becomes what (report codes LC100 to LC102): enemies, items, ammunition, weapons, the exploding barrel " +
             "(Oil Drum), the ATV and the sub follow a table of N-Gage files to Red Faction classes; the player start comes " +
             "from player.xff, and deathmatch spawns become multiplayer respawn points. An enemy spawn point becomes an entity " +
             "hidden at the start, and the enemy-group volume named after it a trigger linked to an UnHide event, so the enemy " +
             "appears when the player walks in, as in the N-Gage game; enemies placed in the level are there from the start. " +
             "Script volumes and the level end become triggers: link them to events yourself (Red Faction cannot run the N-Gage " +
             "scripts; link the level end to a Load_Level event). Doors, buttons and walls are static geometry, because their " +
             "files hold no animation. The levels are lit by baked vertex colours, which are dropped, and no lights are made: " +
             "add lights and build the lighting in the editor (the report counts the flare sprites that mark the lamps). " +
             "What has no counterpart (some enemies, death and damage volumes, sprites, particle emitters, lights) is listed " +
             "in the report.");
        Heading("Cube engine maps");
        Para("Maps of the Cube engine games convert to group files: Cube and AssaultCube (.cgz), Cube 2: Sauerbraten and " +
             "Tesseract (.ogz). Use File > Import > Group file from Cube engine map… and pick the map inside its game's install: " +
             "its textures and texture settings are found there. Maps do not open in tabs and have no preview; the group file " +
             "opens in a tab once it is written to a folder.");
        Para("The map's world becomes solid rock carved by air brushes, as Red Faction's levels are built: open space becomes " +
             "air brushes, merged into larger pieces where each side keeps one texture. Faces where the map shows the sky " +
             "(in a Sauerbraten or Tesseract map also the edge of the world) are ordinary faces with Red Faction's invisible " +
             "texture, sld_invisible01.tga, and no show-sky flag; that texture is the game's own, so it is not copied.");
        Para("In a Sauerbraten or Tesseract map, the deformed cubes become detail brushes inside the air carved for them, " +
             "because RED's build leaves holes around sloped solid brushes. Detail brushes are drawn and collided with, but " +
             "never seal a room. Their faces nobody can see (against solid or the next cube's face) get the invisible " +
             "texture, so RED spends no lightmap on them. An air box is cut in two where a side could gather more corners " +
             "than RED keeps in one face (16), and the group file is centred on the map's geometry, because RED's build also " +
             "leaves holes more than 1,024 m from the origin; the report names the map point at the origin.");
        Para("See-through cubes of such a map (its alpha material: glass, grilles, waterfalls) become detail brushes of their " +
             "own, with the walls behind them in place. Their faces name a copy of the texture with _a added, whose alpha " +
             "channel is how opaque the game draws it. Keep these brushes detail: RED draws a see-through texture on any " +
             "other brush opaque. Every other wall texture is written without an alpha channel. How opaque a face is from " +
             "behind and Tesseract's refraction are not carried; the report counts them.");
        Para("In a Cube or AssaultCube map, corner cubes join the air beside them (air brushes of up to eight sides, a " +
             "straight diagonal wall usually one face), and each flat patch of a slope, such as a ramp, is one solid brush. " +
             "Cube's trigger doors are built closed.");
        Para("The Convert window's Cube engine section sets the Red Faction metres per map unit (per cube for Cube and " +
             "AssaultCube; each game has its own default: Sauerbraten 0.125, from the game's own 8 units to a metre, " +
             "Tesseract 0.09375, AssaultCube 0.375 and Cube 0.4375, derived from the player's size; Default scale puts it " +
             "back), for a Sauerbraten or Tesseract map the smallest cube kept (1 keeps every cube; 2 to 16 merge smaller cubes " +
             "into larger ones, for fewer brushes and blockier shapes), whether the textures are copied beside the group file " +
             "as .tga (on at first), for a Sauerbraten or Tesseract map the material maps and scrolling (below), the name " +
             "prefix (below), and the objects to carry: lights, items and flags, spawn " +
             "points, jump pads, teleporters and map models. The scale is remembered for each game. A large map at full " +
             "detail takes up to half a minute; Cancel stops it.");
        Para("Material maps and scrolling (on at first): a texture that has more than an image gets an .atx beside the group " +
             "file, named after the image with _fx, and its faces name that. It holds the normal, specular, height and glow " +
             "maps the texture's shader uses, the glow's colour and pulse, the scrolling and the texture's colour, which Alpine " +
             "Faction 1.6.0 and later shows. Shine and relief are approximate: to change them, open the .atx and edit strength " +
             "under [specular] or scale under [height]. Environment reflections are not carried. The text file beside the " +
             "group file counts what was carried and left out.");
        Para("Lights keep their colour and take their radius as range, and are steady lights as the editor places them " +
             "(initially on, shadow casting, not dynamic); player starts become multiplayer respawn points by team; flags " +
             "become capture-the-flag flags; pickups become the nearest Red Faction items; jump pads become push regions " +
             "with the jump pad and mass independent flags (their strength is an estimate). Map models (.md2, .md3 and " +
             ".obj) become Alpine static meshes (Alpine Faction 1.3.0+), each model written once beside the group file as a " +
             ".v3m with its skins as .tga; they show one still frame. Each mesh's origin is the middle of the model, so a " +
             "model placed on or under a floor still draws in game (the game draws an object only when its origin is inside a " +
             "room); the report names any whose origin is still in solid. In a " +
             "Cube or AssaultCube map, items, flags and respawn points stand 1 m above the floor so they clear it. Every " +
             "object gets the script name the editor gives a new one: its class name (Light, Medical Kit, Push Region), " +
             "Multiplayer Respawn Point for respawn points and Mesh for static meshes.");
        Para("Teleporters (Sauerbraten, Tesseract and Cube): each teleport becomes a sphere trigger for any player, as far-" +
             "reaching as the game's teleport, linked to an Alpine AF_Teleport_Player event at its destination that puts the " +
             "player there standing, facing the destination's way; both are named with the teleport's tag (Teleporter 2, " +
             "AF_Teleport_Player 2), and they stand 1 m above the game's points because Red Faction tests and places the " +
             "player's middle, not the feet. A tag with several destinations sends to the first in the file, as in the game; " +
             "teleports and destinations without a partner are listed in the report. With Map models on, the teleport's model " +
             "becomes a looping .vfx on an Alpine mesh object, turning at the game's 100 degrees a second (without the game's " +
             "slight bob). The sound a teleport plays and map scripts that decide whether it works are not carried. The event " +
             "needs Alpine Faction 1.0.0+, the mesh object 1.3.0+.");
        Para("The Name prefix (at first the map's first four letters or digits and _, e.g. anot_ for another_way.ogz) goes " +
             "before the name of every texture, skin and mesh the conversion writes and every reference to them, so they do " +
             "not clash with another installed map's files: the game finds files by name in all packfiles. Stock Red Faction " +
             "textures keep their names. Up to 8 letters, digits, _ or -; clear it for none (a cleared prefix stays off for " +
             "the next map). Every name is kept to 31 characters with its extension, as the game does not find a longer " +
             "texture name: a long name is shortened after the prefix, and the report lists the names shortened.");
        Para("A texture or mesh is never written over a file of the same name with other content: the new one takes a " +
             "numbered name (wall_2.tga), and the group file uses it. Convert each map into its own folder to keep its files " +
             "together.");
        Para("A group file cannot carry level properties, so a text file named after it (another_way_info.txt beside " +
             "another_way.rfg) lists what the map says about itself, to read while filling in the level properties in the " +
             "editor: the source, scale and the map point at the origin, the title, sunlight (colour, and the direction in " +
             "Red Faction's axes), ambient and sky light, fog in units and metres, the sky, water, every other map variable " +
             "as stored, the entities by kind and what the conversion made. Items the map does not set say \"not set\" with " +
             "the game's default. A later conversion replaces Cairn's own file; any other file of that name is left alone.");
        Para("The report (codes LC103 to LC109) lists the brush counts, what was merged, the textures found and copied, and " +
             "how each object converted. Above 5,000 brushes (a provisional figure) it warns, and for a Sauerbraten or " +
             "Tesseract map names the smallest-cube value that would bring it under. Not converted: sounds, particles, water, " +
             "lava, glass and clip volumes (counted in the report), .iqm, .md5 and .smd models, and the sky box (set the level's sky in the editor).");
        Heading("Where levels load from");
        Para("Red Faction and Alpine Faction load levels from packfiles (.vpp). A converted or extracted file on disk is for other " +
             "tools; to play a level, it has to be in a packfile the game loads.");
        return doc;
    }
}
