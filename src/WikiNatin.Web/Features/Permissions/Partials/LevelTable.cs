using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Permissions;

// What _LevelTable.cshtml shows: a row for each space or role, with a choice of level.
public record LevelTable(string Heading, IReadOnlyList<LevelRow> Rows);

// Field is the name in the form. Without an id, the field is only the level. With one, it is a LevelChoice.
public record LevelRow(string Field, long? Id, IconName Icon, string Name, string? Note, AccessLevel Level);
