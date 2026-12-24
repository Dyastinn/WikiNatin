namespace WikiNatin.Web.Features.Templates;

// What a new page can start from (_TemplateChoice.cshtml). Links has the address for each template.
public record TemplateChoice(IReadOnlyList<TemplateSummary> Templates, IReadOnlyDictionary<long, string> Links, long? ChosenId);
