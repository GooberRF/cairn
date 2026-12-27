using Cairn.Formats.Imaging;
using Cairn.Vpp.Conversion;
using Cairn.Vpp.Editing;
using Cairn.Vpp.Model;

namespace Cairn.Vpp.Tests;

/// <summary>Editing a selected entry of a packfile that holds its name twice.</summary>
public class RepeatedNameTests
{
    // Expected: converting the selected entry changes that entry, whichever of the two it is, and never the other one.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConvertingTheSelectedEntryLeavesTheOtherOfItsNameAlone(int selected)
    {
        var package = new VppPackage(null, [Image("a.tga", 8), Image("A.TGA", 16)]);
        var result = DdsConversion.ConvertOne(package.Items[selected], new DdsEncodeOptions(), CancellationToken.None);
        Assert.NotNull(result.Result);

        var after = DdsConversion.Apply(package, [result], DdsOutputMode.ReplaceOriginals, DdsExistingPolicy.Replace).Package;
        Assert.Equal(2, after.Items.Length);
        Assert.Equal(package.Items[1 - selected].Source.ReadAll(), after.Items[1 - selected].Source.ReadAll());
        Assert.Equal(".dds", after.Items[selected].Extension);
    }

    private static VppItem Image(string name, byte size)
    {
        byte[] tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, size, 0, size, 0, 24, 0x20, .. new byte[size * size * 3]];
        return new VppItem(name, new MemorySource(tga), VppItemState.Added);
    }
}
