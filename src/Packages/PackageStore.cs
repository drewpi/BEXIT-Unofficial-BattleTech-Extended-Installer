using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace BextInstaller;

/// <summary>Finds packages on this PC or downloads them, and checks that they are the pinned version.</summary>
public class PackageStore
{
    /// <summary>
    /// Results of earlier checks. The window looks for the browser downloads every few seconds,
    /// and hashing 160 MB each time would make it stutter.
    /// </summary>
    private static readonly Dictionary<string, bool> CheckedFiles = new();

    private readonly string cacheFolder;
    private readonly List<string> searchFolders;
    private readonly Downloader downloader;
    private readonly CancellationToken cancellation;

    public PackageStore(string cacheFolder, IEnumerable<string> extraSearchFolders, Downloader downloader, CancellationToken cancellation)
    {
        this.cacheFolder = cacheFolder;
        this.downloader = downloader;
        this.cancellation = cancellation;
        searchFolders = extraSearchFolders
            .Concat(UsualDownloadFolders())
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<string> UsualDownloadFolders()
    {
        // The Downloads folder can be moved. .NET Framework has no constant for it, Windows only has this id.
        const string shellFolders = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";
        const string downloadsId = "{374DE290-123F-4565-9164-39C4925E467B}";
        if (Registry.GetValue(shellFolders, downloadsId, null) is string downloads)
        {
            yield return downloads;
        }
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        yield return AppDomain.CurrentDomain.BaseDirectory;
    }

    /// <summary>Returns the path of a checked copy of the mod's package. Downloads it when this PC has none.</summary>
    public string Get(Mod mod)
    {
        return FindLocalFile(mod.Package) ?? Download(mod);
    }

    /// <summary>Makes sure the package is in the cache, so a later install does not depend on the Downloads folder.</summary>
    public void KeepInCache(Mod mod)
    {
        var file = Get(mod);
        var cachedFile = CachedFile(mod.Package);
        if (!file.Equals(cachedFile, StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(cacheFolder);
            File.Copy(file, cachedFile, true);
        }
    }

    /// <summary>Returns the path of a checked copy of the package on this PC, or null.</summary>
    public string FindLocalFile(Package package)
    {
        var cachedFile = new FileInfo(CachedFile(package));
        if (cachedFile.Exists && IsPinnedVersion(package, cachedFile))
        {
            return cachedFile.FullName;
        }
        return searchFolders
            .SelectMany(ZipFilesIn)
            .FirstOrDefault(file => CouldBe(package, file) && IsPinnedVersion(package, file))
            ?.FullName;
    }

    private string CachedFile(Package package) => Path.Combine(cacheFolder, package.CacheFileName);

    private static FileInfo[] ZipFilesIn(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).GetFiles("*.zip");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A search folder that cannot be read is the same as one without packages.
            return Array.Empty<FileInfo>();
        }
    }

    /// <summary>A quick test, to avoid hashing every zip in the Downloads folder.</summary>
    private static bool CouldBe(Package package, FileInfo file)
    {
        if (package.Kind == PackageKind.BrowserDownload)
        {
            // Browsers rename files ("... (1).zip"), so the name does not matter here.
            return file.Length == package.Size;
        }
        var repositoryName = package.Repository.Split('/')[1];
        var possibleNames = package.Kind == PackageKind.GitHubRelease
            ? new[] { package.CacheFileName, package.File }
            : new[] { package.CacheFileName, $"{repositoryName}-{package.Commit}.zip" }; // the second is what a browser calls it
        return possibleNames.Contains(file.Name, StringComparer.OrdinalIgnoreCase);
    }

    private bool IsPinnedVersion(Package package, FileInfo file)
    {
        var expectedHash = package.Kind == PackageKind.GitHubSource ? package.ContentHash : package.Sha256;
        var key = $"{expectedHash}|{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}";
        if (CheckedFiles.TryGetValue(key, out var isPinned))
        {
            return isPinned;
        }
        try
        {
            var hash = package.Kind == PackageKind.GitHubSource
                ? HashContents(file.FullName, cancellation)
                : FileTools.Sha256OfFile(file.FullName);
            isPinned = hash == expectedHash;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            // Not a whole zip, or a browser is still writing it. Not remembered, so that it is tried again later.
            return false;
        }
        CheckedFiles[key] = isPinned;
        return isPinned;
    }

    private string Download(Mod mod)
    {
        var package = mod.Package;
        if (package.Kind == PackageKind.BrowserDownload)
        {
            throw new InstallException(
                $"{mod.Name}: \"{package.File}\" was not found. Download it from\n{package.Page}\n" +
                $"and leave it in your Downloads folder. It must be version {package.Version}; another version has different files.");
        }

        var file = CachedFile(package);
        downloader.Download(package.DownloadUrl, file, mod.Name);
        if (!IsPinnedVersion(package, new FileInfo(file)))
        {
            File.Delete(file);
            throw new InstallException(
                $"{mod.Name}: the download does not match the version this installer was tested with, so it was deleted.\n" +
                package.DownloadUrl);
        }
        return file;
    }

    /// <summary>
    /// Hashes the files inside a repository archive. GitHub may pack the same commit into different zip bytes,
    /// so the hash of the zip itself is of no use.
    /// </summary>
    public static string HashContents(string zipFile, CancellationToken cancellation)
    {
        using var zip = ZipPaths.OpenZip(zipFile);
        var lines = new List<string>();
        foreach (var entry in zip.Entries.Where(entry => !entry.FullName.EndsWith("/")))
        {
            cancellation.ThrowIfCancellationRequested();
            using var content = entry.Open();
            lines.Add(ZipPaths.WithoutTopFolder(entry.FullName) + "\n" + FileTools.Sha256(content));
        }
        lines.Sort(StringComparer.Ordinal);
        return FileTools.Sha256(new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\n", lines))));
    }
}
