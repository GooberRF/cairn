using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Cairn.Lvl.Conversion;
using Cairn.Lvl.Model;

namespace Cairn.Lvl.Ui.Dialogs;

/// <summary>
/// The Convert window's Cube engine options (<see cref="CubeConvertOptions"/>): the scale (the map's game's default
/// first), the detail level of an <c>.ogz</c>, the texture copies, the name prefix and the objects to carry.
/// </summary>
public sealed partial class LvlConvertWindow
{
    private readonly ComboBox _cubeDetail = new() { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
    private TextBox? _cubeScale, _cubeNamePrefix;

    /// <summary>The scale box of the Cube engine section (self-tests), or null when the window has none.</summary>
    internal TextBox? CubeScaleBox => _cubeScale;

    /// <summary>The name prefix box of the Cube engine section (self-tests), or null when the window has none.</summary>
    internal TextBox? CubeNamePrefixBox => _cubeNamePrefix;

    /// <summary>True when the window offers the detail level (an <c>.ogz</c> map; self-tests).</summary>
    internal bool OffersDetailLevel => _cubeDetail.Items.Count > 0;

    /// <summary>The game's name as its players know it.</summary>
    internal static string CubeGameName(CubeGame game) => game switch
    {
        CubeGame.Sauerbraten => "Cube 2: Sauerbraten",
        CubeGame.Tesseract => "Tesseract",
        CubeGame.AssaultCube => "AssaultCube",
        _ => "Cube",
    };

    /// <summary>The Cube engine section: scale, detail level (.ogz), texture copies, name prefix and objects.</summary>
    private StackPanel BuildCubeOptions()
    {
        var section = new StackPanel();
        string game = CubeGameName(_cubeGame);
        float standard = CubeConvertOptions.DefaultScale(_cubeGame);
        // Cube and AssaultCube maps are grids of cubes; Sauerbraten and Tesseract maps are measured in units of the octree
        bool grid = _cubeGame is CubeGame.Cube1 or CubeGame.AssaultCube;
        string unit = grid ? "cube" : "map unit";
        string why = _cubeGame == CubeGame.Sauerbraten ? "the game's own 8 units to a metre" : "from the player's size";
        section.Children.Add(SectionLabel($"Cube engine ({game} map)"));
        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new StackPanel();
        var right = new StackPanel();
        Grid.SetColumn(right, 2);
        columns.Children.Add(left);
        columns.Children.Add(right);
        section.Children.Add(columns);

        var scale = Number($"Red Faction metres per {unit}",
            string.Format(CultureInfo.CurrentCulture, "How big the level becomes ({0} to {1}): {2} is {3}'s default, {4}", CubeConvertOptions.MinScale, CubeConvertOptions.MaxScale, standard, game, why),
            () => _options.Cube.ScaleFor(_cubeGame), v => SetCube(c => c with { Scale = v!.Value == standard ? null : v }),
            accepts: CubeConvertOptions.IsValidScale,
            rule: string.Format(CultureInfo.CurrentCulture, "the scale must be from {0} to {1}", CubeConvertOptions.MinScale, CubeConvertOptions.MaxScale),
            format: "0.######");
        _cubeScale = scale.Children.OfType<TextBox>().FirstOrDefault();
        left.Children.Add(scale);
        var defaults = SmallButton("De_fault scale", string.Format(CultureInfo.CurrentCulture, "Put the scale back to {0} Red Faction metres per {1}, {2}'s default", standard, unit, game), () =>
        {
            _options = _options with { Cube = _options.Cube with { Scale = null } };
            LoadRf2();
            Update();
        });
        defaults.HorizontalAlignment = HorizontalAlignment.Left;
        defaults.Margin = new Thickness(0, 6, 0, 0);
        left.Children.Add(defaults);

        // the octree's smallest cubes; a .cgz grid has one size of cube
        if (_names.Any(OgzName))
        {
            left.Children.Add(SectionLabel("Smallest cube kept"));
            foreach (int level in CubeConvertOptions.DetailLevels)
            {
                _cubeDetail.Items.Add(level switch
                {
                    1 => "1 unit (every cube; the most brushes)",
                    16 => "16 units (the fewest brushes)",
                    _ => string.Format(CultureInfo.CurrentCulture, "{0} units", level),
                });
            }
            _cubeDetail.ToolTip = "Cubes smaller than this merge into the cube of this size around them, which is solid when at least half of it is";
            AutomationProperties.SetName(_cubeDetail, "Smallest cube kept");
            _cubeDetail.SelectionChanged += (_, _) =>
            {
                if (_cubeDetail.SelectedIndex >= 0) SetCube(c => c with { DetailLevel = CubeConvertOptions.DetailLevels[_cubeDetail.SelectedIndex] });
            };
            _rf2Loaders.Add(() => _cubeDetail.SelectedIndex = Math.Max(0, CubeConvertOptions.DetailLevels.IndexOf(_options.Cube.DetailLevel)));
            left.Children.Add(_cubeDetail);
            var explain = new TextBlock
            {
                Text = "Higher values give fewer brushes and blockier shapes. A large map at 1 can take half a minute.",
                TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 4, 0, 0),
            };
            explain.SetResourceReference(TextBlock.ForegroundProperty, "App.SecondaryText");
            left.Children.Add(explain);
        }

        right.Children.Add(Check("Copy the textures beside the group file",
            "Write each texture the map uses beside the .rfg as the .tga its faces name, decoded from the game's images (found in the install the map sits in)",
            () => _options.Cube.CopyTextures, v => SetCube(c => c with { CopyTextures = v })));
        right.Children.Add(NamePrefixRow());
        right.Children.Add(SectionLabel("Objects to carry"));
        var objects = new UniformGrid { Columns = 2 };
        foreach (var (kind, text, tip, targets) in new (LvlObjectKinds, string, string, CubeObjectTarget[])[]
        {
            (LvlObjectKinds.Lights, "Lights", "The map's lights (and spot lights) as Red Faction lights", [CubeObjectTarget.Light, CubeObjectTarget.SpotLight]),
            (LvlObjectKinds.Items, "Items and flags", "Pickups as the nearest Red Faction items, and capture-the-flag flags", [CubeObjectTarget.Item, CubeObjectTarget.CtfFlag]),
            (LvlObjectKinds.Spawns, "Spawn points", "Player starts as multiplayer respawn points, by team", [CubeObjectTarget.RespawnPoint]),
            (LvlObjectKinds.Regions, "Jump pads", "Jump pads as push regions", [CubeObjectTarget.JumpPad]),
            (CubeConvertOptions.TeleporterKinds, "Teleporters", "Each teleport as a trigger linked to an Alpine AF_Teleport_Player event at its destination; with Map models also its model, as a spinning .vfx on an Alpine mesh object", [CubeObjectTarget.Teleport]),
            (LvlObjectKinds.AlpineMeshes, "Map models", "Map models as Alpine static meshes, each model written beside the group file as a .v3m with its skins (and the teleporters' models, when teleporters are carried)", [CubeObjectTarget.MapModel]),
        })
        {
            // only the kinds the map's game has (AssaultCube has no jump pads or teleporters)
            if (!CubeObjectTable.Rows.Any(r => r.Game == _cubeGame && targets.Contains(r.Target))) continue;
            var box = Check(text, tip, () => (_options.Cube.Objects & kind) == kind, v => SetCube(c => c with { Objects = v ? c.Objects | kind : c.Objects & ~kind }));
            box.Margin = new Thickness(0, 2, 14, 2);
            objects.Children.Add(box);
        }
        right.Children.Add(objects);
        LoadRf2();
        return section;
    }

