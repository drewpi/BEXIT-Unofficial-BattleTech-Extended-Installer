using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace BextInstaller;

public static class FileTools
{
    private const string LongPathPrefix = @"\\?\";

    /// <summary>Some mod files end up with paths of more than 260 characters. Windows only accepts those with a prefix.</summary>
    public static string LongPath(string path)
    {
        if (path.StartsWith(LongPathPrefix))
        {
            return path;
        }
        path = Path.GetFullPath(path);
        return path.StartsWith(@"\\")
            ? LongPathPrefix + @"UNC\" + path.Substring(2)
            : LongPathPrefix + path;
    }

    /// <summary>Joins a folder and a path with forward slashes, as used in zips and in catalog.json.</summary>
    public static string LongPath(string folder, string pathWithSlashes)
    {
        return LongPath(Path.Combine(folder, pathWithSlashes.Replace('/', '\\')));
    }

    /// <summary>For messages to the user.</summary>
    public static string WithoutLongPathPrefix(string path) => path.Replace(LongPathPrefix, "");

    public static IEnumerable<string> FilesIn(string folder, string pattern = "*")
    {
        return Directory.EnumerateFiles(LongPath(folder), pattern, SearchOption.AllDirectories);
    }

    public static string RelativePath(string folder, string fileInFolder)
    {
        return LongPath(fileInFolder).Substring(LongPath(folder).Length + 1);
    }

    public static void CreateParentFolder(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LongPath(path)));
    }

    public static void MoveFolder(string from, string to)
    {
        CreateParentFolder(to);
        Directory.Move(LongPath(from), LongPath(to));
    }

    public static bool FolderExists(string folder) => Directory.Exists(LongPath(folder));

    public static void DeleteFolder(string folder)
    {
        if (!FolderExists(folder))
        {
            return;
        }
        foreach (var file in FilesIn(folder))
        {
            // Windows refuses to delete read-only files.
            if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
        Directory.Delete(LongPath(folder), true);
    }

    public static string Sha256(Stream stream)
    {
        using var algorithm = SHA256.Create();
        return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    public static string Sha256OfFile(string path)
    {
        using var stream = File.OpenRead(LongPath(path));
        return Sha256(stream);
    }

    public static string FormatSize(long bytes)
    {
        const double megabyte = 1024 * 1024;
        const double gigabyte = 1024 * megabyte;
        return bytes >= gigabyte ? $"{bytes / gigabyte:0.0} GB" : $"{bytes / megabyte:0.0} MB";
    }
}
