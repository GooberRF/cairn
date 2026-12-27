namespace Cairn.Formats;

/// <summary>
/// A file type a module's conversion makes, described once in the module's Core for the app's Convert to menus and for the
/// command-line program.
/// </summary>
/// <param name="Extension">The extension of the main file made, lower case with the dot (".dds").</param>
/// <param name="Title">What it is called in a menu ("DDS texture (.dds)").</param>
/// <param name="Description">What the conversion makes, in a sentence for the menu's tooltip.</param>
/// <param name="Lossy">True when the output cannot hold everything the source does.</param>
public sealed record ConversionTargetInfo(string Extension, string Title, string Description, bool Lossy);
