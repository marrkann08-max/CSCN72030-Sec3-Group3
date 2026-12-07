using System.IO;

namespace Watershield.App;

/// <summary>Resolves WATERSHIELD's persistent storage directory.</summary>
public static class AppStorage
{
    /// <summary>Environment variable that can redirect persistent files for portable runs and tests.</summary>
    public const string DirectoryEnvironmentVariable = "WATERSHIELD_APP_DATA_DIR";

    /// <summary>Gets the configured directory, defaulting to the current user's local application data.</summary>
    public static string RootDirectory => ResolveRootDirectory(
        Environment.GetEnvironmentVariable(DirectoryEnvironmentVariable),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>Resolves a deterministic storage directory from an override or the user's local data folder.</summary>
    public static string ResolveRootDirectory(string? overrideDirectory, string localApplicationData)
    {
        string root = string.IsNullOrWhiteSpace(overrideDirectory)
            ? Path.Combine(localApplicationData, "WATERSHIELD")
            : overrideDirectory;
        return Path.GetFullPath(root);
    }
}
