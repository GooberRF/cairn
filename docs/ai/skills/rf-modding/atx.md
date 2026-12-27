# Animated textures (`.atx`)

A small TOML file, UTF-8 without a byte-order mark, that lists frame images and their timing (Alpine Faction 1.4.0+). Write
it with `cairn-cli write`, check it with `cairn-cli check`; `cairn-cli rules ATX` explains every code.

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
| `animation_mode` | 0 Static, 1 Ping-Pong, 2 Loop, 3 Play Once | 0: it does not move |
| `initially_on` | `true` or `false`: whether it plays when the level loads | `true` |
| `format` | The format frames are turned into: `"565"`, `"4444"`, `"1555"`, `"888"` or `"8888"`, or the same in long form: `"565_rgb"`, `"4444_argb"`, `"1555_argb"`, `"888_rgb"`, `"8888_argb"` | the frames' own |
| `alpha_mask` | An image name: the transparency of every frame | none |
| `material` | `default`, `rock`, `metal`, `flesh`, `water`, `lava`, `solid`, `sand`, `ice` or `glass`: footsteps and impacts | the game decides from the name |

## `[[frame]]`, one for each frame, in order

| Key | Value |
|---|---|
| `file` | The image's bare name, required. No folder, and not another `.atx`. |
| `frame_time` | For this frame only |
| `material` | For this frame only |

## What stops it from loading

- A frame that is missing, or differs from frame 0 in width, height, pixel format or mip count. Convert all frames with the same
  options, or none.
- `format` or `alpha_mask` with DXT-compressed `.dds` frames. Use `.tga` frames, or leave both keys out.
- An alpha mask that is not 8-bit, or not the size of frame 0.
- An unknown `format` or `material`.
- Names over 31 characters with the extension are cut off, so the image is not found.

A frame `lava_00.tga` also finds `lava_00.dds`, `.png` or `.jpg`, and the game takes those first. Do not leave frames of mixed
types in one packfile.

In a level the texture is started, stopped and set by the events `ATX_Play`, `ATX_Pause`, `ATX_Set_Frame` and
`ATX_Set_Frame_Time`; they take the `.atx` name without its extension.
