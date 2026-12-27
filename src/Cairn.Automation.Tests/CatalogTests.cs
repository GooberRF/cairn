using Cairn.Automation.Commands;
using Cairn.Automation.Output;
using Cairn.Cli;

namespace Cairn.Automation.Tests;

/// <summary>The catalog's own rules, and the snapshots that keep the commands from changing by accident.</summary>
public sealed class CatalogTests
{
    /// <summary>Set to 1 to write the snapshots anew after an intended change; then look at the difference.</summary>
    private const string UpdateVariable = "CAIRN_UPDATE_SNAPSHOTS";

    public static TheoryData<string> Commands => [.. CommandCatalog.All.Select(c => c.Name)];

    [Fact]
    public void The_catalog_holds_every_command()
    {
        string[] expected = ["info", "list", "inspect", "check", "resolve", "read", "conversions", "write", "fix", "convert", "extract", "pack", "rules", "schema", "help"];
        Assert.Equal(expected, CommandCatalog.All.Select(c => c.Name));
        Assert.Equal(expected, CommandRegistry.All.Select(c => c.Name));
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void A_command_is_well_formed(string name)
    {
        var command = CommandCatalog.Find(name)!;
        Assert.InRange(command.Summary.Length, 1, CommandSpec.MaxSummary);
        Assert.Equal(command.AllArguments.Count(), command.AllArguments.Select(a => a.Name).Distinct().Count());
        foreach (var argument in command.AllArguments)
        {
            Assert.EndsWith(".", argument.Summary);
            Assert.Equal(argument.Type == ArgumentType.Choice, argument.Choices.Count > 0);
            if (argument.Default is null || argument.Type is not (ArgumentType.Integer or ArgumentType.Choice)) continue;
            // the defaults must pass the parser's own checks
            string[] line = [name, .. command.Arguments.Where(a => a.Positional).Select(_ => "x"), .. Required(command), $"--{argument.Name}={argument.Default}"];
            CommandLine.Parse(line);
        }
    }

    private static IEnumerable<string> Required(CommandSpec command) =>
        command.Arguments.Where(a => a.Required && !a.Positional).Select(a => $"--{a.Name}=x");

    [Fact]
    public void Help_json_is_as_recorded() => Matches("help.json", Workbench.Cli(["help", "--json"]).Json.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    [Fact]
    public void Help_is_as_recorded() => Matches("help.txt", Workbench.Cli(["help"]).Output);

    [Theory]
    [MemberData(nameof(Commands))]
    public void Help_of_a_command_is_as_recorded(string name) => Matches($"help-{name}.txt", Workbench.Cli(["help", name]).Output);

    [Fact]
    public void Help_is_never_cut_and_can_be_asked_for_in_other_ways()
    {
        string all = Workbench.Cli(["help", "--json"]).Output;
        Assert.Equal(all, Workbench.Cli(["help", "--json", "--max-chars", "1000"]).Output);
        Assert.Equal(all, Workbench.Cli(["--json"]).Output);
        string text = Workbench.Cli(["help"]).Output;
        Assert.Equal(text, Workbench.Cli([]).Output);
        Assert.Equal(text, Workbench.Cli(["--help"]).Output);
        Assert.Equal(Workbench.Cli(["help", "check"]).Output, Workbench.Cli(["check", "x", "--help"]).Output);
    }

    [Fact]
    public void Commands_that_are_not_built_yet_say_so()
    {
        foreach (var command in CommandRegistry.All.OfType<UnavailableCommand>())
        {
            var spec = CommandCatalog.Find(command.Name)!;
            string[] line = [spec.Name, .. spec.Arguments.Where(a => a.Positional && a.Required).Select(_ => "x"), .. Required(spec)];
            var run = Workbench.Cli(line);
            Assert.Equal(ExitCodes.Failed, run.ExitCode);
            Assert.Contains("not available in this build", run.Error);
            Assert.Empty(run.Output);
        }
    }

    [Fact]
    public void Reference_tables_are_read()
    {
        var rules = ReferenceRules.Parse("""
            **Errors** stop saving:

            | Code | Meaning |
            |---|---|
            | AB001 | One **bold** thing. |
            | AB002–AB004 | A range. |

            Text.

            | Code | Kind | Finding | What to do |
            |---|---|---|---|
            | CD001,CD003 | Warning | Two codes. | Do this. |

            | Codec | Other |
            |---|---|
            | EF001 | Not a rule table. |
            """);
        Assert.Equal(["AB001", "AB002", "AB003", "AB004", "CD001", "CD003"], rules.Keys.Order());
        Assert.Equal(new ReferenceRule("AB001", "One bold thing.", Severity.Error, null), rules["AB001"]);
        Assert.Equal(new ReferenceRule("CD003", "Two codes.", Severity.Warning, "Do this."), rules["CD003"]);
        Assert.Equal(Severity.Warning, ReferenceRules.Find("VPP009")!.Severity);
    }

    [Fact]
    public void Json_output_is_ascii_and_text_output_is_safe()
    {
        // é, a C1 control that starts a terminal sequence, and a character that turns the text around
        const string name = "caf\u00E9 \u009B31m \u202Egnp.exe 'x' <y>";
        string json = JsonOutput.Serialize(new JsonObject { ["name"] = name });
        Assert.True(System.Text.Ascii.IsValid(json));
        Assert.Contains("'x' <y>", json);
        Assert.Equal(name, JsonNode.Parse(json)!["name"]!.GetValue<string>());
        Assert.Equal("caf\u00E9 \\x9B31m \\u202Egnp.exe 'x' <y>", TextOutput.Clean(name));
    }

    private static void Matches(string file, string actual)
    {
        string path = Path.Combine(LocalPaths.RepositoryRoot!, "src", "Cairn.Automation.Tests", "Snapshots", file);
        actual = actual.ReplaceLineEndings("\n").TrimEnd('\n') + "\n";
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual.ReplaceLineEndings("\r\n"));
        }
        Assert.True(File.Exists(path), $"There is no snapshot {file}. Set {UpdateVariable}=1 to write it.");
        Assert.Equal(File.ReadAllText(path).ReplaceLineEndings("\n"), actual);
    }
}
