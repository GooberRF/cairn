namespace Cairn.Atx.SampleGen;

/// <summary>
/// Builds the contents of <c>samples/</c>: a scrolling hazard-stripe animation, a shared alpha
/// mask, a DXT1 pair, a deliberately mismatched frame, a tiled panel with its maps, and four .atx files —
/// one clean, one that shows the [render] and [detail] sections, one that shows the map sections and one
/// that trips a spread of lint rules.
/// </summary>
public static class SampleSet
{
    /// <summary>Frames in the hazard-stripe animation.</summary>
    public const int HazardFrames = 8;

    /// <summary>Edge length of the hazard-stripe frames.</summary>
    public const int HazardSize = 64;

    /// <summary>Writes every sample file into <paramref name="directory"/>, creating it if needed.</summary>
    public static IReadOnlyList<string> WriteAll(string directory)
    {
        Directory.CreateDirectory(directory);
        var written = new List<string>();

        for (int frame = 0; frame < HazardFrames; frame++)
        {
            string name = $"hazard_strip_{frame:00}.tga";
            Write(directory, name, TinyImageWriter.Tga24(HazardSize, HazardSize, HazardStripes(frame)), written);
        }

        Write(directory, "hazard_strip_mask.tga",
            TinyImageWriter.Tga8Grey(HazardSize, HazardSize, MaskGradient()), written);

        // A 32x32 frame among 64x64 ones: the ATX011 sample.
        Write(directory, "wrong_size_32.tga", TinyImageWriter.Tga24(32, 32, SolidBgr(32, 32, 40, 40, 200)), written);

        for (int frame = 0; frame < 2; frame++)
        {
            int shift = frame;
            Write(directory, $"dxt_pulse_{frame:00}.dds",
                TinyImageWriter.DdsDxt1(64, 64, (bx, by) =>
                {
                    bool on = ((bx + by + shift) & 1) == 0;
                    ushort hot = Rgb565(255, 96, 0);
                    ushort cold = Rgb565(24, 24, 32);
                    return on ? (hot, cold, 0x00000000u) : (cold, hot, 0x00000000u);
                }),
                written);
        }

        Write(directory, "hazard_strip.atx", System.Text.Encoding.UTF8.GetBytes(CleanAtx()), written);
        Write(directory, "hazard_flicker.atx", System.Text.Encoding.UTF8.GetBytes(RenderAtx()), written);
        Write(directory, "broken_example.atx", System.Text.Encoding.UTF8.GetBytes(BrokenAtx()), written);

        Write(directory, "lamp_panel_c.tga", TinyImageWriter.Tga24(PanelSize, PanelSize, PanelBgr(PanelColour)), written);
        Write(directory, "lamp_panel_n.tga", TinyImageWriter.Tga24(PanelSize, PanelSize, PanelBgr(PanelNormal)), written);
        Write(directory, "lamp_panel_g.tga", TinyImageWriter.Tga24(PanelSize, PanelSize, PanelBgr(PanelGlow)), written);
        Write(directory, "lamp_panel_s.tga", TinyImageWriter.Tga8Grey(PanelSize, PanelSize, PanelGrey(PanelShine)), written);
        Write(directory, "lamp_panel_h.tga", TinyImageWriter.Tga8Grey(PanelSize, PanelSize, PanelGrey(PanelHeight)), written);
        Write(directory, "lamp_panel.atx", System.Text.Encoding.UTF8.GetBytes(MapsAtx()), written);
        return written;
    }

    // ── The lamp panel: two by two bevelled tiles, each with a round lamp in its middle ──

    private const int PanelSize = 64;
    private const double PanelTile = PanelSize / 2.0, PanelLampRadius = 7;

    /// <summary>How far a pixel is from the middle of its tile, in pixels. The picture repeats past its edges.</summary>
    private static (double Edge, double Lamp) PanelPlace(int x, int y)
    {
        double dx = Math.Abs((((x + PanelSize) % PanelTile) + 0.5) - (PanelTile / 2));
        double dy = Math.Abs((((y + PanelSize) % PanelTile) + 0.5) - (PanelTile / 2));
        return ((PanelTile / 2) - Math.Max(dx, dy), Math.Sqrt((dx * dx) + (dy * dy)));
    }

    /// <summary>The surface at a pixel: 1 is the front of the tiles, 0 the bottom of the joints between them.</summary>
    private static double PanelHeight(int x, int y)
    {
        var (edge, lamp) = PanelPlace(x, y);
        double tile = Math.Clamp((edge - 1) / 4, 0, 1);
        // the lamps sit in shallow round hollows
        return tile * (0.7 + (0.3 * Math.Clamp((lamp - PanelLampRadius) / 3, 0, 1)));
    }

    private static double PanelLamp(int x, int y) => Math.Clamp(PanelLampRadius - PanelPlace(x, y).Lamp, 0, 1);

    private static double PanelShine(int x, int y) => PanelHeight(x, y) >= 1 ? 0.9 : 0.25;

