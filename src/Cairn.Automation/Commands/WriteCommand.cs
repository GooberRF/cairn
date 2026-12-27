using System.Globalization;
using System.Text;
using Cairn.Automation.Writing;

namespace Cairn.Automation.Commands;

/// <summary><c>write</c>: new text for a table or an animated texture.</summary>
public sealed class WriteCommand : ICommand
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string Name => "write";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var arguments = context.Arguments;
        ChangeReport.RefuseEntries(context, Name);
        if (arguments.Has("text-file") == arguments.Has("edits")) throw AutomationException.Usage("Give the new text with --text-file or the changes with --edits, one of the two. Nothing was written.");

        var file = WriteGuard.For(context).Open(arguments.Path("path")!);
        if (context.Handlers.For(file.Original ?? FileInput.FromMemory(file.Path, [])) is not ITextHandler handler)
            throw AutomationException.Failed($"'{Path.GetFileName(file.Path)}' is not a table (.tbl) or an animated texture (.atx), so it has no text to write.");

        var was = file.Original is { } original ? handler.ReadText(original) : null;
        var old = was is null ? [] : LineEdits.Split(was.Text);
        IReadOnlyList<NewLine> lines;
        if (arguments.Path("text-file") is { } source) lines = LineEdits.Whole(old, ReadUtf8(source));
        else if (was is null) throw AutomationException.File($"'{JsonOutput.Path(file.Path)}' does not exist, so there is nothing to edit. Use --text-file to create it.");
        else lines = LineEdits.Apply(old, JsonNode.Parse(arguments.Required("edits")));

        // the text the file has already is those bytes already, however they are encoded
        string text = LineEdits.Join(old, lines, was?.NewLineText ?? "\r\n");
        var after = text == was?.Text ? file.Original! : FileInput.FromMemory(file.Path, Encode(handler, file, text));
        var before = file.Original is null ? [] : Finding.Attach(handler.Check(file.Original, context.Session), file.Original);
        var found = Finding.Attach(handler.Check(after, context.Session), after);
        var notes = handler.CheckNotes(after, found, context.Session);
        if (FindingChanges.Between(before, found).AddedErrors is { Count: > 0 } errors && !arguments.Flag("allow-errors"))
        {
            var result = new JsonObject { ["path"] = JsonOutput.Path(file.Path), ["sha256"] = file.Sha256 };
            ChangeReport.AddFindings(result, before, found);
            if (notes.Count > 0) result["notes"] = JsonOutput.Array(notes);
            throw new AutomationException(ExitCodes.Failed, string.Create(CultureInfo.InvariantCulture,
                $"The new text adds {errors.Count} {(errors.Count == 1 ? "error" : "errors")}. Nothing was written. Correct it, or add --allow-errors. {ChangeReport.Named(errors)}")) { Result = result };
        }

        var written = file.Save(after.ReadAll());
        return new CommandResult(ChangeReport.Create(handler, file, written, after, before, found, notes),ChangeReport.WriteText);
    }

    /// <summary>The text as the module saves it, once it is certain that the bytes say what the text says.</summary>
    private static byte[] Encode(ITextHandler handler, GuardedFile file, string text)
    {
        string name = Path.GetFileName(file.Path);
        // as the first character it would be saved as a byte-order mark
        if (text.StartsWith('\uFEFF')) throw AutomationException.Failed("The new text starts with a byte-order mark as a character of its own, which the game does not read. Nothing was written. Leave it out.");
        var encoded = handler.Encode(name, text, file.Original);
        if (encoded.Unencodable.Count > 0)
        {
            var lines = LineEdits.Split(text);
            var places = encoded.Unencodable.Select(c => string.Create(CultureInfo.InvariantCulture,
                $"'{c}' (U+{(int)c:X4}) on line {string.Join(", ", Enumerable.Range(1, lines.Count).Where(n => lines[n - 1].Text.Contains(c)).Take(5))}"));
            throw AutomationException.Failed($"'{name}' is {encoded.Encoding}, which cannot hold these characters: {string.Join("; ", places)}. Nothing was written. Use others in their place.");
        }
        // half of a character that takes two, or bytes that would be taken for another encoding
        var back = handler.ReadText(FileInput.FromMemory(file.Path, encoded.Data));
        var meant = LineEdits.Split(text);
        int wrong = Enumerable.Range(0, Math.Min(back.Lines.Count, meant.Count)).FirstOrDefault(i => back.Lines[i] != meant[i].Text, back.Lines.Count == meant.Count ? -1 : 0);
        if (wrong >= 0) throw AutomationException.Failed(string.Create(CultureInfo.InvariantCulture, $"Saved as {encoded.Encoding}, the new text would not read back the same: see line {wrong + 1}. Nothing was written. Use other characters there."));
        return encoded.Data;
    }

    private static string ReadUtf8(string path)
    {
        byte[] bytes = FileInput.FromDisk(path).ReadAll();
        int start = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        try { return Utf8.GetString(bytes, start, bytes.Length - start); }
        catch (DecoderFallbackException ex) { throw AutomationException.Failed($"'{JsonOutput.Path(path)}' is not UTF-8, which --text-file must be. Nothing was written.", ex); }
    }
}
