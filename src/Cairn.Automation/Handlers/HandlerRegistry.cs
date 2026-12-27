namespace Cairn.Automation.Handlers;

/// <summary>The handlers of this build, and the choice between them for a file.</summary>
public sealed class HandlerRegistry(IReadOnlyList<IFormatHandler> handlers)
{
    /// <summary>One handler per format family; a module left out of the build takes its handlers with it.</summary>
    public static HandlerRegistry Default { get; } = new(
    [
#if CAIRN_MODULE_TBL
        new TblHandler(),
#endif
#if CAIRN_MODULE_ATX
        new AtxHandler(),
#endif
#if CAIRN_MODULE_VPP
        new VppHandler(),
#endif
#if CAIRN_MODULE_RFA
        new ClipHandler(),
        new MeshHandler(),
#endif
#if CAIRN_MODULE_VFX
        new VfxHandler(),
#endif
#if CAIRN_MODULE_VF
        new VfHandler(),
#endif
#if CAIRN_MODULE_VBM
        new VbmHandler(),
#endif
#if CAIRN_MODULE_SND
        new SoundHandler(),
#endif
        new ImageHandler(),
#if CAIRN_MODULE_LVL
        new LevelHandler(),
#endif
#if CAIRN_MODULE_RFA || CAIRN_MODULE_VFX || CAIRN_MODULE_LVL
        new ModelHandler(),
#endif
    ]);

    /// <summary>Every format family the program knows and the module it comes from, to say what a reduced build lacks.</summary>
    public static IReadOnlyList<(string Id, string Module)> Known { get; } =
    [
        ("tbl", "Tbl"), ("atx", "Atx"), ("vpp", "Vpp"), ("clip", "Rfa"), ("mesh", "Rfa"), ("vfx", "Vfx"),
        ("vf", "Vf"), ("vbm", "Vbm"), ("sound", "Snd"), ("image", "Formats"), ("level", "Lvl"),
        ("model", "Rfa"),
    ];

    /// <summary>Every handler, those that can do nothing yet included.</summary>
    public IReadOnlyList<IFormatHandler> All { get; } = handlers;

    /// <summary>The handler with the highest claim on the file (the first on a tie), or null when none takes it.</summary>
    /// <remarks>A claim that throws on odd content counts as <see cref="Claims.NotMine"/>; a file that cannot be opened is reported.</remarks>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public IFormatHandler? For(FileInput file)
    {
        ArgumentNullException.ThrowIfNull(file);
        IFormatHandler? best = null;
        int bestClaim = Claims.NotMine;
        foreach (var handler in All)
        {
            int claim;
            try { claim = handler.Claim(file); }
            catch (Exception ex) when (ex is not (OutOfMemoryException or IOException or UnauthorizedAccessException)) { claim = Claims.NotMine; }
            if (claim > bestClaim) (best, bestClaim) = (handler, claim);
        }
        return best;
    }

    /// <summary>The handler of the file when it is a packfile or archive, or null.</summary>
    public IContainerHandler? ContainerFor(FileInput file) =>
        For(file) is IContainerHandler handler && handler.Capabilities.HasFlag(FormatCapabilities.Container) && handler.IsContainer(file) ? handler : null;
}
