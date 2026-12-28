using System.ComponentModel.DataAnnotations;

namespace WikiNatin.Web.Features.Files;

// The "Files" part of the configuration, for who installs the app. What an Admin sets in the app is in UploadLimits.
public class FileSettings
{
    // Outside the folders the web server sends files from. In Docker, a volume or the folder of FILES_FOLDER.
    [Required]
    public string Folder { get; set; } = "/data/files";

    // Protects the server: an Admin can't allow bigger files than this.
    [Range(1, 1000)]
    public int MaxMegabytes { get; set; } = 100;

    // Where ClamAV checks uploads for viruses, such as scan:3310. Without it, they are not checked.
    [RegularExpression(@".+:[0-9]{1,5}")]
    public string? ScannerAddress { get; set; }
}
