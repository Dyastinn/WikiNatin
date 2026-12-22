using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Accounts;

// Remembers that a user exists, so the database isn't asked on every request.
// That never changes back, because users are disabled, not deleted.
public class SetupState
{
    private volatile bool isDone;

    public bool IsDone => isDone;

    public void MarkDone() => isDone = true;
}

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
