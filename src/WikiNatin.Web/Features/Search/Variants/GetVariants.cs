using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

public record GetVariantsQuery;

// Text is as an Admin writes it: a group on each line. Version is another one when the list changed.
public record VariantList(string Text, string Version);

public class GetVariantsHandler(WikiDbContext db)
{
    public async Task<VariantList> HandleAsync(GetVariantsQuery query, CancellationToken cancellationToken)
    {
        var groups = await db.SpellingVariants
            .OrderBy(variant => variant.Id)
            .Select(variant => variant.Words)
            .ToListAsync(cancellationToken);
        var text = string.Join('\n', groups.Select(words => string.Join(' ', words)));
        return new VariantList(text, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
