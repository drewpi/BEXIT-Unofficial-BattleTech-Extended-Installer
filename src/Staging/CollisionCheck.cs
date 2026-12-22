using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BextInstaller;

/// <summary>
/// Looks for file collisions in every set of mods a user can choose, without installing anything.
/// Meant for whoever changes catalog.json.
/// </summary>
public class CollisionCheck
{
    /// <summary>A file that more than one copy rule brings. Only these can collide.</summary>
    private class SharedFile
    {
        public string Path;
        public byte[] Content;
    }

    private readonly ModCatalog catalog;
    private readonly Dictionary<CopyRule, List<SharedFile>> sharedFiles;

    /// <summary>Every set needs the same few thousand comparisons, so each is only made once.</summary>
    private readonly ConcurrentDictionary<(SharedFile, SharedFile), bool> comparisons = new();

    /// <summary>What collides, and the first set it was seen in.</summary>
    private readonly ConcurrentDictionary<string, string> collisions = new();

    public CollisionCheck(ModCatalog catalog, PackageReader packages)
    {
        this.catalog = catalog;
        sharedFiles = FindSharedFiles(packages);
    }

    /// <summary>Returns true when no set has a collision.</summary>
    public bool Run(Action<string> log)
    {
        var setCount = 0;
        Parallel.ForEach(AllPossibleSets(), selectedIds =>
        {
            CheckSet(selectedIds);
            Interlocked.Increment(ref setCount);
        });

        var sharedPathCount = sharedFiles.Values
            .SelectMany(files => files.Select(file => file.Path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        log($"{setCount} possible sets checked. {sharedPathCount} paths are in more than one package.");
        foreach (var collision in collisions)
        {
            log($"COLLISION {collision.Key}   [first seen with: {collision.Value}]");
        }
        log(collisions.IsEmpty ? "No collisions." : $"{collisions.Count} collisions.");
        return collisions.IsEmpty;
    }

    private Dictionary<CopyRule, List<SharedFile>> FindSharedFiles(PackageReader packages)
    {
        var filesByRule = new Dictionary<CopyRule, List<PackageFile>>();
        foreach (var mod in catalog.Mods.Where(mod => !mod.IsAssetBundle))
        {
            foreach (var rule in mod.Copy)
            {
                filesByRule[rule] = packages.ListFiles(mod, rule)
                    .Where(file => !ZipPaths.IsInFolder(file.TargetPath, StagingFolder.MergeInput))
                    .ToList();
            }
        }
        var allFiles = filesByRule.Values.SelectMany(files => files).ToList();
        ReportFilesInBundleFolders(allFiles);

        var sharedPaths = allFiles
            .GroupBy(file => file.TargetPath, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return filesByRule.ToDictionary(
            pair => pair.Key,
            pair => pair.Value
                .Where(file => sharedPaths.Contains(file.TargetPath))
                .Select(file => new SharedFile { Path = file.TargetPath, Content = file.ReadAllBytes() })
                .ToList());
    }

    private void ReportFilesInBundleFolders(List<PackageFile> files)
    {
        foreach (var mod in catalog.Mods.Where(mod => mod.IsAssetBundle))
        {
            foreach (var file in files.Where(file => ZipPaths.IsInFolder(file.TargetPath, $"Mods/{mod.Bundle.Folder}")))
            {
                collisions[$"{file.TargetPath}: is in the folder of {mod.Id}"] = "any set";
            }
        }
    }

    private IEnumerable<HashSet<string>> AllPossibleSets()
    {
        var choices = ChoicesThatCanCollide();
        var combinationCount = 1 << choices.Count;
        for (var combination = 0; combination < combinationCount; combination++)
        {
            // Each bit of the number says whether one mod is chosen.
            var chosen = choices.Where((_, i) => (combination >> i & 1) == 1).ToList();
            var selectedIds = catalog.WithRequirements(chosen);

            // When requirements add another choice, the same set comes by again with that mod chosen. Only check it then.
            if (choices.Count(selectedIds.Contains) == chosen.Count)
            {
                yield return selectedIds;
            }
        }
    }

    /// <summary>
    /// A mod whose files no other package has cannot collide, so it does not have to be in every set.
    /// Without this the number of sets doubles with every mod that is added. A mod that a copy rule mentions still counts:
    /// the rule decides which files are copied.
    /// </summary>
    private List<string> ChoicesThatCanCollide()
    {
        var mentioned = catalog.Mods
            .SelectMany(mod => mod.Copy)
            .SelectMany(rule => rule.NotWithAny.Concat(new[] { rule.OnlyWith, rule.NotWith }))
            .Where(id => id != null)
            .ToHashSet();
        var withSharedFiles = catalog.Mods
            .Where(mod => mod.Copy.Any(rule => sharedFiles.TryGetValue(rule, out var files) && files.Count > 0))
            .Select(mod => mod.Id)
            .ToHashSet();
        return catalog.Choices
            .Select(mod => mod.Id)
            .Where(id => mentioned.Contains(id) || withSharedFiles.Contains(id) || MayReplaceOthers(catalog.Find(id)))
            .ToList();
    }

    private static bool MayReplaceOthers(Mod mod) => mod.MayReplace.Count > 0;

    private void CheckSet(HashSet<string> selectedIds)
    {
        var owners = new FileOwners();
        var currentFiles = new Dictionary<string, SharedFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in catalog.InInstallOrder(selectedIds).Where(mod => !mod.IsAssetBundle))
        {
            foreach (var folder in mod.RemoveFirst)
            {
                owners.RemoveFolder($"Mods/{folder}");
            }
            foreach (var file in mod.Copy.Where(rule => rule.AppliesTo(selectedIds)).SelectMany(rule => sharedFiles[rule]))
            {
                var mustWrite = owners.ClaimFile(file.Path, mod, () => IsSame(currentFiles[file.Path], file));
                if (mustWrite)
                {
                    currentFiles[file.Path] = file;
                }
            }
        }
        foreach (var collision in owners.Collisions)
        {
            var choices = selectedIds.Where(id => !catalog.Find(id).AlwaysInstalled);
            collisions.TryAdd(collision, string.Join(", ", choices));
        }
    }

    private bool IsSame(SharedFile first, SharedFile second)
    {
        return comparisons.GetOrAdd((first, second), _ => FileContent.IsSame(first.Path, first.Content, second.Content));
    }
}
