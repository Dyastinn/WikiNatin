using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Features.Files;

// The files on disk. Every name is random, so nothing a person types becomes part of a path.
public class FileStore(IOptions<FileSettings> settings, IWebHostEnvironment environment)
{
    private readonly string root = Path.GetFullPath(settings.Value.Folder, environment.ContentRootPath);

    public string Folder => root;

    // False when the folder isn't there or belongs to someone else, such as a new folder in FILES_FOLDER.
    public bool CanSave()
    {
        var path = Path.Combine(root, $"check-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllBytes(path, []);
            File.Delete(path);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Returns the key to find it again. When saving fails, nothing stays behind.
    public async Task<string> SaveAsync(Stream content, CancellationToken cancellationToken)
    {
        var key = Guid.NewGuid().ToString("N");
        var path = GetPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; // Nobody can run it.
            }

            await using var file = new FileStream(path, options);
            await content.CopyToAsync(file, cancellationToken);
        }
        catch
        {
            Delete(key);
            throw;
        }

        return key;
    }

    // Null when it isn't on disk, such as after restoring only the database.
    public Stream? Open(string key)
    {
        var path = GetPath(key);
        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous)
            : null;
    }

    public void Delete(string key) => File.Delete(GetPath(key));

    // In folders by the first two characters, because one folder with everything gets slow.
    private string GetPath(string key) => Guid.TryParseExact(key, "N", out _)
        ? Path.Combine(root, key[..2], key)
        : throw new ArgumentException("Not a key of a file.", nameof(key));
}
