using Microsoft.AspNetCore.Mvc.ModelBinding;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// One row of _LevelTable.cshtml, when the form is sent.
public class LevelChoice
{
    [BindRequired]
    public long Id { get; set; }

    [BindRequired]
    public AccessLevel Level { get; set; }

    // The level when the page was opened. Only rows that differ are saved, so nobody undoes what someone else changed.
    public AccessLevel Before { get; set; }
}

public static class LevelChoices
{
    public static IReadOnlyList<LevelChoice> GetChanged(this IEnumerable<LevelChoice> choices) =>
        [.. choices.Where(choice => choice.Level != choice.Before).DistinctBy(choice => choice.Id)];
}
