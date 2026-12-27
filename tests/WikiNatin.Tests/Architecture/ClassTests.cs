using System.Reflection;
using Microsoft.AspNetCore.Razor.Hosting;

namespace WikiNatin.Tests.Architecture;

// The shape of classes and pages ("Slices and CQRS" in docs/design/architecture.md).
public class ClassTests
{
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

    [Fact]
    public void Each_page_of_a_feature_is_in_the_folder_of_its_action()
    {
        // Such as /Features/Sections/Delete/Delete.cshtml. The home, error and styleguide pages have no actions.
        var pages = typeof(Program).Assembly.GetCustomAttributes<RazorCompiledItemAttribute>()
            .Where(item => item.Kind == "mvc.1.0.razor-page")
            .Select(item => item.Identifier)
            .Where(path => path is not ("/Features/Index.cshtml" or "/Features/Error.cshtml" or "/Features/Styleguide/Index.cshtml"))
            .ToList();

        Assert.NotEmpty(pages);
        Assert.DoesNotContain(pages, path => path.Split('/').Length != 5);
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