    private static (double R, double G, double B) PanelColour(int x, int y)
    {
        double metal = 0.18 + (0.3 * PanelHeight(x, y)), lamp = PanelLamp(x, y);
        // dark where the lamps are, so that only the glow gives them their colour
        return (metal * (1 - (0.7 * lamp)), metal * (1 - (0.8 * lamp)), (metal + 0.03) * (1 - (0.8 * lamp)));
    }

    private static (double R, double G, double B) PanelGlow(int x, int y)
    {
        double lamp = PanelLamp(x, y);
        return (lamp, lamp, lamp);
    }

    /// <summary>Red to the right, green up, blue out of the surface.</summary>
    private static (double R, double G, double B) PanelNormal(int x, int y)
    {
        double right = (PanelHeight(x - 1, y) - PanelHeight(x + 1, y)) * 1.5;
        double up = (PanelHeight(x, y + 1) - PanelHeight(x, y - 1)) * 1.5;
        double length = Math.Sqrt((right * right) + (up * up) + 1);
        return (0.5 + (0.5 * right / length), 0.5 + (0.5 * up / length), 0.5 + (0.5 / length));
    }

    private static byte[] PanelBgr(Func<int, int, (double R, double G, double B)> colour)
    {
        var pixels = new byte[PanelSize * PanelSize * 3];
        for (int i = 0; i < PanelSize * PanelSize; i++)
        {
            var (r, g, b) = colour(i % PanelSize, i / PanelSize);
            pixels[i * 3] = Byte(b);
            pixels[(i * 3) + 1] = Byte(g);
            pixels[(i * 3) + 2] = Byte(r);
        }
        return pixels;
    }

    private static byte[] PanelGrey(Func<int, int, double> value) =>
        [.. Enumerable.Range(0, PanelSize * PanelSize).Select(i => Byte(value(i % PanelSize, i / PanelSize)))];

    private static byte Byte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

