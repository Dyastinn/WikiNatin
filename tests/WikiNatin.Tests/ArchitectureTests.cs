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
}
