using System.Text;
using Cairn.Formats;
using Cairn.Formats.Rf2;

namespace Cairn.Rfa.Tests;

/// <summary>A packfile group's name is the folder its packfile is looked for in, so it must not lead anywhere else.</summary>
public class Rf2TocGroupNameTests
{
    /// <summary>A loose group without files.</summary>
    private static byte[] Toc(string group) => [.. Encoding.ASCII.GetBytes(group), 0, .. @"pc_media\x\"u8, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    [Theory]
    [InlineData(@"..\..\private")]
    [InlineData("a/b")]
    [InlineData(@"C:\private")]
    [InlineData("C:")]
    [InlineData(@"\\server\share")]
    [InlineData(".")]
    [InlineData("..")]
    public void A_name_that_is_a_path_is_refused(string group) =>
        Assert.Contains("group name", Assert.Throws<AssetFormatException>(() => Rf2TocGroup.Read(Toc(group), "x.toc_group")).Message, StringComparison.Ordinal);

    [Theory]
    [InlineData("Levels")]
    [InlineData("l01 s1.v2")]
    public void A_plain_name_is_read(string group) => Assert.Equal(group, Rf2TocGroup.Read(Toc(group), "x.toc_group").GroupName);
}