    private static void Write(string directory, string name, byte[] bytes, List<string> written)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllBytes(path, bytes);
        written.Add(path);
    }

    /// <summary>Diagonal yellow/black hazard stripes, scrolled by one stripe per frame.</summary>
    private static byte[] HazardStripes(int frame)
    {
        const int stripe = 8;
        var pixels = new byte[HazardSize * HazardSize * 3];
        // Scroll two whole stripes across the eight frames, so the loop joins seamlessly.
        int offset = frame * (stripe * 2 / HazardFrames);
        for (int y = 0; y < HazardSize; y++)
        {
            for (int x = 0; x < HazardSize; x++)
            {
                int band = ((x + y + offset) / stripe) & 1;
                // A little vertical shading so the frames read as a surface, not a test pattern.
                int shade = 24 + (y * 24 / HazardSize);
                byte b, g, r;
                if (band == 0) { b = 0; g = (byte)(190 + shade / 4); r = (byte)(215 + shade / 8); }
                else { b = (byte)(shade / 2); g = (byte)(shade / 2); r = (byte)(shade / 2); }
                int i = (y * HazardSize + x) * 3;
                pixels[i] = b;
                pixels[i + 1] = g;
                pixels[i + 2] = r;
            }
        }
        return pixels;
    }

    /// <summary>A soft-edged circular mask, so the sample actually shows what a mask does.</summary>
    private static byte[] MaskGradient()
    {
        var grey = new byte[HazardSize * HazardSize];
        double centre = (HazardSize - 1) / 2.0;
        double radius = HazardSize * 0.46;
        for (int y = 0; y < HazardSize; y++)
        {
            for (int x = 0; x < HazardSize; x++)
            {
                double dx = x - centre, dy = y - centre;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double t = Math.Clamp((radius - distance) / (radius * 0.35), 0, 1);
                grey[y * HazardSize + x] = (byte)Math.Round(t * 255);
            }
        }
        return grey;
    }

    private static byte[] SolidBgr(int width, int height, byte b, byte g, byte r)
    {
        var pixels = new byte[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            pixels[i * 3] = b;
            pixels[i * 3 + 1] = g;
            pixels[i * 3 + 2] = r;
        }
        return pixels;
    }

    private static ushort Rgb565(int r, int g, int b) =>
        (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));

    private static string CleanAtx() => string.Join("\r\n",
    [
        "# hazard_strip.atx — a clean example.",
        "#",
        "# Rename this file after the texture you want to animate: an .atx called",
        "# mtl_panel01.atx takes over anywhere the level asks for mtl_panel01.tga.",
        "",
        "[header]",
        "",
        "# 12.5 frames a second.",
        "frame_time = 80",
        "",
        "# 2 = Loop.",
        "animation_mode = 2",
        "",
        "# Start playing as soon as the level loads.",
        "initially_on = true",
        "",
        "# The frames are 24-bit with no transparency of their own, so say up front that they",
        "# should be stored as 32-bit — the alpha mask below needs somewhere to live.",
        "format = \"8888\"",
        "",
        "# A shared transparency mask for every frame.",
        "alpha_mask = \"hazard_strip_mask.tga\"",
        "",
        "# Footsteps and bullet impacts on this surface sound like metal.",
        "material = \"metal\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_00.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_01.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_02.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_03.tga\"",
        "",
        "# Hold this one a little longer so the cycle has a beat.",
        "[[frame]]",
        "file = \"hazard_strip_04.tga\"",
        "frame_time = 200",
        "",
        "[[frame]]",
        "file = \"hazard_strip_05.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_06.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_07.tga\"",
        "",
    ]);

    private static string RenderAtx() => string.Join("\r\n",
    [
        "# hazard_flicker.atx — frames in a random order, and the [render] and [detail] sections.",
        "# Random, random_start and [render] are in Alpine Faction 1.6.0 and later, [detail] in 1.5.0 and later.",
        "",
        "[header]",
        "frame_time = 120",
        "",
        "# 4 = Random: any frame but the one showing.",
        "animation_mode = 4",
        "",
        "# Start on another frame each time a level loads.",
        "random_start = true",
        "",
        "format = \"8888\"",
        "alpha_mask = \"hazard_strip_mask.tga\"",
        "",
        "[render]",
        "# Hard pixels up close.",
        "filter = \"nearest\"",
        "",
        "# A quarter of the texture's width every second, for ever.",
        "scroll_u = 0.25",
        "",
        "# Never darker than half brightness.",
        "self_illumination = 0.5",
        "",
        "# Cut out whatever the mask leaves less than half visible.",
        "alpha_test = 0.5",
        "",
        "[detail]",
        "# Tiled four times across the texture, faintly.",
        "texture = \"hazard_strip_mask.tga\"",
        "scale = 4",
        "strength = 0.5",
        "",
        "[[frame]]",
        "file = \"hazard_strip_00.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_02.tga\"",
        "",
        "[[frame]]",
        "file = \"hazard_strip_05.tga\"",
        "",
    ]);

    private static string MapsAtx() => string.Join("\r\n",
    [
        "# lamp_panel.atx — metal tiles with lamps that pulse: the [normal], [glow], [specular] and [height] sections.",
        "# They and the color of [render] are in Alpine Faction 1.6.0 and later. One image needs no [header].",
        "",
        "[render]",
        "# Slightly blue. FFFFFF would change nothing.",
        "color = \"DCE6FF\"",
        "",
        "[normal]",
        "# Which way each point faces: red to the right, green up, blue out of the surface.",
        "texture = \"lamp_panel_n.tga\"",
        "strength = 1.2",
        "",
        "[glow]",
        "# White where the lamps are and black elsewhere; the colours come from below.",
        "texture = \"lamp_panel_g.tga\"",
        "color = \"FF7A1E\"",
        "",
        "# Once every two seconds, between a dim red and the colour above.",
        "pulse_speed = 0.5",
        "pulse_color = \"401004\"",
        "",
        "[specular]",
        "# The fronts of the tiles shine and the joints hardly do. Without a texture everything would.",
        "texture = \"lamp_panel_s.tga\"",
        "strength = 0.6",
        "gloss = 32",
        "",
        "[height]",
        "# White is the surface and black the deepest.",
        "texture = \"lamp_panel_h.tga\"",
        "scale = 0.03",
        "",
        "[[frame]]",
        "file = \"lamp_panel_c.tga\"",
        "",
    ]);

    private static string BrokenAtx() => string.Join("\r\n",
    [
        "# broken_example.atx — deliberately wrong, to show what the Problems panel catches.",
        "# Open this next to hazard_strip.atx to compare.",
        "",
        "[header]",
        "",
        "# ATX021: below the 1 ms minimum, so the game clamps it.",
        "frame_time = 0",
        "",
        "# ATX022: only 0-4 are valid, so the game falls back to Static.",
        "animation_mode = 7",
        "",
        "# ATX030: has no effect while the mode is Static.",
        "initially_on = false",
        "",
        "# ATX005: not a pixel format the game knows.",
        "format = \"888_rgba\"",
        "",
        "# ATX006: not a material the game knows.",
        "material = \"metl\"",
        "",
        "# ATX023: not a setting the format has.",
        "frame_rate = 12",
        "",
        "[[frame]]",
        "file = \"hazard_strip_00.tga\"",
        "",
        "# ATX011: this frame is 32x32 while frame 0 is 64x64.",
        "[[frame]]",
        "file = \"wrong_size_32.tga\"",
        "",
        "# ATX010: no such file anywhere.",
        "[[frame]]",
        "file = \"hazard_strip_99.tga\"",
        "",
        "# ATX026 and ATX027: a folder path, and a name longer than 31 characters.",
        "[[frame]]",
        "file = \"textures/hazard_strip_extremely_long_name.tga\"",
        "",
        "# ATX004: an .atx cannot contain another .atx.",
        "[[frame]]",
        "file = \"hazard_strip.atx\"",
        "",
        "# ATX020 and ATX037: wrong type, and an empty value.",
        "[[frame]]",
        "file = \"hazard_strip_01.tga\"",
        "frame_time = \"120\"",
        "material = \"\"",
        "",
    ]);
}
