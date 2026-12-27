using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Cairn.Assets;
using Cairn.Ui.Documents;
using Cairn.Ui.Services;
using Cairn.Workspace;

namespace Cairn.Ui.Modules;

/// <summary>A feature module hosted by the Cairn shell (ATX, RFA, VFX). Registered statically by the shell.</summary>
public interface IModule
{
    /// <summary>Short lower-case id ("atx", "rfa", "vfx"); also the prefix of the module's settings keys.</summary>
    string Id { get; }
    /// <summary>Name shown in menus and settings.</summary>
    string DisplayName { get; }
    /// <summary>Called once, on the UI thread, before the main window is shown.</summary>
    void Initialize(IShellContext shell);
    /// <summary>The document kinds this module opens and creates.</summary>
    IReadOnlyList<IDocumentKind> DocumentKinds { get; }
    /// <summary>Importers for non-native files (glTF, ...).</summary>
    IReadOnlyList<IFileImporter> Importers { get; }
    /// <summary>Menu items placed in the shell's menus.</summary>
    IReadOnlyList<MenuContribution> Menus { get; }
    /// <summary>Elements placed on the shell's toolbar.</summary>
    IReadOnlyList<ToolbarContribution> ToolbarItems { get; }
    /// <summary>Keyboard shortcuts (also listed in the help's shortcut table).</summary>
    IReadOnlyList<ShortcutInfo> Shortcuts { get; }
    /// <summary>Left and bottom pane tabs.</summary>
    IReadOnlyList<PanelContribution> Panels { get; }
    /// <summary>Pages shown after the shell's General page in the settings dialog.</summary>
    IReadOnlyList<ISettingsPage> SettingsPages { get; }
    /// <summary>Help topics listed in the Help menu.</summary>
    IReadOnlyList<HelpTopic> HelpTopics { get; }
    /// <summary>Resource dictionaries (data templates, styles) merged after the theme dictionaries.</summary>
    IReadOnlyList<ResourceDictionary> Resources { get; }
    /// <summary>Receives the unknown <c>--name value</c> switches of a diagnostic run.</summary>
    void ApplyDiagnosticOptions(IReadOnlyDictionary<string, string> options);
    /// <summary>Called once when the app exits, after the documents are closed.</summary>
    void OnShutdown();
}

/// <summary>An <see cref="IModule"/> with empty defaults for everything but <see cref="Id"/> and <see cref="DisplayName"/>.</summary>
public abstract class ModuleBase : IModule
{
    /// <inheritdoc/>
    public abstract string Id { get; }
    /// <inheritdoc/>
    public abstract string DisplayName { get; }
    /// <summary>The shell, once <see cref="Initialize"/> has run.</summary>
    protected IShellContext Shell { get; private set; } = null!;
    /// <summary>Stores <paramref name="shell"/> in <see cref="Shell"/>; overrides call the base first.</summary>
    public virtual void Initialize(IShellContext shell) => Shell = shell ?? throw new ArgumentNullException(nameof(shell));
    /// <inheritdoc/>
    public virtual IReadOnlyList<IDocumentKind> DocumentKinds => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<IFileImporter> Importers => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<MenuContribution> Menus => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<ToolbarContribution> ToolbarItems => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<ShortcutInfo> Shortcuts => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<PanelContribution> Panels => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<ISettingsPage> SettingsPages => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<HelpTopic> HelpTopics => [];
    /// <inheritdoc/>
    public virtual IReadOnlyList<ResourceDictionary> Resources => [];
    /// <inheritdoc/>
    public virtual void ApplyDiagnosticOptions(IReadOnlyDictionary<string, string> options) { }
    /// <inheritdoc/>
    public virtual void OnShutdown() { }
}

/// <summary>A kind of document a module opens: its extensions, filter, and factories.</summary>
public interface IDocumentKind
{
    /// <summary>"atx", "rfa.clip", "rfa.mesh", "vfx": also the recovery kind and the ProgID suffix.</summary>
    string Id { get; }
    /// <summary>Friendly name ("Animated texture").</summary>
    string DisplayName { get; }
    /// <summary>Lower case with the dot; the first is the default save extension.</summary>
    IReadOnlyList<string> Extensions { get; }
    /// <summary>Win32 filter ("Animated textures (*.atx)|*.atx").</summary>
    string FileFilter { get; }
    /// <summary>True when File &gt; New lists this kind.</summary>
    bool CanCreateNew { get; }
    /// <summary>File &gt; New: may show a dialog; null when cancelled.</summary>
    IDocument? CreateNew();
    /// <summary>Opens a file. Throws <c>AssetFormatException</c> or <see cref="IOException"/>; the shell reports.</summary>
    IDocument Open(string path);
    /// <summary>Opens an archive entry: read-only origin described by <paramref name="originText"/>, so Save becomes Save As.</summary>
    IDocument OpenBytes(byte[] bytes, string displayName, string originText);
    /// <summary>
    /// Opens the archive entry at <paramref name="location"/> (what <see cref="IShellContext.OpenLocation"/> calls for an
    /// entry of a packfile). A kind whose documents refer to other files can keep the location to look in that packfile
    /// first; the default is <see cref="OpenBytes"/>.
    /// </summary>
    IDocument OpenEntry(AssetLocation location, byte[] bytes, string originText) => OpenBytes(bytes, location.ResolvedName, originText);
    /// <summary>
    /// How strongly this kind takes the file <paramref name="name"/> holding <paramref name="data"/> (the whole file, or
    /// the start of a very large one), asked only when several kinds take the same extension (<see cref="ContentClaims"/>):
    /// <see cref="ContentClaims.NotMine"/> for another kind's content; the highest claim opens the file. The default,
    /// <see cref="ContentClaims.ByName"/>, keeps the choice by name. Any thread; cheap; never throws for bad data.
    /// </summary>
    int Claim(string name, ReadOnlySpan<byte> data) => ContentClaims.ByName;
    /// <summary>
    /// Rebuilds a document from a recovery snapshot of this kind. Throw <see cref="OperationCanceledException"/> when the
    /// user chose to discard it in the kind's own prompt: the shell then deletes the snapshot quietly.
    /// </summary>
    IDocument Restore(RecoverySnapshot snapshot);
    /// <summary>Friendly type name written with the file association.</summary>
    string AssociationDescription { get; }
}

