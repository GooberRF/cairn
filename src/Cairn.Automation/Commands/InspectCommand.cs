namespace Cairn.Automation.Commands;

/// <summary><c>inspect</c>: what one file is.</summary>
public sealed class InspectCommand : ICommand
{
    public string Name => "inspect";

    public CommandResult Run(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var file = InputFiles.Open(context);
        var detail = Enum.Parse<DetailLevel>(context.Arguments.Required("detail"), ignoreCase: true);
        var handler = context.Handlers.For(file);
        var json = new JsonObject { ["name"] = file.Name };
        if (file.DiskPath is { } path) json["path"] = JsonOutput.Path(path);
        if (file.ArchivePath is { } archive) json["archive"] = JsonOutput.Path(archive);
        json["format"] = handler?.Id;
        json["type"] = FileFacts.TypeName(file, handler);
        json["size"] = file.Size;
        json["sha256"] = file.Sha256();
        if (handler is not null)
        {
            json["details"] = handler.Inspect(file, context.Session, detail);
        }
        else
        {
            // no handler takes the file: what the packfile list says about it is still worth having
            json["details"] = FileFacts.Sheet(file, context.Session)
                ?? throw AutomationException.Failed($"Nothing in this build reads '{file.Name}'.");
        }
        return new CommandResult(json);
    }
}
