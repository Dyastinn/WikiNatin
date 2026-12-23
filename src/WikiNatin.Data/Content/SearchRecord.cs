namespace WikiNatin.Data;

// What someone searched for, to see what the wiki misses. Never who, and only the day, so it can't be matched with
// other records of what someone did. Gone after a year.
public class SearchRecord
{
    // Random, because it is in the links of the results. Nobody can guess the one of someone else.
    public Guid Id { get; set; }

    // As typed, but in lowercase.
    public required string Words { get; set; }

    // How many pages the person could see.
    public required int FoundCount { get; set; }

    public required DateOnly SearchedOn { get; set; }

    // The page opened from the results. With more than one, the last.
    public long? OpenedPageId { get; set; }
    public Node? OpenedPage { get; set; }
}
