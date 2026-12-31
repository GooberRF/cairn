# Animated textures (`.atx`)

A small TOML file, UTF-8 without a byte-order mark, that lists frame images and their timing (Alpine Faction 1.4.0+). Write
it with `cairn-cli write`, check it with `cairn-cli check`; `cairn-cli rules ATX` explains every code, `cairn-cli
schema atx` every key.

```
[header]
frame_time = 80
animation_mode = 2

[[frame]]
file = "lava_00.tga"

[[frame]]
file = "lava_01.tga"
frame_time = 240
```

## `[header]`

| Key | Value | When left out |
|---|---|---|
| `frame_time` | Milliseconds per frame, a whole number, at least 1 | 100 |
| `animation_mode` | 0 Static, 1 Ping-Pong, 2 Loop, 3 Play Once, 4 Random (1.6.0+; Static before that) | 0: it does not move |
| `initially_on` | `true` or `false`: whether it plays when the level loads | `true` |
| `random_start` | `true` or `false`: start on a frame picked at random (1.6.0+). A Static texture keeps it. No effect with Play Once | `false` |
| `format` | The format frames are turned into: `"565"`, `"4444"`, `"1555"`, `"888"` or `"8888"`, or the same in long form: `"565_rgb"`, `"4444_argb"`, `"1555_argb"`, `"888_rgb"`, `"8888_argb"` | the frames' own |
| `alpha_mask` | An image name: the transparency of every frame | none |
| `material` | `default`, `rock`, `metal`, `flesh`, `water`, `lava`, `solid`, `sand`, `ice` or `glass`: footsteps and impacts | the game decides from the name |

## `[[frame]]`, one for each frame, in order

| Key | Value |
|---|---|
| `file` | The image's bare name, required. No folder, and not another `.atx`. |
| `frame_time` | For this frame only |
| `material` | For this frame only |

## `[render]`: how it is drawn (Alpine Faction 1.6.0+)

| Key | Value | When left out |
|---|---|---|
| `wrap_u`, `wrap_v` | `"repeat"`, `"clamp"` or `"mirror"`: what shows past the left and right (`u`) or top and bottom (`v`) edges | `"repeat"` |
| `filter` | `"default"` or `"nearest"` (sharp pixels up close) | `"default"` |
| `scroll_u`, `scroll_v` | Tiles per second, -100 to 100. Positive slides the picture left (`u`) or up (`v`) | 0 |
| `self_illumination` | 0 to 1: the least light it is drawn with; 1 is full brightness in the dark. Lights nothing around it | 0 |
| `alpha_test` | 0 to 1: parts with less alpha are not drawn. Needs an alpha channel or `alpha_mask` | 0: off |
| `color` | A colour the texture is multiplied by; not its transparency, glow or highlights | `"FFFFFF"` |

A colour is six hexadecimal digits in quotes: `"FF8000"`. No `#`, no short form, no alpha, no names. Without the quotes the
file may not load at all.

## Maps (Alpine Faction 1.6.0+)

Each section names one image for all frames, of any size. Every section also has `enabled` (`true`).

| Section | Key | Value | When left out |
|---|---|---|---|
| `[normal]` | `texture` | Tangent-space normal map, green up (OpenGL), all three channels | required |
| | `strength` | 0 to 8 | 1 |
| `[glow]` | `texture` | Added to the lit surface; black does not glow | required |
| | `strength` | 0 to 8 | 1 |
| | `color` | Multiplies the map | `"FFFFFF"` |
| | `pulse_speed` | 0 to 20 cycles per second | 0: steady |
| | `pulse_color` | The other end of the pulse, which starts at `color` | `"000000"` |
| `[specular]` | `texture` | Red channel: white shines, black does not | none: shines evenly |
| | `strength` | 0 to 8. 0.3 to 0.7 is a good start | 1 |
| | `gloss` | 1 (wide, soft) to 128 (small, sharp) | 20 |
| `[height]` | `texture` | Red channel: white is the surface, black the deepest | required |
| | `scale` | 0 to 0.25: depth. Above 0.1 layers can show | 0.04 |

- "Required" means unless `enabled = false`. Without a usable name the section is ignored.
- `[specular]` alone, with no keys, has the whole surface shine. For that leave `texture` out; do not write `texture = ""`.
- `enabled = false` in `[normal]` also turns off the bumps the game would add by itself.
- Give a map a name that no `.atx` has: next to `wall.atx`, a map `wall.tga` does nothing. Usual names end in `_n`, `_g`, `_s`, `_h`.

```
[normal]
texture = "vent_n.tga"

[specular]
strength = 0.4

[[frame]]
file = "vent_c.tga"
```

## `[detail]`: a greyscale image tiled finely over it up close (Alpine Faction 1.5.0+)

| Key | Value | When left out |
|---|---|---|
| `texture` | The image's bare name, not an `.atx`. Without a usable name the section is ignored | required, unless `enabled = false` |
| `scale` | 0.01 to 1024: repeats across the texture's width. A whole number if it scrolls | 8 |
| `strength` | 0 to 8 | 1 |
| `enabled` | `false`: no detail, not even the game's own | `true` |

A wrong value in `[render]`, `[detail]` or a map section does not stop the texture from loading: the game uses the nearest
limit or the default, or leaves the section out.

## What stops it from loading

- A frame that is missing, or differs from frame 0 in width, height, pixel format or mip count. Convert all frames with the same
  options, or none.
- `format` or `alpha_mask` with DXT-compressed `.dds` frames. Use `.tga` frames, or leave both keys out.
- An alpha mask that is not 8-bit, or not the size of frame 0.
- An unknown `format` or `material`.
- A frame or alpha mask name of more than 31 characters with the extension.
- A frame or alpha mask that is an `.atx`. One with the `.atx` file's own name (`lava.tga` in `lava.atx`) may load but break: name
  the frames differently.

A frame `lava_00.tga` also finds `lava_00.dds`, `.png` or `.jpg`, and the game takes those first. Do not leave frames of mixed
types in one packfile.

In a level the texture is started, stopped and set by the events `ATX_Play`, `ATX_Pause`, `ATX_Set_Frame` and
`ATX_Set_Frame_Time`; they take the `.atx` name without its extension.
