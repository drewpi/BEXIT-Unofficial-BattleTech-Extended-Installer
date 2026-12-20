using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

/// <summary>
/// The Big Deal ships whole copies of MechAffinity's files, which would undo what BEXT and the Expansion Pack have in them.
/// So those copies are not installed. Only what they add is put into the files that are there.
/// </summary>
public class BigDealAffinityMerge
{
    private const string SettingsFile = "MechAffinity/settings.json";

    private readonly StagingFolder staging;
    private readonly string bigDealFolder;
    private readonly Action<string> addNote;

    public BigDealAffinityMerge(StagingFolder staging, Action<string> addNote)
    {
        this.staging = staging;
        bigDealFolder = Path.Combine(staging.Root, StagingFolder.MergeInput, "MechAffinity");
        this.addNote = addNote;
    }

    public void Run()
    {
        var settings = MergeSettings();
        MergeChassis(settings);
    }

    private JObject MergeSettings()
    {
        var settingsPath = Path.Combine(staging.Mods, SettingsFile);
        var settingsJson = JsonFile.Read(settingsPath);
        var settings = settingsJson.RequireObject("affinitySettings");
        var bigDealSettings = JsonFile.Read(Path.Combine(bigDealFolder, "settings.json")).RequireObject("affinitySettings");

        var addedIds = AddMissingItems(settings, bigDealSettings, "affinityGroups", "affinityId")
            .Concat(AddMissingItems(settings, bigDealSettings, "prefabOverrides", "prefabId"))
            .ToList();
        if (addedIds.Count > 0)
        {
            JsonFile.Write(settingsPath, settingsJson);
            addNote($"{SettingsFile}: added The Big Deal's {string.Join(", ", addedIds)}");
        }
        return settings;
    }

    private static List<string> AddMissingItems(JObject settings, JObject bigDealSettings, string listName, string idName)
    {
        var list = settings.GetOrAddList(listName);
        var knownIds = list.Select(item => (string)item[idName]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var addedIds = new List<string>();
        foreach (var item in bigDealSettings.GetOrAddList(listName))
        {
            var id = (string)item[idName];
            if (knownIds.Add(id))
            {
                list.Add(item.DeepClone());
                addedIds.Add(id);
            }
        }
        return addedIds;
    }

    /// <summary>
    /// Adds The Big Deal's 'Mechs to the affinities. A chassis in two affinities stops the game while loading,
    /// so a chassis that already has a place somewhere is left there.
    /// </summary>
    private void MergeChassis(JObject settings)
    {
        var affinityFiles = new AffinityFiles(staging, staging.PlanLoading());
        var chassisInGroups = settings.GetOrAddList("affinityGroups").SelectMany(group => group.Texts("assemblyGroup"));
        var placedChassis = affinityFiles.ChassisInUse().Concat(chassisInGroups).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var chassisCount = 0;
        var fileCount = 0;
        foreach (var bigDealFile in FileTools.FilesIn(Path.Combine(bigDealFolder, "AffinityDefs"), "*.json").OrderBy(file => file))
        {
            var newChassis = AffinityFiles.ReadChassis(bigDealFile)
                .Where(chassis => !placedChassis.Contains(chassis))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (newChassis.Count == 0)
            {
                continue;
            }
            fileCount += AddChassis(affinityFiles.FindCopies(Path.GetFileName(bigDealFile)), newChassis);
            chassisCount += newChassis.Count;
            placedChassis.UnionWith(newChassis);
        }
        if (chassisCount > 0)
        {
            addNote($"MechAffinity: placed {chassisCount} Big Deal 'Mechs into the affinities in use ({fileCount} files)");
        }
    }

    /// <summary>Returns how many files were changed.</summary>
    private static int AddChassis(List<string> files, List<string> newChassis)
    {
        var changedFiles = 0;
        foreach (var file in files)
        {
            var affinityDef = JsonFile.Read(file);
            if (AffinityFiles.ChassisList(affinityDef).AddMissing(newChassis))
            {
                JsonFile.Write(file, affinityDef);
                changedFiles++;
            }
        }
        return changedFiles;
    }
}
