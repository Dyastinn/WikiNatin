namespace WikiNatin.Data;

// A word that is in the newest version of a page, or was. Finds the words that look like a misspelled one. The database
// adds them when a version is saved.
public class SearchWord
{
    public required string Word { get; set; }

    // The word without hyphens, so "naglogin" and "nag-login" are the same. The database fills it in.
    public string Letters { get; set; } = "";
}
