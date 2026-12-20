using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BextInstaller;

/// <summary>Installs a set of mods into a game folder, or undoes the last install.</summary>
public class Installer
{
    private const long SpareDiskSpace = 3L * 1024 * 1024 * 1024;

    private readonly GameFolder game;
    private readonly ModCatalog catalog;
    private readonly IInstallerUi ui;
    private readonly PackageStore packageStore;
    private readonly AssetBundleStore bundleStore;

    /// <param name="sourceFolders">Extra folders to look in for packages and asset bundles. They are only read.</param>
    public Installer(GameFolder game, ModCatalog catalog, IInstallerUi ui, List<string> sourceFolders, bool downloadsAllowed)
    {
        this.game = game;
        this.catalog = catalog;
        this.ui = ui;
        var downloader = new Downloader(ui, downloadsAllowed);
        packageStore = new PackageStore(game.Cache, sourceFolders, downloader, ui.Cancellation);
        bundleStore = new AssetBundleStore(game, sourceFolders, downloader, ui);
    }

    public void Install(List<string> chosenIds)
    {
        CheckGameFolder();
        UndoHalfFinishedRun();

        var selectedIds = catalog.WithRequirements(chosenIds);
        var mods = catalog.InInstallOrder(selectedIds);

        // The small packages come first, so that a missing browser download shows before 12 GB of asset bundles.
        var bundlesToFetch = FindMissingBundles(mods);
        CheckDiskSpace(bundlesToFetch);
        FetchPackages(mods);
        FetchBundles(bundlesToFetch);

        // Up to PutInPlace, only the installer's own folder changes.
        var staging = new StagingFolder(game.Staging, FindBundleFolders(mods));
        using (var packages = new PackageReader(packageStore))
        {
            staging.AddMods(mods, selectedIds, packages, ui);
        }
        ui.Log("Merging shared files");
        ui.ShowProgress("Merging shared files");
        var merges = new SharedFileMerges(staging, ui.Log);
        merges.Run(selectedIds);
        var loadPlan = CheckResult(staging);
        ui.Cancellation.ThrowIfCancellationRequested();

        var backup = PutInPlace(staging);

        InstallRecord.Save(game, backup, chosenIds);
        var report = new InstallReport
        {
            Mods = mods,
            MergeNotes = merges.Notes,
            Replacements = staging.Owners.Replacements,
            LoadOrder = loadPlan.Order,
            ModsNoLongerInstalled = FindModsNoLongerInstalled(backup)
        };
        report.Write(game, backup);
        ui.Log($"Report: {game.Report}");
        ui.ShowProgress("Done", 1);
    }

    /// <summary>
    /// Puts back the Mods folder and the game files from before the last install.
    /// When that install or its undo stopped half way, this finishes the undo.
    /// </summary>
    public void UndoLastInstall()
    {
        CheckGameFolder();
        var backup = Backup.FindLast(game) ?? throw new InstallException("There is no backup to put back.");
        Undo(backup);
        File.Delete(game.Report); // it describes the install that was undone

        ui.Log("The game folder is as it was before the last install.");
        if (FileTools.FolderExists(game.UnpackedBundles) && Directory.GetDirectories(game.UnpackedBundles).Length > 0)
        {
            ui.Log($"Asset bundles are kept for a next install. To free the space, delete {game.UnpackedBundles}.");
        }
        ui.ShowProgress("Done", 1);
    }

    private void Undo(Backup backup)
    {
        ui.Log($"Putting back {backup.Folder}");
        ui.ShowProgress("Putting back the backup");
        try
        {
            if (backup.State == BackupState.Installed)
            {
                // The undo moves the current Mods folder to the staging folder. A later run that was stopped may have left one.
                FileTools.DeleteFolder(game.Staging);
            }
            backup.Undo();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InstallException(
                "Not everything could be put back yet. Close programs that use the game folder and undo again: " +
                $"it goes on where it stopped.\n({e.Message})",
                e);
        }
        DeleteStagingFolder();
        InstallRecord.GoBackTo(game, Backup.FindLast(game));
    }

    private void CheckGameFolder()
    {
        var problem = GameFolder.FindProblem(game.Root);
        if (problem != null)
        {
            throw new InstallException(problem);
        }
    }

    private void UndoHalfFinishedRun()
    {
        var lastBackup = Backup.FindLast(game);
        if (lastBackup?.State == BackupState.Started)
        {
            ui.Log("An earlier run stopped half way. Undoing it first.");
            Undo(lastBackup);
        }
    }

    private List<Mod> FindMissingBundles(List<Mod> mods)
    {
        ui.ShowProgress("Checking what is already here");
        return mods.Where(mod => mod.IsAssetBundle && bundleStore.FindReady(mod.Bundle) == null).ToList();
    }

    private List<string> FindBundleFolders(List<Mod> mods)
    {
        return mods.Where(mod => mod.IsAssetBundle).Select(mod => bundleStore.FindReady(mod.Bundle)).ToList();
    }

