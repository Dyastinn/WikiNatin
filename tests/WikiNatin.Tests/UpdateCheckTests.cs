using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Tests;

public class UpdateCheckTests
{
    private readonly NewVersion newVersion = new();

    [Theory]
    [InlineData("0.1.0", "v0.2.0", "0.2.0")]
    [InlineData("0.9.0", "v0.10.0", "0.10.0")]
    [InlineData("0.2.0", "v0.2.0", null)]
    [InlineData("0.3.0", "v0.2.0", null)]
    [InlineData("0.1.0", "<b>9.0.0</b>", null)]
    [InlineData("0.1.0", null, null)]
    public void Only_a_higher_version_is_new(string current, string? tag, string? found) =>
        Assert.Equal(found, UpdateCheck.FindNewer(current, tag));

    [Fact]
    public async Task Remembers_a_new_version_until_it_is_installed()
    {
        await CheckAsync("0.1.0", HttpStatusCode.OK, """{"tag_name":"v0.2.0","name":"0.2.0"}""");
        Assert.Equal("0.2.0", newVersion.Number);

        await CheckAsync("0.2.0", HttpStatusCode.OK, """{"tag_name":"v0.2.0","name":"0.2.0"}""");
        Assert.Null(newVersion.Number);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "{}")]
    [InlineData(HttpStatusCode.OK, "a sign-in page of the network")]
    public async Task Keeps_what_it_knew_when_GitHub_cant_be_asked(HttpStatusCode status, string answer)
    {
        newVersion.Number = "0.2.0";
        await CheckAsync("0.1.0", status, answer);
        Assert.Equal("0.2.0", newVersion.Number);
    }

    private async Task CheckAsync(string current, HttpStatusCode status, string answer)
    {
        using var http = new HttpClient(new FakeGitHub(status, answer));
        await new UpdateCheck(http, newVersion, NullLogger<UpdateCheck>.Instance)
            .CheckAsync(current, CancellationToken.None);
    }

    private class FakeGitHub(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(answer, Encoding.UTF8, "application/json"),
            });
    }
}
