namespace WikiNatin.IntegrationTests.App;

public class SecurityHeaderTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/css/base.css")]
    [InlineData("/nothing-here")]
    public async Task Every_response_has_the_security_headers(string path)
    {
        // Arrange
        await using var application = new TestApp();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync(path);

        // Assert
        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", policy);
        Assert.DoesNotContain("unsafe", policy);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }
}
