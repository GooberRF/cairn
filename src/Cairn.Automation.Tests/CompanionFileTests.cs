using System.Buffers.Binary;
using System.Text;

namespace Cairn.Automation.Tests;

/// <summary>
/// What a crafted file makes the program read besides itself. A file from someone else may name companions only in its
/// own folder, its packfile and the folders the user gave.
/// </summary>
public sealed class CompanionFileTests : IDisposable
{
    private const string Secret = "the content of a file elsewhere on the disk";

    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>A packed Red Faction II group whose name and packfile path are as given, with one entry over the first bytes.</summary>
    private static byte[] Toc(string group, string packfile, int size)
    {
        var bytes = new List<byte>();
        void Text(string s) => bytes.AddRange([.. Encoding.ASCII.GetBytes(s), 0]);
        void Number(uint n)
        {
            byte[] b = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(b, n);
            bytes.AddRange(b);
        }
        Text(group);
        Text(@"pc_media\x\");
        Number(2); // packed
        Number(1);
        Text(packfile);
        Number(1);
        Text("stolen.txt");
        Number((uint)size);
        Number(0);
        return [.. bytes];
    }

    // Expected: the group is refused (exit 1) and nothing outside the group's game folder is opened, as for the group's
    // paths, which Rf2TocGroup.Reader.Text(path: true) already confines ("not a path inside the game folder").
    [Theory]
    [InlineData("absolute")]
    [InlineData("parents")]
    public void A_group_name_cannot_lead_out_of_the_groups_folder(string how)
    {
        string secret = _bench.Write("private/secret.txt", Encoding.ASCII.GetBytes(Secret));
        string group = how == "absolute" ? Path.GetDirectoryName(secret)! : @"..\..\private";
        string toc = _bench.Write("rf2/pc_media/x.toc_group", Toc(group, @"pc_media\secret.txt", Secret.Length));

        var run = _bench.Run("extract", toc, "--filter", "*", "--out", _bench.File("out"), "--json");

        string copy = _bench.File("out/stolen.txt");
        Assert.False(File.Exists(copy), "A file outside the group's folder was copied out: " + (File.Exists(copy) ? File.ReadAllText(copy) : ""));
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
    }

    // Expected: a material library outside the model's folder is not read, as for the same file converted to .v3m
    // (ModelConversions.Companions keeps names inside the folder).
    [Theory]
    [InlineData("absolute", "rfg")]
    [InlineData("parents", "rfg")]
    [InlineData("absolute", "v3m")]
    [InlineData("parents", "v3m")]
    public void An_obj_cannot_read_a_material_library_outside_its_folder(string how, string target)
    {
        string library = _bench.Write("private/outside.mtl", "newmtl wall\nmap_Kd stolen_name.tga\n"u8.ToArray());
        string named = how == "absolute" ? library.Replace('\\', '/') : "../private/outside.mtl";
        string obj = _bench.Write("in/box.obj", Encoding.ASCII.GetBytes(
            $"mtllib {named}\no box\nv 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\nvt 0 0\nvt 1 0\nvt 0 1\nusemtl wall\nf 1/1 3/3 2/2\nf 1/1 2/2 4/3\nf 1/1 4/2 3/3\nf 2/1 3/2 4/3\n"));

        var run = _bench.Run("convert", obj, "--to", target, "--out", _bench.File("out") + "/", "--json");

        Assert.True(run.ExitCode == ExitCodes.Success, run.Error + run.Output);
        string written = Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(_bench.File("out"), "*." + target).Single()));
        Assert.DoesNotContain("stolen_name", written, StringComparison.Ordinal);
    }
}
