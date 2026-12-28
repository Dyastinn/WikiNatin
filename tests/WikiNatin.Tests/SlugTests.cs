using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Tests;

public class SlugTests
{
    [Theory]
    [InlineData("Network", "network")]
    [InlineData("IT Support", "it-support")]
    [InlineData("Año Niño", "ano-nino")]
    [InlineData("Café", "cafe")]
    [InlineData("  Wi-Fi & VPN!  ", "wi-fi-vpn")]
    [InlineData("!!!", "space")]
    [InlineData("日本", "space")]
    public void Slug_is_made_from_the_name(string name, string expected) =>
        Assert.Equal(expected, Slug.From(name, "space"));

    [Fact]
    public void Long_name_gives_a_slug_that_fits() =>
        Assert.Equal(190, Slug.From(new string('a', 200), "space").Length);

    [Fact]
    public void Free_slug_stays_the_same() =>
        Assert.Equal("network", Slug.MakeUnique("network", new HashSet<string> { "network-2" }));

    [Fact]
    public void Taken_slug_gets_the_first_free_number() =>
        Assert.Equal("network-3", Slug.MakeUnique("network", new HashSet<string> { "network", "network-2" }));
}