/// <summary>Imports a non-native file (.gltf/.glb, .vbm) by opening documents through <see cref="IShellContext.AddDocument"/>.</summary>
public interface IFileImporter
{
    /// <summary>Menu text ("glTF as effect").</summary>
    string DisplayName { get; }
    /// <summary>Lower case with the dot.</summary>
    IReadOnlyList<string> Extensions { get; }
    /// <summary>Win32 filter.</summary>
    string FileFilter { get; }
    /// <summary>0 = cannot import; higher = more confident. The shell picks the highest and asks on a tie.</summary>
    int Probe(string path);
    /// <summary>Imports <paramref name="path"/>; may show dialogs.</summary>
    void Import(string path);
}

/// <summary>Where a <see cref="MenuContribution"/> goes. <see cref="TopLevel"/> menus sit between Edit and View.</summary>
public enum MenuSlot { TopLevel, FileNew, FileImport, FileExport, Edit, View, Tools, Help }

/// <summary>A menu item or separator built by a module with its own DataContext.</summary>
/// <param name="Slot">Which menu it joins.</param>
/// <param name="Order">Sort key within the slot.</param>
/// <param name="Item">A <see cref="MenuItem"/> or <see cref="Separator"/>.</param>
/// <param name="IsVisibleFor">Null = always visible; otherwise re-evaluated when the active document changes.</param>
public sealed record MenuContribution(MenuSlot Slot, int Order, Control Item, Func<IDocument?, bool>? IsVisibleFor = null);

/// <summary>A toolbar element; visibility as for <see cref="MenuContribution"/>.</summary>
public sealed record ToolbarContribution(int Order, FrameworkElement Element, Func<IDocument?, bool>? IsVisibleFor = null);

/// <summary>
/// A keyboard shortcut. The shell installs its own plus those whose <paramref name="AppliesTo"/> accepts the
/// active document, re-installing on activation, so two modules may share a gesture. Shortcuts without
/// modifiers (and clipboard/undo gestures) are skipped while a text input has focus unless <paramref name="AllowInTextInput"/>.
/// </summary>
/// <param name="Category">Group in the shortcut table.</param>
/// <param name="Description">What it does.</param>
/// <param name="Key">The key.</param>
/// <param name="Modifiers">The modifiers.</param>
/// <param name="Command">The command executed.</param>
/// <param name="AppliesTo">Null = always installed.</param>
/// <param name="AllowInTextInput">True to fire even while a text box has focus.</param>
public sealed record ShortcutInfo(string Category, string Description, Key Key, ModifierKeys Modifiers, ICommand Command,
    Func<IDocument?, bool>? AppliesTo = null, bool AllowInTextInput = false);

/// <summary>Which pane a <see cref="PanelContribution"/> lives in.</summary>
public enum PanelSide { Left, Bottom }

/// <summary>A pane tab.</summary>
/// <param name="Id">Stable id (persisted selection).</param>
/// <param name="Title">Tab header.</param>
/// <param name="Side">Left or bottom pane.</param>
/// <param name="Order">Sort key within the pane.</param>
/// <param name="Content">For the active document: a view model (templated through the module's resources) or a
/// <see cref="FrameworkElement"/>; null hides the tab. Left panels usually ignore the document.</param>
/// <param name="Exclusive">
/// When true and this panel has content for the active document, its pane shows only the exclusive panels that have
/// content (e.g. a packfile's type filter replaces the asset libraries while a packfile is active). Return null from
/// <paramref name="Content"/> for documents the panel does not belong to, so other documents keep the usual panels.
/// </param>
public sealed record PanelContribution(string Id, string Title, PanelSide Side, int Order, Func<IDocument?, object?> Content, bool Exclusive = false);

/// <summary>A page of the settings dialog.</summary>
public interface ISettingsPage
{
    /// <summary>Page title (also the id <see cref="IShellContext.ShowSettings"/> takes).</summary>
    string Title { get; }
    /// <summary>The page's view.</summary>
    FrameworkElement View { get; }
    /// <summary>Reads the settings into the page each time the dialog opens.</summary>
    void Load();
    /// <summary>Writes the page back when the dialog is accepted.</summary>
    void Commit();
}

/// <summary>A help topic; <paramref name="Build"/> creates its document when shown.</summary>
public sealed record HelpTopic(string Id, string Title, Func<FlowDocument> Build);

/// <summary>What the shell offers modules and documents.</summary>
public interface IShellContext
{
    /// <summary>The UI thread's dispatcher.</summary>
    Dispatcher Dispatcher { get; }
    /// <summary>The main window.</summary>
    Window MainWindow { get; }
    /// <summary>Generic pickers and prompts (owner = the main window).</summary>
    IDialogService Dialogs { get; }
    /// <summary>App settings; modules use <see cref="AppSettings.Values"/> keys prefixed "&lt;moduleId&gt;." (see <see cref="ModuleSettings"/>).</summary>
    AppSettings Settings { get; }
    /// <summary>The theme service.</summary>
    ThemeService Theme { get; }
    /// <summary>Shared game-data resolver (game directory + search folders).</summary>
    AssetHost Assets { get; }
    /// <summary>True during <c>--screenshot</c>/<c>--selftest</c> runs: no prompts, no settings writes.</summary>
    bool IsDiagnosticRun { get; }
    /// <summary>Open documents in tab order.</summary>
    IReadOnlyList<IDocument> Documents { get; }
    /// <summary>The selected document, or null.</summary>
    IDocument? ActiveDocument { get; }
    /// <summary>Raised when <see cref="ActiveDocument"/> changes.</summary>
    event EventHandler? ActiveDocumentChanged;
    /// <summary>Raised when documents are added or removed.</summary>
    event EventHandler? DocumentsChanged;
    /// <summary>Adds a tab for <paramref name="document"/>.</summary>
    void AddDocument(IDocument document, bool activate = true);
    /// <summary>Selects <paramref name="document"/>'s tab.</summary>
    void Activate(IDocument document);
    /// <summary>Opens by extension through the kinds (by content when several take it: <see cref="ContentClaims"/>), else the importers. False when nothing opened.</summary>
    bool OpenFile(string path);
    /// <summary>Loose file: <see cref="OpenFile"/>; archive entry: the kind's <see cref="IDocumentKind.OpenEntry"/> (chosen as <see cref="OpenFile"/> does).</summary>
    bool OpenLocation(AssetLocation location);
    /// <summary>Save, or Save As when the document has no path or is read-only. False when cancelled or failed.</summary>
    bool Save(IDocument document);
    /// <summary>Save As. False when cancelled or failed.</summary>
    bool SaveAs(IDocument document);
    /// <summary>Closes the tab, prompting when dirty. False when cancelled.</summary>
    bool Close(IDocument document);
    /// <summary>Shows a transient message in the status bar.</summary>
    void ShowStatus(string message);
    /// <summary>Re-queries every command's CanExecute and re-evaluates contribution visibility.</summary>
    void RefreshCommands();
    /// <summary>Opens the help window at a topic id.</summary>
    void ShowHelp(string topicId);
    /// <summary>Opens the settings dialog, optionally at a page title.</summary>
    void ShowSettings(string? pageTitle = null);
    /// <summary>
    /// The loaded modules in load order, so a module can find optional services another module offers
    /// (for example an <see cref="IAssetPreviewProvider"/>). Empty for hosts that do not list them.
    /// </summary>
    IReadOnlyList<IModule> Modules => [];
    /// <summary>
    /// Brings the pane tab <paramref name="panelId"/> (a <see cref="PanelContribution.Id"/>) forward and shows its pane
    /// when it was hidden. False when no such tab is showing for the active document. Hosts without panes do nothing.
    /// </summary>
    bool ShowPanel(string panelId) => false;
}