    private void CheckDiskSpace(List<Mod> bundlesToFetch)
    {
        // While a bundle is unpacked, its zip is there as well. Zips are deleted one by one, so only the largest counts.
        var bundleSizes = bundlesToFetch.Select(mod => mod.Bundle.TotalBytes).ToList();
        var neededSpace = bundleSizes.Sum() + bundleSizes.DefaultIfEmpty(0).Max() + SpareDiskSpace;
        if (game.FreeDiskSpace < neededSpace)
        {
            throw new InstallException(
                $"Not enough disk space: {FileTools.FormatSize(neededSpace)} needed, " +
                $"{FileTools.FormatSize(game.FreeDiskSpace)} free on {Path.GetPathRoot(game.Root)}");
        }
    }

    private void FetchPackages(List<Mod> mods)
    {
        var browserDownloadsFirst = mods
            .Where(mod => !mod.IsAssetBundle)
            .OrderBy(mod => mod.Package.Kind == PackageKind.BrowserDownload ? 0 : 1);
        foreach (var mod in browserDownloadsFirst)
        {
            ui.Cancellation.ThrowIfCancellationRequested();
            ui.ShowProgress($"Checking {mod.Name}");
            packageStore.KeepInCache(mod);
        }
    }

    private void FetchBundles(List<Mod> bundlesToFetch)
    {
        for (var i = 0; i < bundlesToFetch.Count; i++)
        {
            bundleStore.Fetch(bundlesToFetch[i], $"{i + 1} of {bundlesToFetch.Count}");
        }
    }

    private LoadPlan CheckResult(StagingFolder staging)
    {
        ui.ShowProgress("Checking the result");
        var loadPlan = staging.PlanLoading();
        var affinityProblems = new AffinityFiles(staging, loadPlan).FindChassisInTwoAffinities()
            .Select(problem => $"MechAffinity would stop the game: {problem}");
        var problems = loadPlan.Problems.Concat(affinityProblems).ToList();
        if (problems.Count > 0)
        {
            throw new InstallException(
                "The finished set did not pass the checks. Nothing in your game folder was changed.\n" +
                string.Join("\n", problems.Take(20)));
        }
        ui.Log($"Checks passed: {staging.Owners.FileCount} files, {loadPlan.Order.Count} mods will load, no collisions.");
        return loadPlan;
    }

    /// <summary>Puts the finished set in the game folder. When anything fails, everything is put back.</summary>
    private Backup PutInPlace(StagingFolder staging)
    {
        ui.ShowProgress("Putting the new files in place");
        var backup = Backup.Create(game);
        try
        {
            ReplaceModsFolder(staging, backup);

            // With Mods moved out, what is left in the staging folder belongs in the game folder itself.
            foreach (var file in FileTools.FilesIn(staging.Root).ToList())
            {
                backup.InstallGameFile(file, FileTools.RelativePath(staging.Root, file));
            }
            backup.MarkInstalled();
        }
        catch (Exception e)
        {
            throw UndoFailedInstall(backup, e);
        }

        DeleteStagingFolder();
        return backup;
    }

    /// <summary>Cleans up after an install or undo that is done. A failure does not matter: the next run tries again.</summary>
    private void DeleteStagingFolder()
    {
        try
        {
            FileTools.DeleteFolder(game.Staging);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ui.Log($"{game.Staging} could not be deleted: {e.Message}");
        }
    }

    private void ReplaceModsFolder(StagingFolder staging, Backup backup)
    {
        if (Directory.Exists(game.Mods))
        {
            backup.RecordAndMoveFolder(game.Mods, backup.OldMods);
        }
        backup.RecordAndMoveFolder(staging.Mods, game.Mods);

        foreach (var bundleFolder in staging.BundleFolders)
        {
            var name = Path.GetFileName(bundleFolder);
            var wasInMods = Path.GetDirectoryName(bundleFolder).Equals(game.Mods, StringComparison.OrdinalIgnoreCase);
            backup.RecordAndMoveFolder(wasInMods ? Path.Combine(backup.OldMods, name) : bundleFolder, Path.Combine(game.Mods, name));
        }
    }

    private InstallException UndoFailedInstall(Backup backup, Exception cause)
    {
        ui.Log("Putting the files in place failed; undoing.");
        try
        {
            Undo(backup);
        }
        catch (InstallException undoError)
        {
            return new InstallException(
                $"The new files could not be put in place ({cause.Message}).\n{undoError.Message}\nYour files are in {backup.Folder}.",
                undoError);
        }
        return new InstallException(
            "The new files could not be put in place, so your game folder was put back as it was. " +
            $"Close programs that use the game folder and try again.\n({cause.Message})",
            cause);
    }

    private List<string> FindModsNoLongerInstalled(Backup backup)
    {
        if (!Directory.Exists(backup.OldMods))
        {
            return new List<string>();
        }
        var missingMods = Directory.GetDirectories(backup.OldMods)
            .Select(Path.GetFileName)
            .Where(name => !name.StartsWith(".") && !Directory.Exists(Path.Combine(game.Mods, name)))
            .ToList();
        if (missingMods.Count > 0)
        {
            ui.Log($"In your old Mods folder but not installed now: {string.Join(", ", missingMods)}. They are in {backup.OldMods}.");
        }
        return missingMods;
    }
}
