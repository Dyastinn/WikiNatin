using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record DeleteDraftCommand(long UserId, DraftPlace Place);

public class DeleteDraftHandler(WikiDbContext db)
{
    // Really deletes it. Does nothing when there is no draft. Without a cancellation token, because closing the
    // browser right after saving a page must not leave its draft behind.
    public Task HandleAsync(DeleteDraftCommand command) =>
        db.PageDrafts.Of(command.UserId, command.Place).ExecuteDeleteAsync(CancellationToken.None);
}
