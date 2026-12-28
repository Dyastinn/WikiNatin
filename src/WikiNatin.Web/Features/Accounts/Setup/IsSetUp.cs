using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

public class IsSetUpHandler(WikiDbContext db, SetupState state)
{
    public async Task<bool> HandleAsync(CancellationToken cancellationToken)
    {
        if (!state.IsDone && await db.Users.AnyAsync(cancellationToken))
        {
            state.MarkDone();
        }

        return state.IsDone;
    }
}
