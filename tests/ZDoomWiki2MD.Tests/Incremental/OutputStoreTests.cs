using ZDoomWiki2MD.Incremental;

namespace ZDoomWiki2MD.Tests.Incremental;

public sealed class OutputStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private OutputStore Store() => new(_folder.Path);

    private string[] Names(string relative) =>
        [.. Directory.GetFiles(_folder.File(relative)).Select(f => Path.GetFileName(f))];

    [Fact]
    public void WritesOnlyWhenBytesDiffer()
    {
        var past = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        OutputStore store = Store();

        Assert.False(store.Exists("wiki/Classes/A.md"));
        Assert.True(store.Write("wiki/Classes/A.md", "é\n"));
        Assert.True(store.Exists("wiki/Classes/A.md"));
        Assert.Equal([0xC3, 0xA9, (byte)'\n'], File.ReadAllBytes(_folder.File("wiki/Classes/A.md")));

        File.SetLastWriteTimeUtc(_folder.File("wiki/Classes/A.md"), past);
        Assert.False(store.Write("wiki/Classes/A.md", "é\n"));
        Assert.False(Store().Write("wiki/Classes/A.md", "é\n"));
        Assert.Equal(past, File.GetLastWriteTimeUtc(_folder.File("wiki/Classes/A.md")));

        Assert.True(store.Write("wiki/Classes/A.md", "ab\n")); // same length
        Assert.Equal("ab\n", File.ReadAllText(_folder.File("wiki/Classes/A.md")));
    }

    [Fact]
    public void WritesDistinctPathsInParallel()
    {
        OutputStore store = Store();

        Parallel.For(0, 200, i => Assert.True(store.Write($"wiki/{i % 3}/{i}.md", "x")));

        Assert.All(Enumerable.Range(0, 200), i => Assert.True(store.Exists($"wiki/{i % 3}/{i}.md")));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("changed")]
    public void RenamesWhenOnlyTheCaseDiffers(string content)
    {
        Store().Write("wiki/Getaspectratio.md", "x");
        OutputStore store = Store();

        Assert.False(store.Exists("wiki/GetAspectRatio.md"));
        Assert.True(store.Write("wiki/GetAspectRatio.md", content));

        Assert.Equal(["GetAspectRatio.md"], Names("wiki"));
        Assert.Equal(content, File.ReadAllText(_folder.File("wiki/GetAspectRatio.md")));

        // The pipeline deletes obsolete paths after writing: the old spelling must not remove the new file.
        Assert.False(store.Delete("wiki/Getaspectratio.md"));
        Assert.Equal(["GetAspectRatio.md"], Names("wiki"));
    }

    [Fact]
    public void DeletesAndRemovesEmptyFolders()
    {
        OutputStore store = Store();
        store.Write("wiki/Classes/A.md", "a");
        store.Write("wiki/B.md", "b");

        Assert.True(store.Delete("wiki/Classes/A.md"));
        Assert.False(Directory.Exists(_folder.File("wiki/Classes")));
        Assert.True(Directory.Exists(_folder.File("wiki")));

        Assert.True(store.Delete("wiki/B.md"));
        Assert.False(Directory.Exists(_folder.File("wiki")));
        Assert.True(Directory.Exists(_folder.Path));

        Assert.False(store.Delete("wiki/B.md"));
        Assert.True(store.Write("wiki/B.md", "b"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../x.md")]
    [InlineData("wiki/../../x.md")]
    [InlineData("wiki\\..\\..\\x.md")]
    [InlineData("/x.md")]
    [InlineData("C:x.md")]
    [InlineData("C:\\x.md")]
    [InlineData("wiki/")]
    public void RejectsPathsOutsideTheRoot(string path)
    {
        OutputStore store = Store();

        Assert.ThrowsAny<ArgumentException>(() => store.Exists(path));
        Assert.ThrowsAny<ArgumentException>(() => store.Write(path, "x"));
        Assert.ThrowsAny<ArgumentException>(() => store.Delete(path));
    }
}
