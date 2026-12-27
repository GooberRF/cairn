#if CAIRN_MODULE_RFA
using Cairn.Rfa.Linting;
using RuleInfo = Cairn.Automation.Findings.RuleInfo;

namespace Cairn.Automation.Handlers;

/// <summary>The animation module's problems and rules as findings and rules of the program, for clips and meshes.</summary>
internal static class RfaFindings
{
    /// <summary>One problem as a finding.</summary>
    /// <param name="problem">What the linter reported.</param>
    /// <param name="readOnly">True for a format that is only read and converted: the repairs that would change the file are left out, as in the window.</param>
    public static Finding From(Diagnostic problem, bool readOnly) => new(problem.Code, Severities.From(problem.Severity), problem.Message)
    {
        Help = problem.Help,
        Location = Where(problem.Location),
        Fixes = readOnly ? [] : [.. Edits(problem)
            .Select((f, i) => new FindingFix(i.ToString(System.Globalization.CultureInfo.InvariantCulture), f.Title))],
        Manual = [.. problem.QuickFixes.Select(f => ByHand(f, readOnly)).OfType<string>()],
    };

    /// <summary>The repair at this place among a finding's <see cref="Finding.Fixes"/>.</summary>
    public static QuickFix Repair(Diagnostic problem, int fix) => Edits(problem).ElementAt(fix);

    // the others open a dialog
    private static IEnumerable<QuickFix> Edits(Diagnostic problem) => problem.QuickFixes.Where(f => f.Kind == QuickFixKind.Edit);

    /// <summary>A rule for the <c>rules</c> command, with what the documentation says and what the rule needs.</summary>
    public static RuleInfo Rule(Cairn.Rfa.Linting.RuleInfo rule)
    {
        var documented = ReferenceRules.Find(rule.Code);
        string help = string.Join(' ', new[] { documented?.Meaning, documented?.Help, Needs(rule) }.Where(t => !string.IsNullOrEmpty(t)));
        return new RuleInfo(rule.Code, rule.Title, Severities.From(rule.Severity), help.Length == 0 ? null : help);
    }

    private static string? Needs(Cairn.Rfa.Linting.RuleInfo rule) => rule.Context switch
    {
        RuleContext.PreviewMesh => "Checked only when a mesh to play the clip on is found.",
        RuleContext.Tables => "Checked only when the game's tables and meshes are found.",
        RuleContext.Library => "Checked only against the clips and meshes found in the search folders and the game.",
        _ => null,
    };

    private static JsonObject? Where(DiagnosticLocation at) => at.Target switch
    {
        DiagnosticTarget.Bone => new JsonObject { ["bone"] = at.Bone },
        DiagnosticTarget.Key when at.Key is { } key => new JsonObject { ["bone"] = key.Bone, ["track"] = key.Kind.ToString().ToLowerInvariant(), ["key"] = key.Index },
        DiagnosticTarget.HeaderField => new JsonObject { ["field"] = at.Field },
        DiagnosticTarget.Morph => new JsonObject { ["part"] = "morph" },
        DiagnosticTarget.MeshNode => new JsonObject { ["node"] = at.MeshNode?.ToString() },
        _ => null,
    };

    private static string? ByHand(QuickFix fix, bool readOnly) => fix.Kind switch
    {
        QuickFixKind.PickPreviewMesh => "Choose another preview mesh.",
        QuickFixKind.ConformToSkeleton when !readOnly => fix.Payload is { Length: > 0 } mesh ? $"Conform the clip to the skeleton of {mesh}." : "Conform the clip to the skeleton of its mesh.",
        QuickFixKind.SaveAs => "Save the file under another name.",
        QuickFixKind.OpenSearchSettings => "Check the search folders and the game folder.",
        QuickFixKind.LocateFile when !readOnly => $"Locate the missing file: {fix.Payload}",
        QuickFixKind.MergeWithAtlas when !readOnly => "Merge the submeshes and combine their textures into an atlas.",
        _ => null,
    };
}
#endif
