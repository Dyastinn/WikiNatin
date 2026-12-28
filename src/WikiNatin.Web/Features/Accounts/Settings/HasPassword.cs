using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

public record HasPasswordQuery(long UserId);

public class HasPasswordHandler(WikiDbContext db)
{
    // False for someone who only signs in with their company account.
    public Task<bool> HandleAsync(HasPasswordQuery query, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(user => user.Id == query.UserId && user.PasswordHash != null, cancellationToken);
}
