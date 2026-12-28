using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Navigation;

// A section or page in a list with items from different places (_ItemList.cshtml). Above are the names of the space and
// sections it is in, from the top down. LastEdit is only filled in for a list that shows it.
public record ListedItem(
    long Id, NodeKind Kind, string Title, bool IsPrivate, IReadOnlyList<string> Above, LastEdit? LastEdit = null);

// By is null when it is from before accounts.
public record LastEdit(DateTimeOffset At, Person? By);