/// <summary>
/// Optional: implemented by a module class to describe any file the way its own details pane does (type, size,
/// dimensions, frames, references...). Callers find it through <see cref="IShellContext.Modules"/>.
/// </summary>
public interface IAssetFactsProvider
{
    /// <summary>
    /// Rows about the file <paramref name="name"/> (contents read through <paramref name="open"/>, within limits), each
    /// with a section ("Image", "Mesh"...), a label, a value and whether it is worth flagging. Any thread; never throws
    /// for unreadable or malformed contents (it says so in a row instead).
    /// </summary>
    IReadOnlyList<(string Section, string Label, string Value, bool Flagged)> Describe(string name, Func<Stream> open, long size);
}

/// <summary>
/// Optional: implemented by a module class that knows which other files came with a loose file on disk, for example
/// the packfile module for the work copies it extracts (a work copy's siblings are the rest of its packfile). Callers
/// find it through <see cref="IShellContext.Modules"/>.
/// </summary>
public interface IAssetSiblingsProvider
{
    /// <summary>The files that came with the file at <paramref name="path"/>, or null when this module does not know it. UI thread.</summary>
    IAssetSiblings? SiblingsFor(string path);
}

/// <summary>
/// Optional: implemented by a module class that opens archive entries in tabs from temporary work copies on disk (the
/// packfile module's "Open in Cairn"). The shell asks it so the Recent list never records a temporary path: a work copy
/// is recorded as its archive entry instead and reopened through <see cref="OpenArchiveEntry"/>.
/// </summary>
public interface IWorkCopyProvider
{
    /// <summary>True when <paramref name="path"/> lies in this module's temporary work area (whether or not it still exists). Cheap; no I/O beyond path checks.</summary>
    bool IsWorkCopy(string path);
    /// <summary>The archive and entry the work copy at <paramref name="path"/> was extracted from, or null when unknown (for example a packfile never saved). UI thread.</summary>
    (string ArchivePath, string EntryName)? ArchiveEntryOf(string path);
    /// <summary>True when this module reopens entries of the archive at <paramref name="archivePath"/> (decided by its name).</summary>
    bool CanOpenArchive(string archivePath);
    /// <summary>
    /// Opens <paramref name="entryName"/> of the archive at <paramref name="archivePath"/> in a tab the way "Open in Cairn"
    /// does (the archive opens too, so saving the tab can update it). False, after telling the user, when the archive or
    /// the entry is gone or cannot be read. UI thread; the entry's tab may appear a moment after this returns.
    /// </summary>
    bool OpenArchiveEntry(string archivePath, string entryName);
}

/// <summary>
/// Optional: implemented by a module class that turns a file of another type into its own documents, for example the
/// animated textures module making frame images plus an .atx out of a .vbm. Another module offers the conversion (a
/// "Convert to ATX..." command) by finding a converter through <see cref="IShellContext.Modules"/>, so neither module
/// references the other.
/// </summary>
public interface IAssetConverter
{
    /// <summary>True when this module converts files named like <paramref name="sourceName"/> to <paramref name="targetExtension"/> (".atx"). Cheap; no I/O.</summary>
    bool CanConvert(string sourceName, string targetExtension);

    /// <summary>
    /// Converts <paramref name="request"/> (interactive requests show the module's own dialog) and opens the result in a
    /// tab when it is a document Cairn opens. UI thread. Returns the path (or packfile entry name) of the main file
    /// written, or null when the user cancelled or it failed (the converter has told the user why).
    /// </summary>
    Task<string?> ConvertAsync(AssetConversionRequest request);

    /// <summary>
    /// What this module makes from files named like <paramref name="sourceName"/>, as File › Convert to… and a packfile
    /// entry's Convert to submenu list it (none by default). Every target listed passes <see cref="CanConvert"/>. Cheap;
    /// no I/O (decided by the name, usually the extension).
    /// </summary>
    IReadOnlyList<ConversionTarget> TargetsFor(string sourceName) => [];

    /// <summary>
    /// <see cref="TargetsFor(string)"/> when the start of the file is known: a module whose targets depend on what a file
    /// of the name holds (an <c>.rfa</c> from Red Faction II rather than Red Faction) looks at <paramref name="head"/>, its
    /// first bytes (at least its signature and version, usually 16 bytes; empty when not known). By default the name
    /// alone decides. A module that shares an extension with another (<see cref="ContentClaims"/>) lists no targets for
    /// a file that is not its own, and asks for the whole file with <see cref="HeadLengthFor"/>. Cheap; no I/O.
    /// </summary>
    IReadOnlyList<ConversionTarget> TargetsFor(string sourceName, ReadOnlySpan<byte> head) => TargetsFor(sourceName);

