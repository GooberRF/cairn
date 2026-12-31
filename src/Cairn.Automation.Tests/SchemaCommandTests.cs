using Cairn.Atx.Schema;
using Cairn.Tbl.Schema;

namespace Cairn.Automation.Tests;

/// <summary><c>schema</c>: the tables and what they hold.</summary>
public sealed class SchemaCommandTests
{
    private static JsonObject Json(params string[] args) => Workbench.Cli(["schema", .. args, "--json", "--max-chars", "10000000"]).Json;

    private static int Count(IEnumerable<TblFieldSchema> fields) => fields.Sum(f => 1 + Count(f.Children));

    [Fact]
    public void Without_a_table_every_table_is_listed()
    {
        var json = Json();
        Assert.Equal(TblSchemaSet.Default.Tables.Select(t => t.ToString()).Order(StringComparer.OrdinalIgnoreCase), json["tables"]!.AsArray().Select(t => t!["table"]!.ToString()));
        Assert.Contains("weapons.tbl", Workbench.Cli(["schema"]).Output);
        Assert.Equal("weapons.tbl", Assert.Single(Json("--filter", "weapons*")["tables"]!.AsArray())!["table"]!.ToString());
    }

    [Fact]
    public void Every_listed_table_can_be_asked_for_and_loses_nothing()
    {
        foreach (var table in TblSchemaSet.Default.Tables)
        {
            var json = Json(table.ToString());
            Assert.Equal(table.Title, json["title"]!.ToString());
            Assert.Equal(table.Sections.Length, json["sections"]!.AsArray().Count);
            int expected = table.Sections.Sum(s => Count(s.Fields) + s.Columns.Length + (s.MatrixHeader is null ? 0 : 1) + (s.MatrixCell is null ? 0 : 1));
            Assert.Equal(expected, json["fields"]!.AsArray().Count);
            Assert.Equal(expected, json["total"]!.GetValue<int>());
            Assert.Equal(ExitCodes.Success, Workbench.Cli(["schema", table.ToString()]).ExitCode);
        }
    }

    [Fact]
    public void Fields_come_in_reading_order_with_their_types()
    {
        var schema = TblSchemaSet.Default.Find("weapons.tbl")!;
        var section = schema.FindSection("#Primary Weapons")!;
        var fields = Json("weapons.tbl")["fields"]!.AsArray().Where(f => f!["section"]!.ToString() == section.Name).ToList();
        Assert.Equal(section.Fields.Select(f => f.Name), fields.Where(f => f!["level"] is null).Select(f => f!["name"]!.ToString()));
        var name = fields[0]!;
        Assert.Equal("$Name:", name["name"]!.ToString());
        Assert.True(name["required"]!.GetValue<bool>());
        // the fields under $Glow follow it
        int glow = fields.FindIndex(f => f!["name"]!.ToString() == "$Glow:");
        Assert.Equal("bool", fields[glow]!["type"]!.ToString());
        Assert.Equal("+Inner Radius:", fields[glow + 1]!["name"]!.ToString());
        Assert.Equal(1, fields[glow + 1]!["level"]!.GetValue<int>());

        string text = Workbench.Cli(["schema", "WEAPONS", "--filter", "$Glow"]).Output;
        Assert.StartsWith("weapons.tbl: ", text);
        Assert.Contains("\n  $Glow:  bool", text);
        // with the fields under it
        Assert.Contains("\n    +Inner Radius:  ", text);
        Assert.Equal("$Glow:", fields[glow + 1]!["under"]!.ToString());
        Assert.DoesNotContain("$Velocity:", text);
    }

    [Fact]
    public void Animated_textures_are_listed_and_explained()
    {
        Assert.Equal("atx", Assert.Single(Json()["formats"]!.AsArray())!["format"]!.ToString());
        Assert.Contains("\natx  ", Workbench.Cli(["schema"]).Output);
        Assert.Null(Json("--filter", "weapons*")["formats"]);

        var json = Json("atx");
        var fields = json["fields"]!.AsArray();
        Assert.Equal(AtxSchema.Keys.Count, fields.Count);
        Assert.Equal(fields.Count, json["total"]!.GetValue<int>());
        Assert.Equal(["[header]", "[render]", "[normal]", "[glow]", "[specular]", "[height]", "[detail]", "[[frame]]"], json["sections"]!.AsArray().Select(s => s!["name"]!.ToString()));
        JsonNode Field(string name, string? section = null) => fields.First(f => f!["name"]!.ToString() == name && (section is null || f["section"]!.ToString() == section))!;
        Assert.Contains("4 Random (Alpine Faction 1.6.0)", Field("animation_mode")["values"]!.AsArray().Select(v => v!.ToString()));
        Assert.Equal(["repeat", "clamp", "mirror"], Field("wrap_u")["values"]!.AsArray().Select(v => v!.ToString()));
        Assert.Equal(("repeat", "1.6.0"), (Field("wrap_v")["default"]!.ToString(), Field("wrap_v")["alpineSince"]!.ToString()));
        Assert.Equal((-100.0, 100.0, "0"), (Field("scroll_u")["min"]!.GetValue<double>(), Field("scroll_u")["max"]!.GetValue<double>(), Field("scroll_u")["default"]!.ToString()));
        foreach (var (section, required, since) in ((string, bool, string)[])[("[detail]", true, "1.5.0"), ("[glow]", true, "1.6.0"), ("[specular]", false, "1.6.0")])
        {
            var texture = Field("texture", section);
            Assert.Equal((required, 31, since), (texture["required"]!.GetValue<bool>(), texture["maxLength"]!.GetValue<int>(), texture["alpineSince"]!.ToString()));
        }
        Assert.Equal(("color", "000000"), (Field("pulse_color")["type"]!.ToString(), Field("pulse_color")["default"]!.ToString()));

        Assert.Equal(AtxSchema.RenderKeys.Count, Json("x.ATX", "--filter", "[render]")["fields"]!.AsArray().Count);
        string text = Workbench.Cli(["schema", "atx", "--filter", "scroll_*"]).Output;
        Assert.StartsWith("atx: Animated texture (.atx)", text);
        Assert.Contains("\n  scroll_u  float, optional, min -100, max 100, default 0, Alpine Faction 1.6.0", text);
        Assert.DoesNotContain("wrap_u  ", text);
    }

    [Fact]
    public void An_unknown_table_is_an_error()
    {
        var run = Workbench.Cli(["schema", "nothing"]);
        Assert.Equal(ExitCodes.Failed, run.ExitCode);
        Assert.Contains("no schema for a table named 'nothing'", run.Error);
        Assert.Empty(run.Output);
    }

    [Fact]
    public void A_long_schema_is_cut_at_the_end_and_can_be_narrowed()
    {
        var json = Workbench.Cli(["schema", "entity.tbl", "--json", "--max-chars", "8000"]).Json;
        Assert.True(json["truncated"]!.GetValue<bool>());
        Assert.Contains("--filter", json["hint"]!.ToString());
        Assert.Equal(TblSchemaSet.Default.Find("entity.tbl")!.Sections.Length, json["sections"]!.AsArray().Count);
    }
}
