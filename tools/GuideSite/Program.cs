using WikiNatin.GuideSite;

// Makes the guide site: fills an empty WikiNatin with the pages of Content/ and the install guides of docs/, and saves what
// it shows as files. See README.md.
if (args.Length != 4)
{
    Console.Error.WriteLine("Use: dotnet run --project tools/GuideSite -- <address of an empty WikiNatin> <folder of the repository> <folder for the site> <path of the site, such as /WikiNatin>");
    return 1;
}

var address = new Uri(args[0]);
var repository = args[1];

// The guides first, so the home page shows the examples as the newest pages.
GuideSpace[] spaces =
[
    InstallGuide.Read(Path.Combine(repository, "docs")),
    .. Content.Read(Path.Combine(repository, "tools/GuideSite/Content")),
];

var places = await new WikiFiller(address).FillAsync(spaces);
var count = await new SiteWriter(places, args[2], args[3].TrimEnd('/'))
    .WriteAsync(Path.Combine(repository, "tools/GuideSite/Assets"));
Console.WriteLine($"Saved {count} pages in {args[2]}.");
return 0;