    /// <summary>
    /// How many leading bytes <see cref="TargetsFor(string, ReadOnlySpan{byte})"/> needs for a file named like
    /// <paramref name="sourceName"/>: <see cref="ContentClaims.DefaultHeadLength"/> by default, <see cref="ContentClaims.WholeFile"/>
    /// when the whole content decides. A packfile entry's Convert to submenu reads that much (up to
    /// <see cref="ContentClaims.MaxBytes"/>); a tab gives its <see cref="IDocumentContent.ContentHead"/>. Cheap; no I/O.
    /// </summary>
    int HeadLengthFor(string sourceName) => ContentClaims.DefaultHeadLength;
}

/// <summary>A file type an <see cref="IAssetConverter"/> makes, as the Convert to submenus list it.</summary>
/// <param name="Extension">The <see cref="AssetConversionRequest.TargetExtension"/> it is asked for, lower case with the dot (".gltf").</param>
/// <param name="DisplayName">Menu text without an access key ("glTF (.gltf + .bin)").</param>
/// <param name="ToolTip">What the conversion makes, and anything it asks first.</param>
/// <param name="Lossy">True when the output cannot hold everything the source does (the menu adds "(lossy)").</param>
public sealed record ConversionTarget(string Extension, string DisplayName, string ToolTip, bool Lossy)
{
    /// <summary>The target a module's Core describes (the command-line program lists the same ones).</summary>
    public static ConversionTarget From(Cairn.Formats.ConversionTargetInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return new(info.Extension, info.Title, info.Description, info.Lossy);
    }
}

/// <summary>
/// Optional: implemented by a document so the shell can hand its content to an <see cref="IAssetConverter"/>
/// (File › Convert to…). Documents without it get no Convert to submenu.
/// </summary>
public interface IDocumentContent
{
    /// <summary>The file name the content goes by, with its extension ("fire.vbm"); what the outputs are named after.</summary>
    string FileName { get; }

    /// <summary>
    /// The content as file bytes, unsaved edits included (for a tab that shows another format's file, such as a PS2
    /// mesh, the file it shows). UI thread. Throws <see cref="InvalidOperationException"/> or
    /// <c>AssetFormatException</c> with a message for the user when it has nothing to give.
    /// </summary>
    byte[] CurrentBytes();

    /// <summary>The packfile the content is an entry of when the tab was opened from it directly (not through a work copy), or null.</summary>
    string? ArchivePath => null;

    /// <summary>
    /// The first bytes of the content (see <see cref="IAssetConverter.TargetsFor(string, ReadOnlySpan{byte})"/>), or empty when
    /// the tab does not say: as many as the converters' <see cref="IAssetConverter.HeadLengthFor"/> asks for the file name
    /// (the whole file, as opened, for a type whose content decides). Cheap; UI thread.
    /// </summary>
    ReadOnlyMemory<byte> ContentHead => ReadOnlyMemory<byte>.Empty;
}

/// <summary>What <see cref="IAssetConverter.ConvertAsync"/> converts.</summary>
/// <param name="FileName">The source's file name (no path), which the outputs are named after.</param>
/// <param name="Bytes">The source's contents as they are now (unsaved edits included).</param>
/// <param name="TargetExtension">What to make (".atx").</param>
public sealed record AssetConversionRequest(string FileName, byte[] Bytes, string TargetExtension)
{
    /// <summary>The loose file the bytes belong to (its folder is the default output folder), or null.</summary>
    public string? FilePath { get; init; }
    /// <summary>The packfile the source is an entry of, or null.</summary>
    public string? ArchivePath { get; init; }
    /// <summary>False to convert without a dialog, with the defaults and <see cref="OutputFolder"/> (self-tests, batch use).</summary>
    public bool Interactive { get; init; } = true;
    /// <summary>Where the outputs go; null lets the converter choose (the dialog's default folder).</summary>
    public string? OutputFolder { get; init; }
    /// <summary>
    /// The tab the bytes come from (File › Convert to…), or null for a packfile entry that is not open in a tab. A
    /// converter that works on its own open documents may use the tab as it is (its selection, its preview mesh).
    /// </summary>
    public IDocument? Document { get; init; }
    /// <summary>
    /// Adds files to the open packfile the source belongs to (<see cref="ArchivePath"/>) as ONE undo step with the given
    /// label; an entry of the same name is replaced when the flag is true, else the file gets a free name. Returns the
    /// names used, or null (after telling the user) when it could not. Null when the source is in no open packfile, so
    /// "into the packfile" is not offered.
    /// </summary>
    public Func<string, IReadOnlyList<(string Name, byte[] Bytes)>, bool, IReadOnlyList<string>?>? AddToArchive { get; init; }
    /// <summary>Every entry name of that packfile (to ask before replacing one); empty when unknown.</summary>
    public IReadOnlyList<string> ArchiveEntryNames { get; init; } = [];
    /// <summary>
    /// Reads another entry of that packfile by name (a PS2 mesh's exporter twin, a level's textures), or null when there
    /// is none or it cannot be read. Null when the packfile is unknown. Any thread.
    /// </summary>
    public Func<string, byte[]?>? ReadSibling { get; init; }
}

/// <summary>One entry of a Convert to submenu: the module, its converter and the target.</summary>
/// <param name="Module">The module offering it (its <see cref="IModule.DisplayName"/> heads the group).</param>
/// <param name="Converter">The module's converter.</param>
/// <param name="Target">What it makes.</param>
public sealed record ConversionChoice(IModule Module, IAssetConverter Converter, ConversionTarget Target);

/// <summary>
/// The Convert to submenus (File › Convert to… for the active tab, a packfile entry's context menu): the targets every
/// module offers for a file, the request for a tab, and the menu items.
/// </summary>
public static class AssetConversions
{
    /// <summary>What a lossy target's menu text ends with.</summary>
    public const string LossyMarker = " (lossy)";

    /// <summary>
    /// Every target the modules offer for <paramref name="sourceName"/>, grouped by module in load order. A converter that
    /// throws, or lists a target its <see cref="IAssetConverter.CanConvert"/> refuses, adds nothing; a module lists each
    /// extension once.
    /// </summary>
    public static IReadOnlyList<ConversionChoice> TargetsFor(IEnumerable<IModule> modules, string sourceName) => TargetsFor(modules, sourceName, []);

