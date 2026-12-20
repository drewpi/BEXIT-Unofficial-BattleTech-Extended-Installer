using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

/// <summary>
/// The AffinityDef files of MechAffinity: each lists the chassis that share one pilot affinity.
/// Several mods can have a file with the same name. The game then uses the one that loads last.
/// </summary>
public class AffinityFiles
{
    private readonly Dictionary<string, List<string>> copiesByName = new(StringComparer.OrdinalIgnoreCase);

    public AffinityFiles(StagingFolder staging, LoadPlan loadPlan)
    {
        // The asset bundles have no such files, and may not be changed.
        var stagedMods = loadPlan.Order.Where(mod => mod.Folder.StartsWith(FileTools.LongPath(staging.Mods)));
        foreach (var mod in stagedMods)
        {
            foreach (var file in FileTools.FilesIn(mod.Folder, "AffinityDef*.json"))
            {
                var name = Path.GetFileName(file);
                if (!copiesByName.TryGetValue(name, out var copies))
                {
                    copies = new List<string>();
                    copiesByName[name] = copies;
                }
                copies.Add(file);
            }
        }
    }

    /// <summary>Returns every mod's copy of this file, in load order.</summary>
    public List<string> FindCopies(string fileName)
    {
        return copiesByName.TryGetValue(fileName, out var copies)
            ? copies
            : throw new InstallException($"The Big Deal merge: no mod has {fileName}");
    }

    /// <summary>The chassis in every file the game uses.</summary>
    public IEnumerable<string> ChassisInUse() => copiesByName.Values.SelectMany(copies => ReadChassis(copies.Last()));

    /// <summary>Chassis in more than one affinity. With one of those, the game stops while loading.</summary>
    public List<string> FindChassisInTwoAffinities()
    {
        var filesByChassis = copiesByName
            .SelectMany(pair => ReadChassis(pair.Value.Last())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(chassis => new { Chassis = chassis, FileName = pair.Key }))
            .GroupBy(item => item.Chassis, item => item.FileName, StringComparer.OrdinalIgnoreCase);
        return filesByChassis
            .Where(files => files.Count() > 1)
            .Select(files => $"{files.Key} in {string.Join(", ", files)}")
            .ToList();
    }

    public static List<string> ReadChassis(string file) => JsonFile.Read(file)["affinityData"].Texts("chassisNames");

    public static JArray ChassisList(JObject affinityDef) => affinityDef.RequireObject("affinityData").GetOrAddList("chassisNames");
}
