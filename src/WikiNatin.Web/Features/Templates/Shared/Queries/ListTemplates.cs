using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Templates;

public record ListTemplatesQuery;

public record TemplateSummary(long Id, string Name, DateTimeOffset UpdatedAt);

public class ListTemplatesHandler(WikiDbContext db)
{
    // Not split into pages: SaveTemplateHandler allows a limited number.
    public async Task<IReadOnlyList<TemplateSummary>> HandleAsync(ListTemplatesQuery query, CancellationToken cancellationToken) =>
        await db.PageTemplates
            .OrderBy(template => template.Name)
            .Select(template => new TemplateSummary(template.Id, template.Name, template.UpdatedAt))
            .ToListAsync(cancellationToken);
}
