namespace WikiNatin.Web.Features.Export;

public enum ExportFormat
{
    Html,
    Markdown,
}

public static class ExportFormats
{
    // The end of the name of every page in the zip.
    public static string GetEnding(this ExportFormat format) => format == ExportFormat.Markdown ? ".md" : ".html";
}
