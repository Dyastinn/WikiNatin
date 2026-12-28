using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Web.Infrastructure;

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

    [Fact]
    public void Settings_file_is_read_as_it_is_written()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wikinatin-test-{Guid.NewGuid():N}.ini");
        File.WriteAllText(path, """
            ; A comment
            ConnectionStrings:Database=Host=localhost;Username=wikinatin;Password=abc
            Files:Folder=C:\ProgramData\WikiNatin\files
            Mail:Password=a#b;c'd=e
            """);
        try
        {
            using var configuration = new ConfigurationManager { ["SettingsFile"] = path };
            configuration.AddSettingsFile();

            Assert.Equal("Host=localhost;Username=wikinatin;Password=abc", configuration.GetConnectionString("Database"));
            Assert.Equal(@"C:\ProgramData\WikiNatin\files", configuration["Files:Folder"]);
            Assert.Equal("a#b;c'd=e", configuration["Mail:Password"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Missing_settings_file_stops_the_app()
    {
        using var configuration = new ConfigurationManager { ["SettingsFile"] = "/missing/wikinatin.ini" };

        Assert.Throws<FileNotFoundException>(configuration.AddSettingsFile);
    }
}