    /// <summary>
    /// <see cref="TargetsFor(IEnumerable{IModule}, string)"/> with the start of the file, for the modules whose targets depend
    /// on the content (see <see cref="IAssetConverter.TargetsFor(string, ReadOnlySpan{byte})"/>).
    /// </summary>
    public static IReadOnlyList<ConversionChoice> TargetsFor(IEnumerable<IModule> modules, string sourceName, ReadOnlySpan<byte> head)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var choices = new List<ConversionChoice>();
        if (string.IsNullOrWhiteSpace(sourceName)) return choices;
        foreach (var module in modules)
        {
            if (module is not IAssetConverter converter) continue;
            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var target in converter.TargetsFor(sourceName, head))
                    if (target is not null && seen.Add(target.Extension) && converter.CanConvert(sourceName, target.Extension))
                        choices.Add(new ConversionChoice(module, converter, target));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { }
        }
        return choices;
    }

    /// <summary>The menu text of <paramref name="target"/>: its name, "(lossy)" when lossy, and an ellipsis (the converter asks first).</summary>
    public static string MenuText(ConversionTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.DisplayName.Replace("_", "__", StringComparison.Ordinal) + (target.Lossy ? LossyMarker : string.Empty) + "…";
    }

    /// <summary>
    /// The file name a tab's content goes by: <see cref="IDocumentContent.FileName"/> for a work copy of a packfile entry
    /// its entry name, or null when the tab has no <see cref="IDocumentContent"/>. UI thread.
    /// </summary>
    public static string? SourceNameOf(IShellContext shell, IDocument? document)
    {
        ArgumentNullException.ThrowIfNull(shell);
        if (document is not IDocumentContent content) return null;
        if (document.FilePath is { } path && WorkCopyEntry(shell, path) is { } entry) return entry.EntryName;
        try { return content.FileName; }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>The targets for the tab <paramref name="document"/> (none without <see cref="IDocumentContent"/>). UI thread.</summary>
    public static IReadOnlyList<ConversionChoice> TargetsFor(IShellContext shell, IDocument? document) =>
        SourceNameOf(shell, document) is { } name ? TargetsFor(shell.Modules, name, ((IDocumentContent)document!).ContentHead.Span) : [];

    private static (string ArchivePath, string EntryName)? WorkCopyEntry(IShellContext shell, string path)
    {
        foreach (var provider in shell.Modules.OfType<IWorkCopyProvider>())
            if (provider.IsWorkCopy(path)) return provider.ArchiveEntryOf(path);
        return null;
    }

    /// <summary>
    /// The request for converting the tab <paramref name="document"/> to <paramref name="targetExtension"/>: its current
    /// bytes (pending edits committed first), its file, and for a work copy of a packfile entry the packfile instead of
    /// the temporary file, with <see cref="AssetConversionRequest.AddToArchive"/> while that packfile is open. UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tab has no <see cref="IDocumentContent"/>, or nothing to give now (the message says why).</exception>
    public static AssetConversionRequest RequestFor(IShellContext shell, IDocument document, string targetExtension, bool interactive = true)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(document);
        if (document is not IDocumentContent content) throw new InvalidOperationException($"{document.DisplayName} cannot be converted.");
        document.CommitPendingEdits();
        string name = SourceNameOf(shell, document) ?? content.FileName;
        byte[] bytes = content.CurrentBytes();
        string? path = document.FilePath, archive = path is null ? content.ArchivePath : null;
        Func<string, IReadOnlyList<(string Name, byte[] Bytes)>, bool, IReadOnlyList<string>?>? add = null;
        IReadOnlyList<string> names = [];
        Func<string, byte[]?>? sibling = null;
        if (path is not null && shell.Modules.OfType<IWorkCopyProvider>().FirstOrDefault(p => p.IsWorkCopy(path)) is { } provider)
        {
            archive = provider.ArchiveEntryOf(path)?.ArchivePath;
            string workCopy = path;
            if (AssetSiblings.For(shell, workCopy) is { } siblings) sibling = siblings.Read;
            if (shell.Modules.OfType<IArchiveEntryTarget>().FirstOrDefault(t => t.ArchiveOf(workCopy) is not null) is { } target)
            {
                add = (label, files, replace) => target.AddFiles(workCopy, label, files, replace);
                names = target.EntryNamesOf(workCopy) ?? [];
            }
            path = null;
        }
        return new AssetConversionRequest(name, bytes, targetExtension)
        {
            FilePath = path, ArchivePath = archive, Interactive = interactive, Document = document, AddToArchive = add, ArchiveEntryNames = names,
            ReadSibling = sibling,
        };
    }

    /// <summary>
    /// Runs <paramref name="choice"/> on <paramref name="request"/>, reporting an exception the converter let through
    /// (a converter reports its own failures). Returns what the converter returned. UI thread.
    /// </summary>
    public static async Task<string?> RunAsync(IShellContext shell, ConversionChoice choice, AssetConversionRequest request)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            return await choice.Converter.ConvertAsync(request).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            shell.Dialogs.ShowError($"Could not convert {request.FileName}", $"{choice.Module.DisplayName} could not make {choice.Target.DisplayName}: {ex.Message}", ex.ToString());
            return null;
        }
    }

    /// <summary>
    /// Fills <paramref name="menu"/> with <paramref name="choices"/>: per module a caption with its name, then its
    /// targets ("(lossy)" marked); clicking one calls <paramref name="run"/>. Nothing is added for no choices.
    /// </summary>
    public static void FillMenu(ItemsControl menu, IReadOnlyList<ConversionChoice> choices, Action<ConversionChoice> run)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(run);
        menu.Items.Clear();
        IModule? group = null;
        foreach (var choice in choices)
        {
            if (!ReferenceEquals(choice.Module, group))
            {
                if (group is not null) menu.Items.Add(new Separator());
                group = choice.Module;
                // a caption, not a command: shown in the menu's text colour, never highlighted or clicked
                var caption = new MenuItem { Header = choice.Module.DisplayName.Replace("_", "__", StringComparison.Ordinal), FontWeight = FontWeights.SemiBold, Focusable = false, IsHitTestVisible = false };
                System.Windows.Automation.AutomationProperties.SetName(caption, choice.Module.DisplayName);
                menu.Items.Add(caption);
            }
            var item = new MenuItem { Header = MenuText(choice.Target), ToolTip = choice.Target.ToolTip, Tag = choice };
            System.Windows.Automation.AutomationProperties.SetName(item, "Convert to " + choice.Target.DisplayName + (choice.Target.Lossy ? LossyMarker : string.Empty));
            var picked = choice;
            item.Click += (_, _) => run(picked);
            menu.Items.Add(item);
        }
    }
}

