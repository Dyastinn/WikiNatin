using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

public class FormProtectionTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    // Without the token, another site could send a form as the person who is signed in here. Finds the addresses in
    // the app itself, so a new page is covered without writing a test.
    [Fact]
    public async Task Every_address_refuses_a_form_without_its_token()
    {
        await using var app = await postgres.StartAppAsync();
        var client = app.CreateClient();
        var addresses = app.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => "/" + Regex.Replace(endpoint.RoutePattern.RawText!.Trim('/'), "\\{([^}]*)\\}",
                parameter => parameter.Value.Contains('?') ? "" : "1").Trim('/'))
            .Distinct()
            .Except(["/error", "/health"]) // They change nothing.
            .ToList();

        Assert.True(addresses.Count > 20);
        foreach (var address in addresses)
        {
            var response = await client.PostAsync(address, new FormUrlEncodedContent([new("Form.Name", "Network")]));

            Assert.Equal((address, HttpStatusCode.BadRequest), (address, response.StatusCode));
        }
    }
}
