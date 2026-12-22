using Microsoft.Extensions.Localization;

namespace WikiNatin.Web.Infrastructure;

// All UI text. Each feature keeps its own next to its pages, and the start of a name says which file:
// "Pages.New" is in Features/Pages/PagesText.resx. A new file is found by itself.
public class FeatureText(IStringLocalizerFactory factory) : IStringLocalizer
{
    private const string FileEnding = "Text.resources";

    private readonly Dictionary<string, IStringLocalizer> files = typeof(FeatureText).Assembly
        .GetManifestResourceNames()
        .Where(file => file.EndsWith(FileEnding, StringComparison.Ordinal))
        .Select(file => file[..^".resources".Length])
        .ToDictionary(
            file => file[(file.LastIndexOf('.') + 1)..^"Text".Length],
            file => factory.Create(file, typeof(FeatureText).Assembly.GetName().Name!));

    public LocalizedString this[string name] =>
        FindFile(name)?[name] ?? new LocalizedString(name, name, resourceNotFound: true);

    public LocalizedString this[string name, params object[] arguments] =>
        FindFile(name)?[name, arguments] ?? new LocalizedString(name, name, resourceNotFound: true);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        files.Values.SelectMany(file => file.GetAllStrings(includeParentCultures));

    private IStringLocalizer? FindFile(string name) => files.GetValueOrDefault(name.Split('.')[0]);
}
