using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

/// <summary>
/// Handles the files in which several mods each need their own lines, so that picking one mod's copy is not enough.
/// Works on the staging folder, after all mods have been added.
/// </summary>
public class SharedFileMerges
{
    private const string MissionControlSettings = "MissionControl/settings.json";
    private const string TimelineModJson = "BT_Extended_Timeline/mod.json";

    private readonly StagingFolder staging;
    private readonly Action<string> log;

    /// <summary>What was merged, for the report.</summary>
    public readonly List<string> Notes = new();

    public SharedFileMerges(StagingFolder staging, Action<string> log)
    {
        this.staging = staging;
        this.log = log;
    }

    public void Run(ISet<string> selectedIds)
    {
        if (selectedIds.Contains("cato-dialogue"))
        {
            RepairFactionList();
        }
        if (selectedIds.Contains("solaris"))
        {
            KeepSunkenHillsBoundary();
        }
        if (selectedIds.Contains("tbd") && selectedIds.Contains("solaris"))
        {
            AddSolarisFactionTag();
        }
        if (selectedIds.Contains("bn-missions"))
        {
            AddCombatPatrolTypes();
        }
        if (selectedIds.Contains("cato-argo") && selectedIds.Contains("ep"))
        {
            new ArgoCostMerge(staging.Mods, AddNote).Run();
        }
        if (selectedIds.Contains("lore"))
        {
            AddLorePackMarkers();
        }
        if (selectedIds.Contains("tbd"))
        {
            new BigDealAffinityMerge(staging, AddNote).Run();
        }
        FileTools.DeleteFolder(Path.Combine(staging.Root, StagingFolder.MergeInput)); // or it would be installed too
    }

    private string InMods(string path) => Path.Combine(staging.Mods, path);

    private void AddNote(string note)
    {
        Notes.Add(note);
        log("  " + note);
    }

    /// <summary>Rep Dialogue Variety's copy of this file lacks commas.</summary>
    private void RepairFactionList()
    {
        const string factionList = "BT_Extended_Timeline/enums/Faction.json";
        var text = JsonFile.ReadText(InMods(factionList));
        var addedCommas = JsonRepair.AddMissingCommas(ref text);
        if (addedCommas > 0)
        {
            JsonFile.WriteText(InMods(factionList), text);
            AddNote($"{factionList}: added {addedCommas} missing comma(s) in Rep Dialogue Variety's copy");
        }
    }

    /// <summary>The Expansion Pack's copy of these settings replaces the Mission Pack's, and lacks this entry.</summary>
    private void KeepSunkenHillsBoundary()
    {
        const string sunkenHills = "mapGeneral_sunkenHills_iTnd";
        var settings = JsonFile.Read(InMods(MissionControlSettings));
        var overrides = settings.RequireObject("ExtendedBoundaries").GetOrAddList("Overrides");
        var isPresent = overrides.Any(item => (string)item["MapId"] == sunkenHills && item["ContractTypeName"] == null);
        if (isPresent)
        {
            return;
        }
        overrides.Add(new JObject { ["MapId"] = sunkenHills, ["IncreaseBoundarySizeByPercentage"] = 0.5 });
        JsonFile.Write(InMods(MissionControlSettings), settings);
        AddNote($"{MissionControlSettings}: kept the Mission Pack's Sunken Hills map boundary");
    }

    /// <summary>
    /// This line is all that The Big Deal's Solaris 7 patch adds.
    /// Its own files are not used, because they would drop settings of CAC and the Expansion Pack.
    /// </summary>
    private void AddSolarisFactionTag()
    {
        var modJson = JsonFile.Read(InMods(TimelineModJson));
        var factionTags = modJson.RequireObject("Settings").RequireObject("FactionTags");
        if (factionTags["Solaris7"] != null)
        {
            return;
        }
        factionTags["Solaris7"] = "planet_faction_solaris7";
        JsonFile.Write(InMods(TimelineModJson), modJson);
        AddNote($"{TimelineModJson}: added The Big Deal's Solaris 7 faction tag");
    }

    private void AddCombatPatrolTypes()
    {
        const string customUnitsModJson = "CustomUnits/mod.json";
        string[] combatPatrolTypes =
        {
            "CombatPatrol", "CombatPatrolD2", "CombatPatrolD5", "CombatPatrolD8",
            "CombatPatrolSunkenD2", "CombatPatrolSunkenD5", "CombatPatrolSunkenD8"
        };

        var missionControl = JsonFile.Read(InMods(MissionControlSettings));
        foreach (var feature in new[] { "RandomSpawns", "AdditionalLances", "ExtendedLances", "DynamicWithdraw" })
        {
            missionControl.RequireObject(feature).GetOrAddList("ExcludeContractTypes").AddMissing(combatPatrolTypes);
        }
        JsonFile.Write(InMods(MissionControlSettings), missionControl);

        var customUnits = JsonFile.Read(InMods(customUnitsModJson));
        customUnits.RequireObject("Settings").GetOrAddList("ManualDeployForbidContractTypes").AddMissing(combatPatrolTypes);
        JsonFile.Write(InMods(customUnitsModJson), customUnits);

        AddNote("MissionControl and CustomUnits settings: added More Missions' Combat Patrol types, as its README asks");
    }

    private void AddLorePackMarkers()
    {
        const string flashpointSettings = "ColourfulFlashpoints/settings.json";
        const string prefix = "flashpointPrefix";
        var settings = JsonFile.Read(InMods(flashpointSettings));
        var markers = settings.GetOrAddList("markers");
        foreach (var number in new[] { 3, 4 })
        {
            var marker = JsonFile.Read(InMods($"Lore_Pack_4SW/settings/cfp-markers/fp_lp4sw_FamilyMatters{number}.json"));
            if (markers.All(other => (string)other[prefix] != (string)marker[prefix]))
            {
                markers.Add(marker);
            }
        }
        JsonFile.Write(InMods(flashpointSettings), settings);
        AddNote($"{flashpointSettings}: added the Lore Pack's two Family Matters markers, as its notes ask");
    }
}
