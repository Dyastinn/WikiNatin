namespace WikiNatin.Data;

// Text to start a new page with. An Admin makes it from a page.
public class PageTemplate
{
    public long Id { get; set; }

    // Unique. Saving another page under the same name replaces the text.
    public required string Name { get; set; }

    // Cleaned like a page, and without images, because those belong to the page they are on.
    public required string Html { get; set; }

    public required DateTimeOffset UpdatedAt { get; set; }
}
