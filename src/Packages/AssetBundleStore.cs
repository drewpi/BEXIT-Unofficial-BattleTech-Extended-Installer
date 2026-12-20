using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace BextInstaller;

/// <summary>
/// Finds the Community Asset Bundles (CABs). They are a 12 GB download, so a copy that is already on this PC is used again.
/// </summary>
public class AssetBundleStore
{
    private readonly GameFolder game;
    private readonly List<string> otherFolders;
    private readonly Downloader downloader;
    private readonly IInstallerUi ui;

    /// <param name="otherFolders">Game folders or Mods folders that may hold bundles. They are only read.</param>
    public AssetBundleStore(GameFolder game, IEnumerable<string> otherFolders, Downloader downloader, IInstallerUi ui)
    {
        this.game = game;
        this.otherFolders = otherFolders.Concat(InstalledGames.Find()).ToList();
        this.downloader = downloader;
        this.ui = ui;
    }

    /// <summary>Returns a complete bundle in this game folder, which only has to be moved, or null.</summary>
    public string FindReady(AssetBundle bundle)
    {
        var places = new[]
        {
            Path.Combine(game.Mods, bundle.Folder),
            Path.Combine(game.UnpackedBundles, bundle.Folder)
        };
        return places.FirstOrDefault(folder => IsComplete(folder, bundle));
    }

    /// <summary>Returns a complete bundle in another game folder, which has to be copied, or null.</summary>
    private string FindElsewhere(AssetBundle bundle)
    {
        return otherFolders
            .SelectMany(folder => new[] { Path.Combine(folder, bundle.Folder), Path.Combine(folder, "Mods", bundle.Folder) })
            .FirstOrDefault(folder => IsComplete(folder, bundle));
    }

    /// <summary>Copies or downloads a bundle into the installer's own folder.</summary>
    /// <param name="position">For the user: "3 of 13".</param>
    public void Fetch(Mod mod, string position)
    {
        var target = Path.Combine(game.UnpackedBundles, mod.Bundle.Folder);
        FileTools.DeleteFolder(target);

        var otherCopy = FindElsewhere(mod.Bundle);
        if (otherCopy != null)
        {
            ui.Log($"Asset bundle {position}: {mod.Name}, copied from {otherCopy}");
            CopyBundle(mod, otherCopy, target);
        }
        else
        {
            ui.Log($"Asset bundle {position}: {mod.Name} ({FileTools.FormatSize(mod.Bundle.TotalBytes)} unpacked)");
            DownloadBundle(mod, position);
        }

        if (!IsComplete(target, mod.Bundle))
        {
            FileTools.DeleteFolder(target);
            throw new InstallException($"{mod.Name}: the bundle does not have the expected files. Run the installer again.");
        }
    }

    private static bool IsComplete(string folder, AssetBundle bundle)
    {
        if (!FileTools.FolderExists(folder))
        {
            return false;
        }
        var files = BundleFiles(folder);
        return files.Count == bundle.FileCount && files.Sum(file => file.Length) == bundle.TotalBytes;
    }

    private static List<FileInfo> BundleFiles(string folder)
    {
        // ModTek writes modstate.json when a mod is switched on or off. It is not part of the bundle.
        return FileTools.FilesIn(folder)
            .Select(file => new FileInfo(file))
            .Where(file => file.Name != "modstate.json")
            .ToList();
    }

    private void CopyBundle(Mod mod, string source, string target)
    {
        var progress = new ByteProgress(ui, $"Copying {mod.Name}", mod.Bundle.TotalBytes);
        foreach (var file in BundleFiles(source))
        {
            var copy = FileTools.LongPath(target, FileTools.RelativePath(source, file.FullName));
            FileTools.CreateParentFolder(copy);
            file.CopyTo(copy);
            progress.Add(file.Length); // also stops here when the user cancels
        }
    }

    private void DownloadBundle(Mod mod, string position)
    {
        var zipFile = Path.Combine(game.Cache, mod.Package.CacheFileName);
        if (!File.Exists(zipFile))
        {
            downloader.Download(mod.Package.DownloadUrl, zipFile, $"{mod.Name} ({position})");
        }
        try
        {
            Unpack(mod, zipFile);
        }
        catch (InvalidDataException e)
        {
            File.Delete(zipFile);
            throw new InstallException($"{mod.Name}: the downloaded zip is damaged and was deleted. Run the installer again.", e);
        }
        File.Delete(zipFile);
    }

    private void Unpack(Mod mod, string zipFile)
    {
        using var zip = ZipPaths.OpenZip(zipFile);
        var progress = new ByteProgress(ui, $"Unpacking {mod.Name}", mod.Bundle.TotalBytes);
        foreach (var entry in zip.Entries)
        {
            var path = ZipPaths.WithoutTopFolder(ZipPaths.SafePath(entry));
            if (path.EndsWith("/") || !ZipPaths.IsInFolder(path, mod.Bundle.Folder))
            {
                continue;
            }
            var target = FileTools.LongPath(game.UnpackedBundles, path);
            FileTools.CreateParentFolder(target);
            entry.ExtractToFile(target);
            progress.Add(entry.Length); // also stops here when the user cancels
        }
    }
}
