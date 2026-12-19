namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Xunit;

public sealed class ContentVersionTests
{
    [Fact]
    public void ToString_FormatsVersionAndShortHash()
    {
        var version = new ContentVersion(1, 2, 3, "abcdef0123456789");

        Assert.Equal("1.2.3-abcdef01", version.ToString());
    }

    [Fact]
    public void IsCompatibleWith_SameMajor_ReturnsTrue()
    {
        var left = new ContentVersion(1, 0, 0, "aaaaaaaa");
        var right = new ContentVersion(1, 5, 2, "bbbbbbbb");

        Assert.True(left.IsCompatibleWith(right));
    }

    [Fact]
    public void IsCompatibleWith_DifferentMajor_ReturnsFalse()
    {
        var left = new ContentVersion(1, 0, 0, "aaaaaaaa");
        var right = new ContentVersion(2, 0, 0, "bbbbbbbb");

        Assert.False(left.IsCompatibleWith(right));
    }
}
