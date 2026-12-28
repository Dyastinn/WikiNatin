namespace WikiNatin.Data;

// Words that mean the same, but don't look alike, such as "hindi" and "d". Who searches one finds the others too.
public class SpellingVariant
{
    public long Id { get; set; }

    // In lower case, in the order an Admin wrote them.
    public required string[] Words { get; set; }
}
