namespace WikiNatin.Web.Features.Pages;

// NewestNumber is the newest revision the person knew about when they pressed Restore. UserId is that person.
public record RestoreRevisionCommand(long PageId, int Number, int NewestNumber, long UserId);

public class RestoreRevisionHandler(GetPageHandler getPage, EditPageHandler editPage)
{
    // Restoring is an edit with the old title and text, so nothing in the history is lost.
    public async Task<EditPageResult> HandleAsync(RestoreRevisionCommand command, CancellationToken cancellationToken)
    {
        var old = await getPage.HandleAsync(new GetPageQuery(command.PageId, command.UserId, command.Number), cancellationToken);
        return old is null
            ? EditPageResult.PageNotFound
            : await editPage.HandleAsync(
                new EditPageCommand(command.PageId, command.NewestNumber, old.Title, old.Html, command.UserId), cancellationToken);
    }
}