/// <summary>
/// Optional: implemented by a module class that converts several entries of an archive at once, for example the sounds
/// module's "Convert sounds..." (PS2 sounds to WAV). The packfile module offers it in its menus for the selected entries
/// and hands over its own progress bar and an undoable "add these files" step, so neither module references the other.
/// </summary>
public interface IArchiveBatchConverter
{
    /// <summary>Menu text with an access key ("Convert _sounds...").</summary>
    string CommandText { get; }
    /// <summary>The menu item's tool tip.</summary>
    string CommandToolTip { get; }
    /// <summary>True when entries named like <paramref name="entryName"/> are converted. Cheap; no I/O.</summary>
    bool CanConvert(string entryName);
    /// <summary>
    /// Shows the module's dialog (unless <see cref="ArchiveBatchRequest.Interactive"/> is false), converts, and either
    /// writes the results to disk or adds them to the archive through <see cref="ArchiveBatchRequest.AddFiles"/>. UI
    /// thread. Returns a one-line summary, or null when cancelled.
    /// </summary>
    Task<string?> ConvertAsync(ArchiveBatchRequest request);
    /// <summary>
    /// How strongly this converter takes the entry <paramref name="entryName"/> holding <paramref name="data"/>, asked only
    /// when another batch converter takes the same name (<see cref="ContentClaims"/>): an entry goes to the converters
    /// with the highest claim, <see cref="ContentClaims.NotMine"/> leaves it to the others. The default is
    /// <see cref="ContentClaims.ByName"/>. Any thread; cheap; never throws for bad data.
    /// </summary>
    int Claim(string entryName, ReadOnlySpan<byte> data) => ContentClaims.ByName;
}

/// <summary>One archive entry for <see cref="IArchiveBatchConverter"/>.</summary>
/// <param name="Name">The entry's name.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="Read">Reads its contents (any thread).</param>
public sealed record ArchiveBatchEntry(string Name, long Size, Func<byte[]> Read);

/// <summary>What <see cref="IArchiveBatchConverter.ConvertAsync"/> converts and the archive's services.</summary>
/// <param name="ArchiveName">The archive's file name ("maps.vpp").</param>
/// <param name="ArchiveFolder">The folder the archive is in, or null when it was never saved.</param>
/// <param name="Entries">The entries to convert.</param>
public sealed record ArchiveBatchRequest(string ArchiveName, string? ArchiveFolder, IReadOnlyList<ArchiveBatchEntry> Entries)
{
    /// <summary>
    /// Runs work with the archive's progress bar and Cancel: the work reports (fraction, item) and honours the token.
    /// Returns false when cancelled. Null: the converter runs the work itself.
    /// </summary>
    public Func<string, Func<IProgress<(double Fraction, string Item)>, CancellationToken, Task>, Task<bool>>? RunAsync { get; init; }
    /// <summary>
    /// Adds files to the archive as ONE undo step with the given label; an existing entry of the same name is replaced
    /// when the flag is true, else the file gets a free name. Returns the names used. Null when the archive takes no files.
    /// </summary>
    public Func<string, IReadOnlyList<(string Name, byte[] Bytes)>, bool, IReadOnlyList<string>>? AddFiles { get; init; }
    /// <summary>False to convert without a dialog, with the module's defaults (self-tests).</summary>
    public bool Interactive { get; init; } = true;
    /// <summary>Module-specific options that replace the dialog's choices when not interactive, or null for the defaults.</summary>
    public object? Options { get; init; }
    /// <summary>
    /// Every entry of the archive, selected or not (a converter reads a companion entry from it, or checks which names
    /// are taken). Empty when the archive does not say.
    /// </summary>
    public IReadOnlyList<ArchiveBatchEntry> AllEntries { get; init; } = [];
    /// <summary>True when of several entries with one name the archive's first is the one that is read (an archive that is only read); in a packfile the game uses the last.</summary>
    public bool FirstEntryWins { get; init; }

    /// <summary>Every entry by its name, ignoring case: of several with one name, the one that is used (<see cref="FirstEntryWins"/>).</summary>
    public Dictionary<string, ArchiveBatchEntry> EntriesByName()
    {
        var byName = new Dictionary<string, ArchiveBatchEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in AllEntries)
        {
            if (FirstEntryWins) byName.TryAdd(entry.Name, entry);
            else byName[entry.Name] = entry;
        }
        foreach (var entry in Entries) byName.TryAdd(entry.Name, entry);
        return byName;
    }
}

/// <summary>
/// Optional: implemented by a module class that opens archive entries from work copies (the packfile module), so another
/// module can add files it made from such an entry (a converted sound) to the archive the entry came from, undoably.
/// </summary>
public interface IArchiveEntryTarget
{
    /// <summary>The archive's file name ("maps.vpp") when <paramref name="path"/> is a work copy of an entry of an open archive, else null. UI thread.</summary>
    string? ArchiveOf(string path);
    /// <summary>
    /// Adds <paramref name="files"/> to the archive the work copy at <paramref name="path"/> came from, as one undo step
    /// labelled <paramref name="undoLabel"/> (an existing entry of the same name is replaced when
    /// <paramref name="replace"/>, else the file gets a free name). Returns the names used, or null (after telling the
    /// user) when it could not. UI thread.
    /// </summary>
    IReadOnlyList<string>? AddFiles(string path, string undoLabel, IReadOnlyList<(string Name, byte[] Bytes)> files, bool replace);
    /// <summary>
    /// The entry names of the archive the work copy at <paramref name="path"/> came from (to ask before replacing one),
    /// or null when unknown. UI thread.
    /// </summary>
    IReadOnlyList<string>? EntryNamesOf(string path) => null;
}

/// <summary>
/// Optional: implemented by a module class (the <see cref="IModule"/> itself) to give other modules a
/// read-only preview of an asset, for example the packfile module's preview pane. Callers find
/// providers through <see cref="IShellContext.Modules"/>.
/// </summary>
public interface IAssetPreviewProvider
{
    /// <summary>True when <see cref="CreatePreview(byte[], string)"/> can show <paramref name="fileName"/> (decided by its name, usually the extension). Cheap; no I/O.</summary>
    bool CanPreview(string fileName);

