# Formats, limits and conversions

## What the game loads from a packfile

| Kind | Types |
|---|---|
| Textures | `.tga`, `.vbm`, `.dds`, `.png`, `.jpg`, `.pcx`, `.atx` |
| Sounds | `.wav`, `.ogg` (lower case) |
| Meshes | `.v3m` (static), `.v3c` (character) |
| Animations, effects, fonts | `.rfa`, `.vfx`, `.vf` |
| Tables, levels | `.tbl`, `.rfl` |

Tables name some of them by older types: `.mvf` means the `.rfa`, `.v3d` and `.vcm` mean the `.v3m` or `.v3c`. Leave those
names as they are.

It does not load `.gltf`, `.obj`, `.rfg`, `.psd`, `.txt`, `.aif`, `.mp3`, `.xm`, nor any file of Red Faction II, the PlayStation 2
version or N-Gage. `check` marks them (VPP009).

## Limits

| What | Limit |
|---|---|
| Texture, sound and font names | 31 characters with the extension |
| Any entry's name | 59 characters, no `\` or `/`, Western European letters (use plain ASCII) |
| The packfile's file name | 31 characters with `.vpp` |
| The packfile's full path | 127 characters |
| A packfile | every entry starts within the first 2 GB; one file at most 1.5 GB |
| An animation's name | no dots before `.rfa`: the game cuts the name at the first one |
| Texture sides on levels and meshes | powers of two |
| A mesh | 3 levels of detail, 7 textures in each |
| A character mesh | 50 bones, 4 bones for each vertex, one submesh (the game keeps only the last) |

## What converts to what

`cairn-cli conversions <file>` is the authority; it also lists the options. Targets are written without the dot.

| From | `--to` |
|---|---|
| `.tga` `.png` `.jpg` `.pcx` | `dds` |
| `.vbm` | `atx` (with its frames), `tga`, `png` |
| `.vf` | `png` (with a `.json`) |
| `.wav` `.ogg` `.aif` `.xm` `.vse` `.vmu` | `wav`, `ogg` (not to the type it is) |
| `.v3m` `.v3c` | `gltf`, `glb`, `obj`, `rfg`, `vfx` |
| `.obj` | `v3m`, `v3c`, `gltf`, `glb`, `rfg` |
| `.gltf` `.glb` | `v3m`, `v3c`, `rfa`, `obj`, `vfx`, `rfg` |
| `.rfa` | `gltf`, `glb` (needs its character mesh: `--search` its folder) |
| `.vfx` | `gltf`, `glb` |
| `.v3d` `.vcm` `.rfm` `.rfc` | `v3m` or `v3c`, `gltf`, `glb` |
| Red Faction II `.rfa` | `rfa`, `gltf`, `glb` |
| Red Faction II `.rfe` | `vfx` |
| `.peg` | `tga` (animations also `.atx`) |
| `.rfl` | `gltf`, `glb`, `obj`, `v3m`, `rfg` |
| `.rfg` | `gltf`, `glb`, `obj`, `v3m` |
| N-Gage `.xff` | models `v3m`, characters `v3c`, levels `rfg` and `v3m`; `gltf`, `glb`, `obj` |
| `.ogz` `.cgz` (Cube engine maps) | `rfg` (`--install <the game's folder>` when the map lies elsewhere); from an `.ogz` also `.atx` with the textures' material maps, scrolling or tint, for Alpine Faction 1.6.0 (on by default; off: `--options '{"materialMaps":false}'`), and see-through cubes as detail brushes (keep them detail) with `_a.tga` textures |

Archives of other games are sources as they are; nothing has to be extracted first:

```
cairn-cli list <archive> --filter "*.rfc"
cairn-cli convert <archive> --entry burke.rfc --to v3c --out out
cairn-cli convert <archive> --filter "*.rfm" --to v3m --out out --keep-going
```

This works for Red Faction II's `.toc_group`, PlayStation 2 `.vpp`, `.peg`, N-Gage's `.cfl` and Alpine Faction's `.cache`. Then
`check` the results and look at the findings of the conversion: they say what was approximated or left out.
