using Cairn.Assets;
using Cairn.Formats.Vpp;

namespace Cairn.Atx.Tests;

/// <summary>
/// Of several copies of a name the resolver finds the one the game uses: the last it loads that may replace the others
/// (Alpine Faction's vpackfile.cpp). Each packfile's copy holds the text it is told apart by.
/// </summary>
public sealed class GameLoadOrderTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Game => _temp.SubDirectory("game");

    private void Pack(string path, params (string Name, string Text)[] entries)
    {
        string full = Path.Combine(Game, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, VppWriter.Build([.. entries.Select(e => (e.Name, System.Text.Encoding.ASCII.GetBytes(e.Text)))]));
    }

    private void Loose(string path, string text)
    {
        string full = Path.Combine(Game, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private AssetResolver Resolver(string? document = null, params string[] search) =>
        new(new AssetResolverOptions { DocumentFolder = document, SearchFolders = search, GameDirectory = Game });

    /// <summary>What the name resolves to, checking that both listings put the same copy first.</summary>
    private static string? Found(AssetResolver resolver, string name)
    {
        var hit = resolver.Resolve(name);
        string extension = Path.GetExtension(name);
        bool Same(AssetLocation l) => l.ResolvedName.Equals(name, StringComparison.OrdinalIgnoreCase);
        // a listing asks for each entry by its stored name
        var listed = hit is null ? null : hit with { RequestedName = hit.ResolvedName };
        Assert.Equal(listed, resolver.Enumerate([extension]).SingleOrDefault(Same));
        Assert.Equal(listed, resolver.EnumerateAll([extension]).FirstOrDefault(Same));
        return hit is null ? null : System.Text.Encoding.ASCII.GetString(hit.ReadAllBytes());
    }

    [Fact]
    public void OfANameRepeatedInOnePackfileTheLastEntryIsFound()
    {
        Pack("maps1.vpp", ("rock.tga", "A"), ("other.tga", "x"), ("ROCK.TGA", "B"));
        Assert.Equal("B", Found(Resolver(), "rock.tga"));
        Assert.Equal("B", Found(Resolver(), "Rock.Tga"));
        Assert.Equal(["B", "A"], Resolver().EnumerateAll(["rock.tga"]).Select(l => System.Text.Encoding.ASCII.GetString(l.ReadAllBytes())));
        Assert.True(VppArchive.Open(Path.Combine(Game, "maps1.vpp")).TryGetEntry("rock.tga", out var entry));
        Assert.Equal("ROCK.TGA", entry.Name);
    }

    [Fact]
    public void AnEmptyCopyAndACachedListInAnotherOrderDoNotChangeWhichIsLast()
    {
        Pack("maps1.vpp", ("a.wav", ""), ("A.WAV", "last"), ("b.wav", "first"), ("B.WAV", ""));
        Assert.Equal("last", Found(Resolver(), "a.wav"));
        Assert.Equal("", Found(Resolver(), "b.wav"));

        // the library hands its own list back, in the order it kept
        var reversed = VppArchive.Open(Path.Combine(Game, "maps1.vpp")).Entries.Reverse().ToList();
        var listed = Resolver().EnumerateAll([".wav"], _ => reversed);
        Assert.Equal("A.WAV", listed.First(l => l.ResolvedName.Equals("a.wav", StringComparison.OrdinalIgnoreCase)).ResolvedName);
        Assert.Equal("B.WAV", listed.First(l => l.ResolvedName.Equals("b.wav", StringComparison.OrdinalIgnoreCase)).ResolvedName);
    }

    [Fact]
    public void OfSeveralLevelPackfilesTheLastLoadedIsFound()
    {
        Pack(@"user_maps\multi\a.vpp", ("x.tga", "a"));
        Pack(@"user_maps\multi\b.vpp", ("x.tga", "b"));
        Assert.Equal("b", Found(Resolver(), "x.tga"));
        Pack(@"user_maps\multi\C.vpp", ("X.TGA", "c"));
        Assert.Equal("c", Found(Resolver(), "x.tga"));

        // projects, single, multi is the load order
        Pack(@"user_maps\projects\z.vpp", ("x.tga", "project"), ("y.tga", "project"), ("z.tga", "project"));
        Pack(@"user_maps\single\z.vpp", ("x.tga", "single"), ("y.tga", "single"));
        Assert.Equal(("c", "single", "project"), (Found(Resolver(), "x.tga"), Found(Resolver(), "y.tga"), Found(Resolver(), "z.tga")));
    }

    [Fact]
    public void TheGamesPackfilesFollowItsFixedOrderAndLevelsDoNotReplaceThem()
    {
        Pack("maps1.vpp", ("x.tga", "maps1"));
        Pack("meshes.vpp", ("x.tga", "meshes"));
        Pack("audio.vpp", ("x.tga", "audio"));
        Pack(@"user_maps\multi\a.vpp", ("x.tga", "level"));
        Assert.Equal("meshes", Found(Resolver(), "x.tga"));
        Pack("tables.vpp", ("x.tga", "tables"));
        Assert.Equal("tables", Found(Resolver(), "x.tga"));
    }

    [Fact]
    public void AModIsLoadedLastAndOnlyWhenItIsNamed()
    {
        Pack("tables.vpp", ("weapons.tbl", "tables"));
        Pack(@"user_maps\multi\a.vpp", ("x.tga", "level"));
        Pack(@"mods\mine\a.vpp", ("weapons.tbl", "mod a"), ("x.tga", "mod a"), ("only.tga", "mod a"));
        Pack(@"mods\mine\b.vpp", ("x.tga", "mod b"));
        Pack(@"mods\other\a.vpp", ("other.tga", "other"));
        var without = Resolver();
        Assert.Equal(("tables", "level", null), (Found(without, "weapons.tbl"), Found(without, "x.tga"), Found(without, "only.tga")));
        var with = new AssetResolver(new AssetResolverOptions { GameDirectory = Game, Mod = "mine" }).WithDocumentFolder(_temp.SubDirectory("document"));
        Assert.Equal(("mod a", "mod b", "mod a", null), (Found(with, "weapons.tbl"), Found(with, "x.tga"), Found(with, "only.tga"), Found(with, "other.tga")));
    }

    [Fact]
    public void StringsAreTakenFromTheUiPackfile()
    {
        Pack("ui.vpp", ("strings.tbl", "ui"), ("hud.tbl", "ui"));
        Pack("tables.vpp", ("Strings.tbl", "tables"), ("hud.tbl", "tables"));
        Assert.Equal(("ui", "tables"), (Found(Resolver(), "strings.tbl"), Found(Resolver(), "hud.tbl")));
    }

    [Fact]
    public void APackfileTheGameDoesNotLoadIsFoundOnlyWhenNoLoadedOneHasTheName()
    {
        string tooLong = new('n', 28);
        Pack("meshes - Copy.vpp", ("x.v3m", "copy"), ("only.v3m", "copy"), ("y.v3m", "copy"));
        Pack("meshes.vpp", ("x.v3m", "meshes"));
        Pack(@"user_maps\multi\a.vpp", ("y.v3m", "level"), ("z.v3m", "level"));
        Pack($@"user_maps\multi\{tooLong}.vpp", ("z.v3m", "long"), ("w.v3m", "long"));
        var resolver = Resolver();
        Assert.Equal(("meshes", "level", "level"), (Found(resolver, "x.v3m"), Found(resolver, "y.v3m"), Found(resolver, "z.v3m")));
        Assert.Equal(("copy", "long"), (Found(resolver, "only.v3m"), Found(resolver, "w.v3m")));
        Assert.True(resolver.IsSearchedArchive(Path.Combine(Game, "meshes - Copy.vpp")));
    }

    [Fact]
    public void TheDocumentAndSearchFoldersStillComeBeforeTheGame()
    {
        Pack("maps1.vpp", ("a.tga", "game"), ("b.tga", "game"), ("c.tga", "game"), ("d.tga", "game"));
        string document = _temp.SubDirectory("document"), search = _temp.SubDirectory("search");
        File.WriteAllText(Path.Combine(document, "a.tga"), "document");
        foreach (string name in (string[])["a.tga", "b.tga"]) File.WriteAllText(Path.Combine(search, name), "search");
        foreach (string pack in (string[])["one", "two"])
            File.WriteAllBytes(Path.Combine(search, pack + ".vpp"), VppWriter.Build([.. ((string[])["a.tga", "b.tga", "c.tga"]).Select(n => (n, System.Text.Encoding.ASCII.GetBytes(pack)))]));
        var resolver = Resolver(document, search);
        // of the packfiles in a search folder, which the game does not know, the first by name is still taken
        Assert.Equal(("document", "search", "one", "game"),
            (Found(resolver, "a.tga"), Found(resolver, "b.tga"), Found(resolver, "c.tga"), Found(resolver, "d.tga")));
    }

    [Fact]
    public void LooseFilesInUserMapsKeepTheirPlace()
    {
        Pack("maps1.vpp", ("a.tga", "game"));
        Pack(@"user_maps\multi\m.vpp", ("a.tga", "packed"), ("b.tga", "packed"));
        foreach (string name in (string[])["a.tga", "b.tga"]) Loose($@"user_maps\textures\{name}", "loose");
        Loose(@"user_maps\multi\b.tga", "loose multi");
        Assert.Equal(("game", "loose"), (Found(Resolver(), "a.tga"), Found(Resolver(), "b.tga")));
    }

    [Fact]
    public void AnyLayoutGivesTheCopyTheGamesOwnLoopKeeps()
    {
        // the packfiles in load order; the ones at the end are not loaded
        string[] root = ["audio.vpp", "maps_en.vpp", "levelsm.vpp", "maps4.vpp", "meshes.vpp", "ui.vpp", "alpinefaction.vpp", "tables.vpp"];
        string[] levels = [@"user_maps\projects\b.vpp", @"user_maps\single\a.vpp", @"user_maps\single\c.vpp", @"user_maps\multi\A.vpp", @"user_maps\multi\b.vpp"];
        string[] unloaded = ["0fix.vpp", "tables2.vpp", @"user_maps\textures\t.vpp"];
        string[] names = ["a.wav", "A.WAV", "b.wav", "strings.tbl", "STRINGS.TBL", "weapons.tbl"];
        var random = new Random(1);
        for (int round = 0; round < 60; round++)
        {
            Directory.Delete(Game, recursive: true);
            var kept = new Dictionary<string, (string Text, bool Level)>(StringComparer.OrdinalIgnoreCase);
            var others = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pack in (string[])[.. root, .. levels, .. unloaded])
            {
                if (random.Next(2) == 0) continue;
                var entries = Enumerable.Range(0, random.Next(1, 5)).Select(i => (Name: names[random.Next(names.Length)], Text: $"{pack} {i}")).ToArray();
                Pack(pack, entries);
                foreach (var (name, text) in entries)
                {
                    bool level = levels.Contains(pack);
                    if (unloaded.Contains(pack)) others.Add(name);
                    else if (kept.TryGetValue(name, out var old) && level && !old.Level) continue;
                    // strings.tbl of ui.vpp is put back after the game's own packfiles
                    else if (kept.TryGetValue(name, out old) && old.Text.StartsWith("ui.vpp", StringComparison.Ordinal)
                        && name.Equals("strings.tbl", StringComparison.OrdinalIgnoreCase) && pack != "ui.vpp") continue;
                    else kept[name] = (text, level);
                }
            }
            var resolver = Resolver();
            foreach (string name in names)
            {
                string? found = Found(resolver, name);
                if (kept.TryGetValue(name, out var expected)) Assert.Equal(expected.Text, found);
                else Assert.Equal(others.Contains(name), found is not null);
            }
        }
    }
}
