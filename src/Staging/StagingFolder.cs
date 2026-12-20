using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BextInstaller;

/// <summary>
/// The folder in which the complete result is built.
/// Nothing outside it changes until everything in it has been checked.
/// </summary>
public class StagingFolder
{
    /// <summary>Files in this folder are input for a merge. They are not installed themselves.</summary>
    public const string MergeInput = "@merge";

    public readonly string Root;
    public readonly FileOwners Owners = new();

    /// <summary>
    /// Where the asset bundles are now. At several GB each they are not copied in here,
    /// but moved into the new Mods folder at the very end.
    /// </summary>
    public readonly List<string> BundleFolders;

    public string Mods => Path.Combine(Root, "Mods");

    public StagingFolder(string root, List<string> bundleFolders)
    {
        Root = root;
        BundleFolders = bundleFolders;
        FileTools.DeleteFolder(root);
        Directory.CreateDirectory(FileTools.LongPath(Mods));
    }

    /// <summary>Reads every mod.json there is now. Files added later are not in the plan.</summary>
    public LoadPlan PlanLoading() => new(Directory.GetDirectories(Mods).Concat(BundleFolders));

    public void AddMods(List<Mod> mods, ISet<string> selectedIds, PackageReader packages, IInstallerUi ui)
    {
        foreach (var mod in mods.Where(mod => mod.IsAssetBundle))
        {
            Owners.ClaimFolder($"Mods/{mod.Bundle.Folder}", mod.Id);
        }

        var modsWithFiles = mods.Where(mod => !mod.IsAssetBundle).ToList();
        for (var i = 0; i < modsWithFiles.Count; i++)
        {
            var mod = modsWithFiles[i];
            ui.Log($"Adding {mod.Name}");
            ui.ShowProgress($"Adding {mod.Name}", i / (double)modsWithFiles.Count);
            AddMod(mod, selectedIds, packages, ui);
            StopOnCollision(mod);
        }
    }

    private void AddMod(Mod mod, ISet<string> selectedIds, PackageReader packages, IInstallerUi ui)
    {
        foreach (var folder in mod.RemoveFirst)
        {
            FileTools.DeleteFolder(Path.Combine(Mods, folder));
            Owners.RemoveFolder($"Mods/{folder}");
        }
        foreach (var rule in mod.Copy.Where(rule => rule.AppliesTo(selectedIds)))
        {
            foreach (var folder in packages.ListFolders(mod, rule))
            {
                Directory.CreateDirectory(FileTools.LongPath(Root, folder));
            }
            foreach (var file in packages.ListFiles(mod, rule))
            {
                ui.Cancellation.ThrowIfCancellationRequested();
                AddFile(mod, file);
            }
        }
    }

    private void AddFile(Mod mod, PackageFile file)
    {
        var path = FileTools.LongPath(Root, file.TargetPath);
        var content = file.ReadAllBytes();

        if (!ZipPaths.IsInFolder(file.TargetPath, MergeInput))
        {
            var mustWrite = Owners.ClaimFile(file.TargetPath, mod, () => FileContent.IsSame(path, File.ReadAllBytes(path), content));
            if (!mustWrite)
            {
                return;
            }
        }
        FileTools.CreateParentFolder(path);
        File.WriteAllBytes(path, content);
    }

    private void StopOnCollision(Mod mod)
    {
        if (Owners.Collisions.Count > 0)
        {
            throw new InstallException(
                $"File collision while adding {mod.Name}. Nothing in your game folder was changed.\n" +
                string.Join("\n", Owners.Collisions.Take(20)));
        }
    }
}
