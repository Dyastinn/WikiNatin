using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;

namespace WikiNatin.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Pages_use_handlers_and_never_the_database_directly()
    {
        var pages = typeof(Program).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(PageModel)))
            .ToList();

        var pagesWithDatabase = pages
            .Where(page => page.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Any(parameter => parameter.ParameterType == typeof(WikiDbContext)))
            .Select(page => page.FullName);

        Assert.NotEmpty(pages);
        Assert.Empty(pagesWithDatabase);
    }

    [Fact]
    public void A_feature_only_gets_handlers_of_other_features()
    {
        var wrong = typeof(Program).Assembly.GetTypes()
            .Where(type => GetFeature(type) is not null)
            .SelectMany(type => type.GetConstructors()
                .Where(_ => !type.IsAssignableTo(typeof(IEquatable<>).MakeGenericType(type))) // Records only hold data.
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => parameter.ParameterType)
                .Where(used => GetFeature(used) is { } feature && feature != GetFeature(type) && !used.Name.EndsWith("Handler"))
                .Select(used => $"{type.FullName} uses {used.FullName}"));

        Assert.Empty(wrong);
    }

    // Null for what belongs to no feature. Shared is for all of them.
    private static string? GetFeature(Type type)
    {
        const string Features = "WikiNatin.Web.Features.";
        return type.Namespace?.StartsWith(Features) == true && type.Namespace != $"{Features}Shared"
            ? type.Namespace[Features.Length..]
            : null;
    }
}