    /// <summary>
    /// Creates a read-only view of the asset in <paramref name="bytes"/>, or null when it cannot be shown.
    /// The view must not touch shell documents, undo history or settings. It may implement
    /// <see cref="IDisposable"/>; the caller disposes it when the preview is replaced or closed. Previews are
    /// created and discarded in rapid succession while the user arrows through a list, so creation must be
    /// quick (defer heavy work), and disposing a view before it finished loading must be safe.
    /// </summary>
    /// <param name="bytes">The whole file.</param>
    /// <param name="fileName">The asset's name (no path), used for its type and for resolving siblings.</param>
    FrameworkElement? CreatePreview(byte[] bytes, string fileName);

    /// <summary>
    /// <see cref="CreatePreview(byte[], string)"/> for an asset that came with other files, for example an entry of a
    /// packfile: every name the asset refers to (textures, animated texture frames, a mesh to play a clip on) is
    /// looked up in <paramref name="siblings"/> first, through the same supersede rules as the game data, and only
    /// then through the shell's asset host. Providers that do not override this ignore the siblings.
    /// </summary>
    /// <param name="bytes">The whole file.</param>
    /// <param name="fileName">The asset's name (no path).</param>
    /// <param name="siblings">The files beside the asset, or null for none.</param>
    FrameworkElement? CreatePreview(byte[] bytes, string fileName, IAssetSiblings? siblings) => CreatePreview(bytes, fileName);

    /// <summary>
    /// How strongly this provider takes the file <paramref name="fileName"/> holding <paramref name="data"/> (the whole
    /// file), asked only when several providers' <see cref="CanPreview"/> take the name (<see cref="ContentClaims"/>):
    /// <see cref="ContentClaims.NotMine"/> for another module's content; the highest claim shows the preview. The default
    /// is <see cref="ContentClaims.ByName"/>. Any thread; cheap; never throws for bad data.
    /// </summary>
    int Claim(string fileName, ReadOnlySpan<byte> data) => ContentClaims.ByName;
}

/// <summary>
/// Read-only access to the files that came with a previewed asset, by bare name (any folder part is ignored and
/// case does not matter, as in the engine's flat file system). A preview calls it from background threads, possibly
/// after the caller moved on to another asset, so an implementation must be thread-safe and must not throw for a
/// name it no longer has: <see cref="Contains"/> is false and <see cref="Read"/> null instead.
/// </summary>
public interface IAssetSiblings
{
    /// <summary>Where the siblings come from, for messages ("maps.vpp").</summary>
    string Label { get; }
    /// <summary>The sibling names (for choosing among them, for example a mesh to play a clip on).</summary>
    IReadOnlyList<string> Names { get; }
    /// <summary>True when a sibling has the bare name <paramref name="name"/>. Cheap; no I/O.</summary>
    bool Contains(string name);
    /// <summary>The whole file named <paramref name="name"/>, or null when there is none or it cannot be read.</summary>
    byte[]? Read(string name);

    /// <summary>
    /// The first <paramref name="count"/> bytes of the file named <paramref name="name"/> (all of a shorter one), or null
    /// when there is none or it cannot be read: what a caller that needs only a header reads (a library probing many
    /// files). By default the whole file is read and cut; an implementation that can read part of a file overrides it.
    /// </summary>
    byte[]? ReadHead(string name, int count)
    {
        var all = Read(name);
        return all is null || count < 0 || all.Length <= count ? all : all[..count];
    }
}

/// <summary>
/// Optional: implemented by a module class that has archives open in tabs (the packfile module), so another module can
/// use the files in them as session sources (the animations module's library groups and preview pickers) without
/// referencing it. Callers find it through <see cref="IShellContext.Modules"/>; <see cref="AssetSiblings.OpenSources"/>
/// joins every provider.
/// </summary>
public interface IOpenArchiveSources
{
    /// <summary>The archives open now, in tab order. UI thread.</summary>
    IReadOnlyList<OpenArchiveSource> OpenSources { get; }

    /// <summary>
    /// Raised on the UI thread when <see cref="OpenSources"/> changes: an archive's tab opened or closed, or its entries
    /// changed (added, removed, renamed, replaced; undo and redo included).
    /// </summary>
    event EventHandler? OpenSourcesChanged;

    /// <summary>
    /// The <see cref="OpenArchiveSource.Key"/> of the open archive the work copy at <paramref name="path"/> was extracted
    /// from (a tab opened with "Open in Cairn"), or null when <paramref name="path"/> is not one. UI thread.
    /// </summary>
    string? SourceKeyOf(string path);
}

/// <summary>One archive open in a tab, as <see cref="IOpenArchiveSources"/> offers it.</summary>
/// <param name="Key">Stable while the tab stays open, different for every tab (two tabs of one file have two keys).</param>
/// <param name="Label">What it is called in lists and messages ("All_Levels.toc_group").</param>
/// <param name="ArchivePath">The archive's file, or null when it was never saved.</param>
/// <param name="Entries">Its entries as they are now: an immutable snapshot, safe to read from any thread.</param>
/// <param name="Version">
/// Identifies the entries: a new object (compared by reference) whenever they change, the same object while they do
/// not, so a caller can cache what it learned from <paramref name="Entries"/> per version.
/// </param>
public sealed record OpenArchiveSource(string Key, string Label, string? ArchivePath, IAssetSiblings Entries, object Version)
{
    /// <summary>
    /// Opens an entry in a tab the way the archive's own "Open in Cairn" does, so the tab is linked to the archive (its
    /// work copy, saving back). False, after telling the user, when it cannot. Null when the archive offers no such
    /// command. UI thread; the tab may appear a moment after it returns.
    /// </summary>
    public Func<string, bool>? OpenEntry { get; init; }

    /// <summary>True for a Red Faction II packfile group (read only); false for a Red Faction packfile.</summary>
    public bool IsRedFactionII { get; init; }
}

