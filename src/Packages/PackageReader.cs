using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace BextInstaller;

/// <summary>Works out which files of a package go where. Keeps the zips open until it is disposed.</summary>
public class PackageReader : IDisposable
{
    private static readonly Regex PictureFile = new(@"\.(png|dds)$", RegexOptions.IgnoreCase);

    private readonly PackageStore store;
    private readonly Dictionary<string, ZipArchive> openZips = new();

    public PackageReader(PackageStore store)
    {
        this.store = store;
    }

    public void Dispose()
    {
        foreach (var zip in openZips.Values)
        {
            zip.Dispose();
        }
    }

    public List<PackageFile> ListFiles(Mod mod, CopyRule rule)
    {
        var files = new List<PackageFile>();
        foreach (var entry in OpenZip(mod, rule.InsideZip).Entries)
        {
            var path = ZipPaths.SafePath(entry);
            var target = path.EndsWith("/") ? null : FindTarget(mod, rule, path);
            if (target != null)
            {
                files.Add(new PackageFile(entry, target));
            }
        }
        if (files.Count == 0)
        {
            throw new InstallException($"{mod.Name}: nothing found under \"{rule.From}\" in the package.");
        }
        return files;
    }

    /// <summary>The folders in the package. Some mods name a folder in mod.json that they ship empty, so these matter too.</summary>
    public List<string> ListFolders(Mod mod, CopyRule rule)
    {
        return OpenZip(mod, rule.InsideZip).Entries
            .Select(ZipPaths.SafePath)
            .Where(path => path.EndsWith("/"))
            .Select(path => FindTarget(mod, rule, path))
            .Where(target => target != null)
            .ToList();
    }

    /// <summary>Returns the path in the game folder, or null when the rule does not copy this file or folder.</summary>
    private static string FindTarget(Mod mod, CopyRule rule, string path)
    {
        if (mod.Package.Kind == PackageKind.GitHubSource && rule.InsideZip == null)
        {
            path = ZipPaths.WithoutTopFolder(path);
        }
        path = path.TrimEnd('/');
        if (path == "" || path.StartsWith(".git"))
        {
            return null;
        }

        if (rule.From != "")
        {
            if (!ZipPaths.IsInFolder(path, rule.From) || path.Length == rule.From.Length)
            {
                return null;
            }
            path = path.Substring(rule.From.Length + 1);
        }
        if (rule.Skip.Any(skipped => ZipPaths.IsInFolder(path, skipped)))
        {
            return null;
        }

        if (rule.FlattenPicturesWithPrefix != null)
        {
            if (!PictureFile.IsMatch(path) || rule.SkipPicturesWith.Any(word => ContainsIgnoringCase(path, word)))
            {
                return null;
            }
            path = rule.FlattenPicturesWithPrefix + Regex.Replace(path, "[/ ]+", "_");
        }

        // Many packages have a README or LICENSE next to their mod folders. Those do not belong in Mods itself.
        var isLooseFileInMods = rule.To == "Mods" && !path.Contains("/");
        if (isLooseFileInMods)
        {
            return null;
        }
        return rule.To == "" ? path : $"{rule.To}/{path}";
    }

    private static bool ContainsIgnoringCase(string text, string word)
    {
        return text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private ZipArchive OpenZip(Mod mod, string insideZip)
    {
        var packageName = mod.Package.CacheFileName;
        if (!openZips.TryGetValue(packageName, out var package))
        {
            package = ZipPaths.OpenZip(store.Get(mod));
            openZips[packageName] = package;
        }
        if (insideZip == null)
        {
            return package;
        }

        var innerName = $"{packageName}|{insideZip}";
        if (!openZips.TryGetValue(innerName, out var innerZip))
        {
            innerZip = OpenInnerZip(mod, package, insideZip);
            openZips[innerName] = innerZip;
        }
        return innerZip;
    }

    private static ZipArchive OpenInnerZip(Mod mod, ZipArchive package, string namePattern)
    {
        var regex = FilePattern.ToRegex(namePattern);
        var matches = package.Entries.Where(entry => regex.IsMatch(entry.FullName)).ToList();
        if (matches.Count != 1)
        {
            throw new InstallException($"{mod.Name}: expected one \"{namePattern}\" inside the zip, found {matches.Count}.");
        }
        return ZipPaths.OpenZip(new MemoryStream(PackageFile.ReadAllBytes(matches[0])));
    }
}
