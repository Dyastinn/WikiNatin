namespace WikiNatin.Web.Infrastructure;

// A file with the settings, for Windows without Docker (windows/wikinatin.ini). A Windows service has no good place for
// environment variables, and this file can be read only by who needs it.
public static class SettingsFile
{
    private const string Setting = "SettingsFile";

    // What is in the file wins. A file that is missing stops the app, because without its settings nothing works.
    public static void AddSettingsFile(this ConfigurationManager configuration)
    {
        if (configuration[Setting] is { Length: > 0 } path)
        {
            configuration.AddIniFile(Path.GetFullPath(path), optional: false, reloadOnChange: false);
        }
    }
}