    /// <summary>
    /// The name prefix box: starts at the map's default (or empty when the user last cleared it); anything
    /// <see cref="CubeConvertOptions.IsValidNamePrefix"/> refuses marks it red and turns Convert off, as a bad number does.
    /// </summary>
    private DockPanel NamePrefixRow()
    {
        const string text = "Name prefix";
        string tip = string.Format(CultureInfo.CurrentCulture,
            "Put before the name of each texture, skin and mesh written beside the group file, and in every reference to them, so they do not clash with another installed map's "
            + "(the game finds files by name in all packfiles). Up to {0} letters, digits, _ or -; empty for none. Stock Red Faction textures keep their names. "
            + "Names are kept to {1} characters with the extension (the game does not find a longer texture name), so a long name is shortened after the prefix.",
            CubeConvertOptions.MaxNamePrefixLength, CubeTextureSet.MaxNameLength);
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
        label.SetResourceReference(TextBlock.ForegroundProperty, "App.Text");
        var box = new TextBox { Width = 72, ToolTip = tip, Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(box, text);
        _cubeNamePrefix = box;
        box.TextChanged += (_, _) =>
        {
            if (_rf2Loading) return;
            string prefix = box.Text.Trim();
            bool ok = CubeConvertOptions.IsValidNamePrefix(prefix);
            if (ok)
            {
                box.ClearValue(Control.BorderBrushProperty);
                _invalidNumbers.Remove(box);
                SetCube(c => c with { NamePrefix = prefix });
            }
            else
            {
                box.SetResourceReference(Control.BorderBrushProperty, "Severity.Error");
                _invalidNumbers[box] = CubeConvertOptions.NamePrefixRule;
                Update();
            }
        };
        _rf2Loaders.Add(() =>
        {
            box.Text = _options.Cube.NamePrefix;
            box.ClearValue(Control.BorderBrushProperty);
            _invalidNumbers.Remove(box);
        });
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 2), LastChildFill = true };
        DockPanel.SetDock(box, Dock.Right);
        row.Children.Add(box);
        row.Children.Add(label);
        return row;
    }

    private static bool OgzName(string name) => Path.GetExtension(name).Equals(".ogz", StringComparison.OrdinalIgnoreCase);

    private void SetCube(Func<CubeConvertOptions, CubeConvertOptions> change)
    {
        if (_rf2Loading) return;
        _options = _options with { Cube = change(_options.Cube) };
        Update();
    }
}
