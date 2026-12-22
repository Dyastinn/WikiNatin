using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WikiNatin.IntegrationTests;

public class HomePageTests
{
    [Fact]
    public async Task Home_page_answers()
    {
        // Arrange
        await using var application = new WebApplicationFactory<Program>();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync("/");
        var text = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Hello World!", text);
    }
}