/// <summary>Helpers for <see cref="IAssetSiblings"/>.</summary>
public static class AssetSiblings
{
    /// <summary>
    /// A resolver that looks in <paramref name="siblings"/> first (each name through the whole texture supersede
    /// chain, <see cref="AssetResolver.ProbeCandidates"/>) and then as <paramref name="resolver"/> does. Returns
    /// <paramref name="resolver"/> itself when there are no siblings, and a siblings-only resolver when there is
    /// no <paramref name="resolver"/>.
    /// </summary>
    public static AssetResolver? Layer(this IAssetSiblings? siblings, AssetResolver? resolver)
    {
        if (siblings is null) return resolver;
        var under = resolver ?? new AssetResolver(new AssetResolverOptions());
        return under.WithOverlay(siblings.Label, siblings.Contains,
            name => siblings.Read(name) is { } bytes ? new MemoryStream(bytes, writable: false) : null);
    }

    /// <summary>
    /// The files that came with the file at <paramref name="path"/> (the rest of its packfile for a work copy), from the
    /// first <see cref="IAssetSiblingsProvider"/> that knows it; null otherwise, and off the UI thread.
    /// </summary>
    public static IAssetSiblings? For(IShellContext? shell, string? path) =>
        shell is null || string.IsNullOrEmpty(path) || !shell.Dispatcher.CheckAccess() ? null
            : shell.Modules.OfType<IAssetSiblingsProvider>().Select(p => p.SiblingsFor(path)).FirstOrDefault(s => s is not null);

    /// <summary>
    /// The resolver for a document at <paramref name="path"/>: its siblings (<see cref="For"/>) first, then the shell's
    /// resolver with the document's folder searched first, so a tab opened from a packfile finds the packfile's other
    /// entries the way its preview does.
    /// </summary>
    public static AssetResolver ResolverForDocument(IShellContext shell, string? path)
    {
        ArgumentNullException.ThrowIfNull(shell);
        var resolver = shell.Assets.ResolverFor(path is null ? null : Path.GetDirectoryName(path));
        return For(shell, path).Layer(resolver) ?? resolver;
    }

    /// <summary>
    /// Every archive open in a tab, from every <see cref="IOpenArchiveSources"/> (in module order, each in tab order);
    /// empty without a shell, and off the UI thread.
    /// </summary>
    public static IReadOnlyList<OpenArchiveSource> OpenSources(IShellContext? shell) =>
        shell is null || !shell.Dispatcher.CheckAccess() ? [] : [.. shell.Modules.OfType<IOpenArchiveSources>().SelectMany(p => p.OpenSources)];

    /// <summary>
    /// The <see cref="OpenArchiveSource.Key"/> of the open archive the work copy at <paramref name="path"/> came from (see
    /// <see cref="IOpenArchiveSources.SourceKeyOf"/>), or null; also null off the UI thread.
    /// </summary>
    public static string? SourceKeyOf(IShellContext? shell, string? path) =>
        shell is null || string.IsNullOrEmpty(path) || !shell.Dispatcher.CheckAccess() ? null
            : shell.Modules.OfType<IOpenArchiveSources>().Select(p => p.SourceKeyOf(path)).FirstOrDefault(k => k is not null);

    /// <summary>The name a lookup of <paramref name="requestedName"/> finds among <paramref name="siblings"/> (supersede rules applied), or null.</summary>
    public static string? Find(this IAssetSiblings siblings, string requestedName)
    {
        ArgumentNullException.ThrowIfNull(siblings);
        if (string.IsNullOrWhiteSpace(requestedName)) return null;
        string bare = Path.GetFileName(requestedName.Trim());
        return AssetResolver.ProbeCandidates(bare).FirstOrDefault(siblings.Contains);
    }

    /// <summary>Siblings held in memory (tests, generated sets). Thread-safe; counts reads per name.</summary>
    /// <param name="label">Where the files come from.</param>
    /// <param name="files">Name to bytes; names compare case-insensitively.</param>
    public static MemoryAssetSiblings FromMemory(string label, IEnumerable<KeyValuePair<string, byte[]>> files) => new(label, files);
}

/// <summary>An <see cref="IAssetSiblings"/> over files held in memory; <see cref="ReadCount"/> tells which were used.</summary>
public sealed class MemoryAssetSiblings : IAssetSiblings
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _reads = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="label">Where the files come from.</param>
    /// <param name="files">Name to bytes; a later duplicate name replaces an earlier one.</param>
    public MemoryAssetSiblings(string label, IEnumerable<KeyValuePair<string, byte[]>> files)
    {
        Label = label ?? throw new ArgumentNullException(nameof(label));
        foreach (var (name, bytes) in files) _files[Path.GetFileName(name)] = bytes;
        Names = [.. _files.Keys];
    }

    /// <inheritdoc/>
    public string Label { get; }
    /// <inheritdoc/>
    public IReadOnlyList<string> Names { get; }
    /// <inheritdoc/>
    public bool Contains(string name) => !string.IsNullOrEmpty(name) && _files.ContainsKey(Path.GetFileName(name));

    /// <inheritdoc/>
    public byte[]? Read(string name)
    {
        if (string.IsNullOrEmpty(name) || !_files.TryGetValue(Path.GetFileName(name), out var bytes)) return null;
        _reads.AddOrUpdate(Path.GetFileName(name), 1, (_, n) => n + 1);
        return bytes;
    }

    /// <summary>How often <paramref name="name"/> was read.</summary>
    public int ReadCount(string name) => _reads.TryGetValue(name, out int n) ? n : 0;
    /// <summary>Total reads of every name.</summary>
    public int TotalReads => _reads.Values.Sum();
}

/// <summary>Typed access to one module's <see cref="AppSettings.Values"/> keys ("&lt;moduleId&gt;.&lt;key&gt;").</summary>
public sealed class ModuleSettings(AppSettings settings, string moduleId)
{
    private readonly AppSettings _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly string _prefix = moduleId + ".";

    /// <summary>The full key for <paramref name="key"/>.</summary>
    public string KeyFor(string key) => _prefix + key;
    /// <summary>Reads a value, or <paramref name="fallback"/> when absent or unreadable.</summary>
    public T? Get<T>(string key, T? fallback = default) => _settings.Get(_prefix + key, fallback);
    /// <summary>Writes a value (null removes it, as <see cref="AppSettings.Set{T}"/> does).</summary>
    public void Set<T>(string key, T? value) => _settings.Set(_prefix + key, value);
}
