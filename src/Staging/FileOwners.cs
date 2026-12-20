using System;
using System.Collections.Generic;
using System.Linq;

namespace BextInstaller;

/// <summary>One mod's file that replaced another mod's file, as a ReplaceRule allows.</summary>
public class Replacement
{
    public string Path;
    public List<string> PreviousOwners;
    public string NewOwner;
    public string Reason;
}

/// <summary>
/// Keeps track of which mod each file belongs to. A second mod may only bring the same file when the content is the same,
/// or when one of its ReplaceRules names that path and the mod it belongs to. Anything else is a collision.
/// Upper and lower case make no difference, as in Windows.
/// </summary>
public class FileOwners
{
    private readonly Dictionary<string, HashSet<string>> ownersByPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> ownerByFolder = new(StringComparer.OrdinalIgnoreCase);

    public readonly List<string> Collisions = new();
    public readonly List<Replacement> Replacements = new();

    public int FileCount => ownersByPath.Count;

    /// <summary>Gives a whole folder to one mod. Used for asset bundles, whose files are not listed one by one.</summary>
    public void ClaimFolder(string folder, string modId)
    {
        if (ownerByFolder.TryGetValue(folder, out var otherMod))
        {
            Collisions.Add($"{folder}: belongs to both {otherMod} and {modId}");
        }
        ownerByFolder[folder] = modId;
    }

    /// <summary>Returns false when the file is there already with the same content, so that there is nothing to write.</summary>
    public bool ClaimFile(string path, Mod mod, Func<bool> hasSameContent)
    {
        foreach (var claimedFolder in ownerByFolder.Where(pair => ZipPaths.IsInFolder(path, pair.Key)))
        {
            Collisions.Add($"{path}: {mod.Id} writes into the folder of {claimedFolder.Value}");
        }

        if (!ownersByPath.TryGetValue(path, out var owners))
        {
            ownersByPath[path] = new HashSet<string> { mod.Id };
            return true;
        }
        if (hasSameContent())
        {
            owners.Add(mod.Id);
            return false;
        }

        var rule = mod.MayReplace.FirstOrDefault(candidate => owners.Contains(candidate.Of) && candidate.Allows(path));
        if (rule == null)
        {
            Collisions.Add($"{path}: {string.Join("+", owners)} and {mod.Id} both have it, with different content");
        }
        else
        {
            Replacements.Add(new Replacement { Path = path, PreviousOwners = owners.ToList(), NewOwner = mod.Id, Reason = rule.Because });
        }
        ownersByPath[path] = new HashSet<string> { mod.Id };
        return true;
    }

    public void RemoveFolder(string folder)
    {
        var paths = ownersByPath.Keys.Where(path => ZipPaths.IsInFolder(path, folder)).ToList();
        foreach (var path in paths)
        {
            ownersByPath.Remove(path);
        }
    }
}
