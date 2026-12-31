using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cairn.Atx.Editing;
using Cairn.Atx.Linting;
using Cairn.Atx.Model;
using Cairn.Atx.Parsing;
using Cairn.Atx.Schema;
using Cairn.Ui.Mvvm;

namespace Cairn.Atx.Ui.ViewModels;

/// <summary>
/// One key of the Texture settings panel, described by the schema: its label, tooltip, reset button and
/// problem text. Like the rest of the panel it holds no state of its own: a change becomes an edit of the
/// document, and <see cref="Refresh"/> shows what the document says.
/// </summary>
public abstract class TableFieldViewModel : ObservableObject
{
    private readonly AtxKeyInfo _info;

    protected TableFieldViewModel(HeaderViewModel owner, AtxKeyScope scope, string key, string label)
    {
        Owner = owner;
        _info = AtxSchema.FindKey(scope, key) ?? throw new ArgumentException("Not a key of the format.", nameof(key));
        Label = label;
        KeyTooltip = HeaderViewModel.Tooltip(scope, key);
        ResetCommand = new RelayCommand(() => Owner.RemoveKey(_info.Scope, _info.Name), () => HasKey);
    }

    protected HeaderViewModel Owner { get; }

    protected AtxKeyInfo Info => _info;

    /// <summary>The short caption in the label column.</summary>
    public string Label { get; }

    /// <summary>The full name, for a screen reader.</summary>
    public string Name => _info.Label;

    /// <summary>The schema's explanation of the key.</summary>
    protected string KeyTooltip { get; }

    /// <summary>What the label and the control explain.</summary>
    public virtual string Tooltip => KeyTooltip;

    /// <summary>True when the key is written in the file, so it can be reset.</summary>
    public bool HasKey { get; private set; }

    public RelayCommand ResetCommand { get; }

    public string ResetTooltip => $"Reset to the default (removes {_info.Name} from the file)";

    public string ResetName => $"Reset {_info.Label.ToLowerInvariant()} to default";

    /// <summary>The worst problem on the key, or null when it is clean.</summary>
    public string? Diagnostic => Owner.DiagnosticFor(_info.Name, _info.Scope)?.Message;

    /// <summary>Severity of the problem, for the inline text colour.</summary>
    public DiagnosticSeverity? Severity => Owner.DiagnosticFor(_info.Name, _info.Scope)?.Severity;

    /// <summary>Takes the value over from the document without editing it.</summary>
    protected abstract void Read(AtxModel model);

    /// <summary>Writes the key as one edit; its default takes it out of the file.</summary>
    protected void Write(AtxValue value) => Owner.SetKey(_info.Scope, _info.Name, value);

    internal virtual void Refresh(AtxParseResult parse)
    {
        // A file that does not parse keeps showing the last values, as the rest of the panel does.
        if (parse.Model is { } model)
        {
            HasKey = parse.SyntaxMap.TableKeys(_info.Scope).ContainsKey(_info.Name);
            Read(model);
        }
        RaiseAll(nameof(HasKey), nameof(Tooltip), nameof(Diagnostic), nameof(Severity));
        ResetCommand.RaiseCanExecuteChanged();
    }
}

/// <summary>A key with a number, within the limits of the game.</summary>
public sealed class NumberFieldViewModel : TableFieldViewModel
{
    private readonly Func<AtxModel, double> _read;
    private double _value;

    internal NumberFieldViewModel(
        HeaderViewModel owner, AtxKeyScope scope, string key, string label, double step, string suffix, Func<AtxModel, double> read)
        : base(owner, scope, key, label)
    {
        _read = read;
        Step = step;
        Suffix = suffix;
        _value = Info.Default?.Fraction ?? 0;
    }

    public double Minimum => Info.Minimum ?? double.MinValue;

    public double Maximum => Info.Maximum ?? double.MaxValue;

    public double Step { get; }

    public string Suffix { get; }

