using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Tests;

public class AppVersionTests
{
    [Theory]
    [InlineData("1.2.0+57078d7a1b2c3d4e5f", "1.2.0 (57078d7)")]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("1.2.0-beta.1", "1.2.0-beta.1")]
    [InlineData("1.2.0+", "1.2.0+")]
    public void Version_has_the_start_of_the_commit(string version, string shown) =>
        Assert.Equal(shown, AppVersion.Format(version));
}
