using System.Buffers.Binary;
using Cairn.Formats.Audio;
using Cairn.Snd;

namespace Cairn.Automation.Tests;

public sealed class SoundHandlerTests : IDisposable
{
    private readonly Workbench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>The Problems list of the sound window.</summary>
    private static string[] Core(byte[] bytes, string name) =>
        MediaTestSupport.Expected(SoundDecoder.Decode(bytes, name).Problems, p => (p.Code, p.Severity.ToString(), p.Message, null));

    /// <summary>Those of the module's findings that are not about the name, which the packfile rules add.</summary>
    private string[] Sound(string path, params string[] more) => [.. _bench.Found(path, more).Where(f => !f.StartsWith("VPP", StringComparison.Ordinal))];

    private static byte[] Wave(int samples = 2205) => SoundWriter.Wav16(SyntheticSounds.Sine(samples / 28 + 1).AsSpan(0, samples), 1, 22_050);

    private static byte[] WaveOf(short format, int samples = 100)
    {
        byte[] bytes = Wave(samples);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), format);
        return bytes;
    }

    [Fact]
    public void Check_says_what_the_module_says()
    {
        byte[] frames = SyntheticSounds.Encode(SyntheticSounds.Sine(10), f => f == 9 ? 1 : 0), odd = [.. frames];
        odd[16] = 0x7E;
        foreach (var (name, code, bytes) in ((string, string?, byte[])[])
        [
            ("a.wav", null, Wave()),
            ("deep.wav", "SND020", SyntheticSounds.Wav24(SyntheticSounds.Sine(500), 1, 22_050)),
            ("one.vse", null, SyntheticSounds.OneShotVse()),
            ("loop.vse", null, SyntheticSounds.LoopingVse()),
            ("cut.vse", "SND002", SyntheticSounds.Vse(frames, declaredSize: frames.Length + 160)),
            ("odd.vse", "SND003", SyntheticSounds.Vse(odd)),
            ("open.vse", "SND005", SyntheticSounds.Vse(SyntheticSounds.Encode(SyntheticSounds.Sine(4)))),
            ("envelope.vse", "SND006", SyntheticSounds.Vse(frames, envelope: 0x8F7F0027)),
            ("old.vse", "SND012", SyntheticSounds.VseOld([.. SyntheticSounds.Encode(SyntheticSounds.Sine(10)),.. new byte[320], .. SyntheticSounds.EndMarker()], ms: 13)),
            ("music.vmu", null, SyntheticSounds.Music()),
            ("stub.vmu", "SND013", SyntheticSounds.Vmu([], [])),
            ("a.aif", null, SyntheticSounds.Aiff(SyntheticSounds.Sine(500), 1, 22_050)),
        ])
        {
            var found = Sound(_bench.Write(name, bytes));
            Assert.Equal(Core(bytes, name), found);
            if (code is not null) Assert.Contains(found, f => f.StartsWith(code, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void What_the_game_does_not_load_is_said()
    {
        Assert.Empty(_bench.Found(_bench.Write("a.wav", Wave())));
        Assert.Contains(_bench.Found(_bench.Write("a.aif", SyntheticSounds.Aiff(SyntheticSounds.Sine(500), 1, 22_050))), f => f.StartsWith("VPP009 warning", StringComparison.Ordinal));
        Assert.Contains(_bench.Found(_bench.Write("a.vse", SyntheticSounds.OneShotVse())), f => f.StartsWith("VPP009 warning", StringComparison.Ordinal));
        Assert.Contains(_bench.Found(_bench.Write(new string('n', 28) + ".wav", Wave())), f => f.StartsWith("VPP027 warning", StringComparison.Ordinal));
        Assert.Contains(_bench.Found(_bench.Write("b.ogg", Wave())), f => f.StartsWith("MED001 warning", StringComparison.Ordinal));
        // a packfile's own check says it of an entry, so the entry's does not
        string pack = _bench.Packfile("a.vpp", ("a.vse", SyntheticSounds.OneShotVse()));
        Assert.Empty(_bench.Found(pack, "--entry", "a.vse"));
        Assert.Single(_bench.Found(pack, "--recursive"), f => f.StartsWith("VPP009", StringComparison.Ordinal));
    }

    [Fact]
    public void Ogg_and_modules_are_read_when_their_libraries_are_there()
    {
        if (OggVorbisWriter.IsAvailable)
        {
            var sound = SoundDecoder.Decode(Wave(22_050), "a.wav");
            byte[] ogg = OggVorbisWriter.Write(sound.Samples, sound.Channels, sound.SampleRate, 0.4f);
            string path = _bench.Write("a.ogg", ogg);
            Assert.Equal(Core(ogg, "a.ogg"), _bench.Found(path));
            var details = _bench.Details(path, "brief");
            Assert.Equal(("Ogg Vorbis", 22_050, 1), (details["container"]!.ToString(), (int)details["sampleRate"]!, (int)details["channels"]!));
            _bench.AssertRefused(_bench.Write("cut.ogg", ogg[..40]), CommonRules.Unreadable, "not a readable Ogg Vorbis stream");
        }
        byte[] module = SyntheticSounds.Xm();
        string song = _bench.Write("a.xm", module);
        if (XmModule.IsAvailable)
        {
            Assert.Equal(Core(module, "a.xm"), Sound(song));
            Assert.Equal(1.92, (double)_bench.Details(song, "brief")["seconds"]!, 2);
            Assert.Equal("Cairn test song", _bench.Details(song, "normal")["facts"]!["Title"]!.ToString());
        }
        else
        {
            Assert.Equal([MediaTestSupport.Line("MED002", "info", XmModule.MissingMessage)], Sound(song));
            Assert.Equal(XmModule.MissingMessage, _bench.Details(song, "normal")["notRead"]!.ToString());
        }
    }

    [Fact]
    public void Damaged_and_hostile_sounds_are_refused_without_allocating()
    {
        long before = GC.GetTotalAllocatedBytes(precise: true);
        _bench.AssertRefused(_bench.Write("text.wav", "not a sound at all"u8.ToArray()), CommonRules.Unreadable, "does not contain WAVE");
        _bench.AssertRefused(_bench.Write("head.wav", Wave()[..20]), CommonRules.Unreadable, "head.wav");
        _bench.AssertRefused(_bench.Write("short.vse", new byte[5]), CommonRules.Unreadable, "short.vse");
        _bench.AssertRefused(_bench.Write("empty.wav", []), CommonRules.Unreadable, "empty");
        // counts far beyond the file: read as what is there, or refused, in a sentence
        byte[] wave = Wave(100), aiff = SyntheticSounds.Aiff(SyntheticSounds.Sine(100), 1, 22_050), sound = SyntheticSounds.OneShotVse(20);
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(40), int.MaxValue);
        BinaryPrimitives.WriteUInt32BigEndian(aiff.AsSpan(22), uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(sound.AsSpan(12), uint.MaxValue);
        foreach (var (name, bytes) in ((string, byte[])[])[("huge.wav", wave), ("huge.aif", aiff), ("huge.vse", sound)])
        {
            string path = _bench.Write(name, bytes);
            Assert.DoesNotContain(_bench.Found(path), f => f.StartsWith(CommonRules.CheckFailed, StringComparison.Ordinal));
            Assert.DoesNotContain("unexpectedly", _bench.Run("inspect", path).Error);
        }
        Assert.InRange(GC.GetTotalAllocatedBytes(precise: true) - before, 0, 400L << 20);
    }

    [Fact]
    public void A_wave_that_cannot_be_decoded_keeps_what_its_header_says()
    {
        // MP3 in a WAVE plays in Windows: not checked, rather than damaged
        string mp3 = _bench.Write("mp3.wav", WaveOf(0x55));
        Assert.StartsWith("MED002 info", Assert.Single(_bench.Found(mp3)));
        var details = _bench.Details(mp3, "normal");
        Assert.Equal("MP3", details["codec"]!.ToString());
        Assert.Contains("does not decode", details["notDecoded"]!.ToString());
        Assert.StartsWith(CommonRules.Unreadable + " error", Assert.Single(_bench.Found(_bench.Write("law.wav", WaveOf(6)))));
        Assert.Equal("A-law", _bench.Details(_bench.File("law.wav"), "brief")["codec"]!.ToString());
    }

    [Fact]
    public void Inspect_describes_a_sound()
    {
        string path = _bench.Write("a.wav", Wave());
        var brief = _bench.Details(path, "brief");
        Assert.Equal(("WAVE", "PCM", 1, 22_050, 16, 0.1), (brief["container"]!.ToString(), brief["codec"]!.ToString(), (int)brief["channels"]!, (int)brief["sampleRate"]!, (int)brief["bitsPerSample"]!, (double)brief["seconds"]!));
        Assert.Null(brief["facts"]);
        string loop = _bench.Write("loop.vse", SyntheticSounds.LoopingVse());
        var normal = _bench.Details(loop, "normal");
        Assert.Equal(300 * 28, (int)normal["loop"]!["end"]!);
        Assert.NotEmpty(normal["notes"]!.AsArray());
        Assert.Null(normal["decoded"]);
        Assert.Equal(300 * 28, (int)_bench.Details(loop, "full")["decoded"]!["samplesPerChannel"]!);
    }

    [Fact]
    public void Every_extension_the_module_reads_is_taken()
    {
        var handler = new SoundHandler();
        Assert.Equal(SoundDecoder.Extensions, handler.Extensions);
        string named = _bench.Write("a.dat", Wave());
        Assert.Equal("sound", _bench.Run("inspect", named, "--json").Json["format"]!.ToString());
    }

    [Fact]
    public void Output_is_the_same_in_every_culture()
    {
        _bench.AssertSameInEveryCulture(_bench.Write("deep.wav", SyntheticSounds.Wav24(SyntheticSounds.Sine(5000), 1, 22_050)));
        _bench.AssertSameInEveryCulture(_bench.Write("cut.vse", SyntheticSounds.Vse(SyntheticSounds.Encode(SyntheticSounds.Sine(400)), declaredSize: 9000)));
    }

    [Fact]
    public void Every_rule_is_listed() => MediaTestSupport.AssertRulesCover(new SoundHandler(), @"SND\d{3}", "src/Cairn.Formats/Audio");
}