    /// <summary>The number the game uses: a written one outside the limits shows as the limit.</summary>
    public double Value
    {
        get => _value;
        set
        {
            if (Set(ref _value, Math.Clamp(value, Minimum, Maximum))) Write(AtxValue.Real(_value));
        }
    }

    protected override void Read(AtxModel model)
    {
        _value = _read(model);
        Raise(nameof(Value));
    }
}

/// <summary>A key with a fixed set of texts.</summary>
public sealed class ChoiceFieldViewModel : TableFieldViewModel
{
    private readonly Func<AtxModel, int> _read;
    private AtxOptionToken _selected;

    internal ChoiceFieldViewModel(HeaderViewModel owner, AtxKeyScope scope, string key, string label, Func<AtxModel, int> read)
        : base(owner, scope, key, label)
    {
        _read = read;
        Options = [.. (Info.Options ?? []).Select(o => new TokenOption(o.Token, o.Label, o.Description))];
        _selected = Info.Options![0];
    }

    public IReadOnlyList<TokenOption> Options { get; }

    /// <summary>The choice the game makes: an unknown text shows as the default.</summary>
    public TokenOption? Selected
    {
        get => Options.FirstOrDefault(o => o.Token == _selected.Token);
        set
        {
            if (value is null || value.Token == _selected.Token) return;
            _selected = Info.Options!.First(o => o.Token == value.Token);
            RaiseAll(nameof(Selected), nameof(Tooltip));
            Write(AtxValue.String(_selected.Token));
        }
    }

    public override string Tooltip => HeaderViewModel.Help(_selected.Description, KeyTooltip);

    protected override void Read(AtxModel model)
    {
        _selected = Info.Options![_read(model)];
        Raise(nameof(Selected));
    }
}

/// <summary>A key that is on or off.</summary>
public sealed class SwitchFieldViewModel : TableFieldViewModel
{
    private readonly Func<AtxModel, bool> _read;
    private readonly Func<AtxModel, (bool Relevant, string? Note)>? _note;
    private bool _value;
    private string? _noteText;

    internal SwitchFieldViewModel(
        HeaderViewModel owner, AtxKeyScope scope, string key, string label, string caption, Func<AtxModel, bool> read,
        Func<AtxModel, (bool Relevant, string? Note)>? note = null)
        : base(owner, scope, key, label)
    {
        Caption = caption;
        _read = read;
        _note = note;
        _value = Info.Default?.Flag ?? false;
    }

    /// <summary>The text beside the check box.</summary>
    public string Caption { get; }

    public bool Value
    {
        get => _value;
        set { if (Set(ref _value, value)) Write(AtxValue.Boolean(value)); }
    }

    /// <summary>False while something else in the file keeps the key from doing anything.</summary>
    public bool IsRelevant { get; private set; } = true;

    /// <summary>The explanation of the key, after what it does with the other settings as they are.</summary>
    public override string Tooltip => HeaderViewModel.Help(_noteText ?? string.Empty, KeyTooltip);

    protected override void Read(AtxModel model)
    {
        _value = _read(model);
        if (_note is not null) (IsRelevant, _noteText) = _note(model);
        RaiseAll(nameof(Value), nameof(IsRelevant));
    }
}

/// <summary>A key with a colour, typed as six hexadecimal digits beside a sample of it.</summary>
public sealed class ColorFieldViewModel : TableFieldViewModel
{
    private readonly Func<AtxModel, AtxColor> _read;
    private AtxColor _value;

    internal ColorFieldViewModel(HeaderViewModel owner, AtxKeyScope scope, string key, string label, Func<AtxModel, AtxColor> read)
        : base(owner, scope, key, label)
    {
        _read = read;
        _value = AtxColor.Parse(Info.Default?.Text) ?? AtxColor.White;
    }

    /// <summary>
    /// The colour the game uses, as it is written in the file. A # in front is dropped, nothing at all takes
    /// the key out, and a text that is no colour changes nothing.
    /// </summary>
    public string Value
    {
        get => _value.ToString();
        set
        {
            string text = (value ?? string.Empty).Trim().TrimStart('#');
            if (text.Length == 0)
            {
                if (HasKey) Owner.RemoveKey(Info.Scope, Info.Name);
            }
            else if (AtxColor.Parse(text) is { } color && color != _value)
            {
                _value = color;
                Write(AtxValue.Color(color));
            }
            RaiseAll(nameof(Value), nameof(Swatch));
        }
    }

