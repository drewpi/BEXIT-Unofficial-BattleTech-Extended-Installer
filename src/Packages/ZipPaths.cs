using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace BextInstaller;

/// <summary>Paths with forward slashes, as they are in zip files and in catalog.json.</summary>
public static class ZipPaths
{
    /// <summary>
    /// The encoding of names that are not marked as UTF-8, according to the zip standard.
    /// Without it, .NET uses the language of this Windows, and the Expansion Pack's "Jäger" files get another name.
    /// </summary>
    private static readonly Encoding UnmarkedNames = Encoding.GetEncoding(437);

    public static ZipArchive OpenZip(string file) => ZipFile.Open(file, ZipArchiveMode.Read, UnmarkedNames);

    public static ZipArchive OpenZip(Stream content) => new(content, ZipArchiveMode.Read, leaveOpen: false, UnmarkedNames);

    /// <summary>GitHub puts everything in one top folder, named after the repository and the commit.</summary>
    public static string WithoutTopFolder(string path) => path.Substring(path.IndexOf('/') + 1);

    /// <summary>The path of a zip entry. Refuses paths that would end up outside the target folder.</summary>
    public static string SafePath(ZipArchiveEntry entry)
    {
        var path = entry.FullName.Replace('\\', '/');
        if (path.StartsWith("/") || path.Contains(":") || path.Split('/').Contains(".."))
        {
            throw new InstallException($"Unsafe path in a zip file: {path}");
        }
        return path;
    }

    /// <summary>True for everything in the folder, and for the folder itself.</summary>
    public static bool IsInFolder(string path, string folder)
    {
        return path.Equals(folder, StringComparison.OrdinalIgnoreCase)
               || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
    }
}
