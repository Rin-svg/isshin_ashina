using IsshinAsshina.App;

namespace IsshinAsshina.App.Tests;

public sealed class ApplicationDataDirectoryTests
{
    [Fact]
    public void Resolve_UsesExplicitAbsoluteDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "IsshinAsshina", Guid.NewGuid().ToString("N"));

        var resolved = ApplicationDataDirectory.Resolve(["--data-directory", path]);

        Assert.Equal(Path.GetFullPath(path), resolved);
    }

    [Fact]
    public void Resolve_RejectsRelativeDirectory()
    {
        Assert.Throws<ArgumentException>(
            () => ApplicationDataDirectory.Resolve(["--data-directory", "relative\\path"]));
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--data-directory")]
    public void Resolve_RejectsInvalidArguments(string argument)
    {
        Assert.Throws<ArgumentException>(
            () => ApplicationDataDirectory.Resolve([argument]));
    }

    [Fact]
    public void Resolve_RejectsDuplicateDirectoryOptions()
    {
        Assert.Throws<ArgumentException>(() => ApplicationDataDirectory.Resolve(
            ["--data-directory", Path.GetTempPath(), "--data-directory", Path.GetTempPath()]));
    }
}
