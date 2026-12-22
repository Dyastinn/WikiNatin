namespace WikiNatin.Web.Features.Permissions;

public static class LevelChoices
{
    public static IReadOnlyList<LevelChoice> GetChanged(this IEnumerable<LevelChoice> choices) =>
        [.. choices.Where(choice => choice.Level != choice.Before).DistinctBy(choice => choice.Id)];
}
