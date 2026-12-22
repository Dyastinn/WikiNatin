using Microsoft.AspNetCore.Mvc.ModelBinding;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Permissions;

// What _LevelTable.cshtml shows: a row for each space or role, with a choice of level.
public record LevelTable(string Heading, IReadOnlyList<LevelRow> Rows);

// Field is the name in the form. Without an id, the field is only the level. With one, it is a LevelChoice.
public record LevelRow(string Field, long? Id, IconName Icon, string Name, string? Note, AccessLevel Level);

// One row of the table, when the form is sent.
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
