using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace WikiNatin.IntegrationTests.Accounts;

public class ThemeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Choice_counts_on_every_page_of_that_browser_until_it_is_taken_back()
    {
        await using var app = await postgres.StartAppAsync();
        var browser = app.CreateClient();
        Assert.Contains("data-theme=\"device\"", await browser.GetStringAsync("/"));

        var saved = await browser.SubmitFormAsync("/account?handler=Theme", ("theme", "dark"));

        var html = await saved.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Contains("<html lang=\"en\" data-theme=\"dark\">", html);
        Assert.Matches("<option value=\"dark\" selected", html);
        Assert.Contains("data-theme=\"dark\"", await browser.GetStringAsync("/"));
        Assert.Contains("data-theme=\"device\"", await app.CreateClient().GetStringAsync("/"));

        await browser.SubmitFormAsync("/account?handler=Theme", ("theme", ""));
        Assert.Contains("data-theme=\"device\"", await browser.GetStringAsync("/"));
    }

    [Fact]
    public async Task Unknown_choice_is_ignored()
    {
        await using var app = await postgres.StartAppAsync();
        var browser = app.CreateSignedOutClient();
        browser.DefaultRequestHeaders.Add("Cookie", "theme=\"><script>");

        Assert.Contains("data-theme=\"device\"", await browser.GetStringAsync("/signin"));

        await app.CreateClient().SubmitFormAsync("/account?handler=Theme", ("theme", "pink"));
        Assert.Contains("data-theme=\"device\"", await app.CreateClient().GetStringAsync("/"));
    }

    // WCAG AA: at least 4.5 to 1 for text.
    [Fact]
    public async Task Text_is_readable_in_light_and_dark()
    {
        await using var app = new TestApp();
        var css = await File.ReadAllTextAsync(Path.Combine(
            app.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath, "css", "tokens.css"));
        (string Text, string Behind)[] pairs =
        [
            ("text", "bg"), ("text", "bg-soft"), ("text", "bg-active"), ("text", "info-bg"), ("text", "mark"),
            ("text", "border-strong"), // The initial in the account menu.
            ("muted", "bg"), ("muted", "bg-soft"), ("accent", "bg"), ("accent", "bg-soft"), ("accent", "info-bg"),
            ("success-text", "success-bg"), ("error-text", "error-bg"), ("error-text", "bg"), ("warning-text", "warning-bg"),
            ("bg", "accent"), ("bg", "error-text"), ("bg", "success-text"), // Buttons and messages.
            .. Enumerable.Range(1, 8).Select(number => ("on-cover", $"cover-{number}")),
        ];

        var unreadable = new[] { false, true }
            .SelectMany(isDark => pairs.Select(pair => (IsDark: isDark, pair.Text, pair.Behind, Contrast:
                GetContrast(GetColor(css, pair.Text, isDark), GetColor(css, pair.Behind, isDark)))))
            .Where(item => item.Contrast < 4.5);

        Assert.Empty(unreadable);
    }

    private static string GetColor(string css, string name, bool isDark)
    {
        var match = Regex.Match(css, $"--color-{name}: (?:light-dark\\((#[0-9a-f]{{6}}), (#[0-9a-f]{{6}})\\)|(#[0-9a-f]{{6}}));");
        Assert.True(match.Success, name);
        return match.Groups[3].Success ? match.Groups[3].Value : match.Groups[isDark ? 2 : 1].Value;
    }

    private static double GetContrast(string first, string second)
    {
        var (one, two) = (GetBrightness(first), GetBrightness(second));
        return (Math.Max(one, two) + 0.05) / (Math.Min(one, two) + 0.05);
    }

    private static double GetBrightness(string color)
    {
        double Get(int start)
        {
            var part = int.Parse(color.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Get(1) + 0.7152 * Get(3) + 0.0722 * Get(5);
    }
}
