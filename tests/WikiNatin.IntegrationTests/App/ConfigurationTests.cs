using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.App;

public class ConfigurationTests
{
    [Fact]
    public async Task Environment_variable_overrides_appsettings()
    {
        // A harmless setting that appsettings.json also sets, to "Warning".
        const string variable = "Logging__LogLevel__Microsoft.AspNetCore";
        Environment.SetEnvironmentVariable(variable, "Error");
        try
        {
            await using var app = new TestApp();
            var configuration = app.Services.GetRequiredService<IConfiguration>();

            Assert.Equal("Error", configuration["Logging:LogLevel:Microsoft.AspNetCore"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }
}