    /// <summary>The colour itself.</summary>
    public Brush Swatch => SwatchOf(_value);

    /// <summary>A brush of a colour, for the form and for the source editor.</summary>
    internal static Brush SwatchOf(AtxColor color)
    {
        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    protected override void Read(AtxModel model)
    {
        _value = _read(model);
        RaiseAll(nameof(Value), nameof(Swatch));
    }
}

/// <summary>The file name of the detail texture or a map, with the same ways to choose and find it as the alpha mask.</summary>
public sealed class MapTextureFieldViewModel : TableFieldViewModel
{
    private readonly DocumentViewModel _document;
    private string _value = string.Empty;
    private BitmapSource? _thumbnail;

    internal MapTextureFieldViewModel(HeaderViewModel owner, DocumentViewModel document, AtxKeyScope scope)
        : base(owner, scope, AtxSchema.KeyTexture, "Texture")
    {
        _document = document;
        MapName = AtxSchema.MapName(scope);
        BrowseCommand = new RelayCommand(Browse, () => document.CanEditValues);
        BrowseFromVppCommand = new RelayCommand(BrowseFromVpp, () => document.CanEditValues);
        LocateCommand = new RelayCommand(() => document.LocateMap(scope), () => IsMissing && document.CanEditValues);
    }

    /// <summary>What the image is called in a sentence, such as "normal map".</summary>
    private string MapName { get; }

    public string PictureName => $"{Name} preview";

    public string FileName => $"{Name} file name";

    public string BrowseTooltip => $"Pick an image to use as the {MapName}";

    public string BrowseFromVppTooltip => $"Pick the {MapName} out of a .vpp archive";

    public string BrowseMenuTooltip => $"More ways to choose a {MapName}";

    public string ClearTooltip => $"Remove the {MapName} from the file"
        + (Info.Scope == AtxKeyScope.Specular ? "; the surface then shines evenly" : string.Empty);

    public string ClearName => $"Clear the {MapName}";

    public string LocateTooltip => $"Pick the {MapName} from disk. If it lives outside the search locations you are offered "
        + "a copy next to the .atx.";

    public string LocateName => $"Locate the missing {MapName}";

    public string SearchFoldersTooltip => $"Open Settings and add the folder the {MapName} lives in";

    /// <summary>The file name as written in the file.</summary>
    public string Value
    {
        get => _value;
        set
        {
            string text = (value ?? string.Empty).Trim();
            if (!Set(ref _value, text)) return;
            if (text.Length == 0) Owner.RemoveKey(Info.Scope, Info.Name);
            else Write(AtxValue.String(text));
        }
    }

    /// <summary>A small picture of the texture, or null when there is none.</summary>
    public BitmapSource? Thumbnail
    {
        get => _thumbnail;
        private set => Set(ref _thumbnail, value);
    }

    /// <summary>True when the texture was looked for and not found; it follows the message that says so.</summary>
    public bool IsMissing =>
        Owner.DiagnosticFor(Info.Name, Info.Scope)?.Code is AtxRules.DetailTextureNotFound or AtxRules.MapNotFound;

    public RelayCommand BrowseCommand { get; }

    /// <summary>Picks the texture out of a .vpp archive rather than off disk.</summary>
    public RelayCommand BrowseFromVppCommand { get; }

    public RelayCommand LocateCommand { get; }

    protected override void Read(AtxModel model)
    {
        _value = model.Maps.First(m => m.Scope == Info.Scope).Texture is { Accepted: true, Value: { } name } ? name : string.Empty;
        Raise(nameof(Value));
    }

