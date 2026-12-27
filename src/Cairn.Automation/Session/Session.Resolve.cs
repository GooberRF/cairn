using Cairn.Assets;

namespace Cairn.Automation.Sessions;

// The lookup of the resolve command.
public sealed partial class Session
{
    /// <summary>
    /// The asset lookup as a file in <paramref name="folder"/> sees it: that folder's loose files first, then the search
    /// folders and the game. Null for the lookup without a file.
    /// </summary>
    /// <exception cref="AutomationException">The folder does not exist (exit code 4).</exception>
    public AssetResolver ResolverForFolder(string? folder)
    {
        if (folder is null) return Resolver;
        if (!Directory.Exists(folder)) throw AutomationException.File($"The folder '{JsonOutput.Path(folder)}' does not exist.");
        return Resolver.WithDocumentFolder(folder);
    }
}
