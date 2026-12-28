namespace WikiNatin.Web.Infrastructure;

// Set by MigrationWorker once it has checked that all tables are up to date.
public class MigrationState
{
    private volatile bool isDone;

    public bool IsDone => isDone;

    public void MarkDone() => isDone = true;
}