    internal override void Refresh(AtxParseResult parse)
    {
        base.Refresh(parse);
        Raise(nameof(IsMissing));
        BrowseCommand.RaiseCanExecuteChanged();
        BrowseFromVppCommand.RaiseCanExecuteChanged();
        LocateCommand.RaiseCanExecuteChanged();
        _ = LoadThumbnailAsync();
    }

    private async Task LoadThumbnailAsync()
    {
        string name = _value;
        if (name.Length == 0) { Thumbnail = null; return; }
        try
        {
            var bitmap = await _document.Shell.Thumbnails
                .GetAsync(_document.Resolver, name, 64, _document.ThumbnailToken).ConfigureAwait(true);
            if (string.Equals(_value, name, StringComparison.Ordinal)) Thumbnail = bitmap;
        }
        catch (OperationCanceledException) { }
    }

    private void Browse()
    {
        string? chosen = _document.Shell.Dialogs.OpenImageFile(_document.AtxFolder, $"Choose a {MapName}", _value);
        if (chosen is not null) Value = System.IO.Path.GetFileName(chosen);
    }

    private void BrowseFromVpp()
    {
        string? chosen = _document.Shell.Dialogs.PickImageFromVpp(_document);
        if (!string.IsNullOrEmpty(chosen)) Value = System.IO.Path.GetFileName(chosen);
    }
}

/// <summary>A section of its own in the panel, <c>[render]</c> or one of the maps, shut until the user opens it.</summary>
public sealed class FieldGroupViewModel : ObservableObject
{
    private readonly AtxKeyScope _scope;
    private readonly Action<bool>? _addOrRemove;
    private readonly Func<AtxModel, string> _describe;
    private bool _isExpanded;
    private bool _isPresent;

    /// <param name="title">The heading.</param>
    /// <param name="scope">The section.</param>
    /// <param name="fields">Its keys.</param>
    /// <param name="describe">What the section does in a file that has it.</param>
    /// <param name="note">What else there is to know, after the version and the renderer.</param>
    /// <param name="addOrRemove">Writes the section with nothing in it, or takes it out with everything in it,
    /// for one that does something by just being there.</param>
    internal FieldGroupViewModel(
        string title, AtxKeyScope scope, IReadOnlyList<TableFieldViewModel> fields, Func<AtxModel, string> describe,
        string? note = null, Action<bool>? addOrRemove = null)
    {
        _scope = scope;
        _describe = describe;
        _addOrRemove = addOrRemove;
        Title = title;
        Fields = fields;
        Note = $"{AtxSchema.AlpineNote(AtxSchema.AlpineSince(scope)!)}. Only has an effect in the Direct3D 11 renderer."
            + (note is null ? string.Empty : " " + note);
    }

    public string Title { get; }

    public IReadOnlyList<TableFieldViewModel> Fields { get; }

    /// <summary>What holds for the whole group: the version it came in, and the renderer that draws it.</summary>
    public string Note { get; }

    /// <summary>Whether the section itself is a setting, with a switch over its keys.</summary>
    public bool HasSectionSwitch => _addOrRemove is not null;

    /// <summary>The section the group edits.</summary>
    public AtxKeyScope Scope => _scope;

    public string SectionCaption => $"The file has a {AtxSchema.SectionText(_scope)} section";

    public string SectionTooltip => $"{AtxSchema.SectionSummary(_scope)} Off takes the section out of the file with everything in it.";

    /// <summary>Whether the file has the section.</summary>
    public bool IsPresent
    {
        get => _isPresent;
        set { if (Set(ref _isPresent, value)) _addOrRemove?.Invoke(value); }
    }

    /// <summary>What the section does in this file, so that a shut group still tells; empty without the section.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>Whether the group shows its fields. Kept while the document is open, not in the file.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    internal void Refresh(AtxParseResult parse)
    {
        foreach (var field in Fields) field.Refresh(parse);
        if (parse.Model is not { } model) return;
        _isPresent = model.Table(_scope).IsPresent;
        Summary = _isPresent ? _describe(model) : string.Empty;
        RaiseAll(nameof(Summary), nameof(IsPresent));
    }
}
