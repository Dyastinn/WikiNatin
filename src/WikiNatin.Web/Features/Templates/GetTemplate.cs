using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Templates;

public record GetTemplateQuery(long Id);

public class GetTemplateHandler(WikiDbContext db)
{
    // The HTML. Null when there is no such template. Everyone who can write a page may use every template.
    public Task<string?> HandleAsync(GetTemplateQuery query, CancellationToken cancellationToken) =>
        db.PageTemplates
            .Where(template => template.Id == query.Id)
            .Select(template => template.Html)
            .SingleOrDefaultAsync(cancellationToken);
}
