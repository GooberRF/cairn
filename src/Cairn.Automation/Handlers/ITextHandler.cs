namespace Cairn.Automation.Handlers;

/// <summary>A handler whose files are text (<see cref="FormatCapabilities.Text"/>).</summary>
public interface ITextHandler : IFormatHandler
{
    /// <summary>The file's text, decoded as the module's editor decodes it.</summary>
    /// <exception cref="Cairn.Formats.AssetFormatException">The file is larger than the module opens.</exception>
    TextContent ReadText(FileInput file);

    /// <summary>The bytes that save <paramref name="text"/>: in the encoding of the file it replaces, or as the module saves a new one.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="text">The whole text, with its line endings.</param>
    /// <param name="replaces">The file it is the new text of, or null for a new file.</param>
    EncodedText Encode(string name, string text, FileInput? replaces);
}

/// <summary>Text as it is saved.</summary>
/// <param name="Data">The bytes.</param>
/// <param name="Encoding">Their encoding, as <see cref="TextContent.Encoding"/> names it.</param>
/// <param name="Unencodable">The characters the encoding cannot hold. When there are any, the bytes do not say what the text says and must not be written.</param>
public sealed record EncodedText(byte[] Data, string Encoding, IReadOnlyList<char> Unencodable);

/// <summary>The text of a file.</summary>
/// <param name="Text">The text, without a byte-order mark.</param>
/// <param name="Encoding">How the bytes were decoded, as the module names it.</param>
/// <param name="NewLine">The line ending most lines have: "CRLF", "LF" or "CR".</param>
/// <param name="MixedNewLines">True when the file has more than one kind.</param>
/// <param name="Lines">
/// The lines without their endings, numbered from 1 as findings number them. Text that ends with a line ending has a
/// last, empty line.
/// </param>
public sealed record TextContent(string Text, string Encoding, string NewLine, bool MixedNewLines, IReadOnlyList<string> Lines)
{
    /// <summary>The characters of <see cref="NewLine"/>.</summary>
    public string NewLineText => NewLine switch { "LF" => "\n", "CR" => "\r", _ => "\r\n" };

    /// <summary>The facts that <c>read</c> and <c>inspect</c> both show.</summary>
    public void Describe(JsonObject json)
    {
        ArgumentNullException.ThrowIfNull(json);
        json["encoding"] = Encoding;
        json["newLine"] = NewLine;
        if (MixedNewLines) json["mixedNewLines"] = true;
    }
}
