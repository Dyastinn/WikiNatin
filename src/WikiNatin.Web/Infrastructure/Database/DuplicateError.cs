using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WikiNatin.Web.Infrastructure;

public static class DuplicateError
{
    // Whether a unique index refused the save, because someone else saved the same at that moment.
    public static bool IsDuplicate(this DbUpdateException error) =>
        error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
