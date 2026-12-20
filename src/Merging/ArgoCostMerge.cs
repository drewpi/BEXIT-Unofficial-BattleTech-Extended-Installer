using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

/// <summary>
/// Triple Argo Costs changes the difficulty settings of BEXT. The Expansion Pack's mods have their own copies of that file,
/// which load later and would undo it. This puts the same costs in those copies.
/// </summary>
public class ArgoCostMerge
{
    private const string SettingsFile = "StreamingAssets/data/constants/CareerDifficultySettings.json";
    private const string ChangedMod = "BT_Extended_Timeline";
    private static readonly string[] LaterMods = { "BTX_ExpansionPack", "BTX_PlayableVehicles" };
    private static readonly string[] CostConstants = { "ArgoUpgradeCostMultiplier", "ArgoMaintenanceMultiplier" };

    private readonly string modsFolder;
    private readonly Action<string> addNote;

    public ArgoCostMerge(string modsFolder, Action<string> addNote)
    {
        this.modsFolder = modsFolder;
        this.addNote = addNote;
    }

    public void Run()
    {
        var newCosts = FindCosts(ReadSettings(ChangedMod));
        if (newCosts.Count == 0)
        {
            throw new InstallException("Triple Argo Costs: its setting was not found.");
        }
        foreach (var mod in LaterMods.Where(mod => File.Exists(FileTools.LongPath(SettingsPath(mod)))))
        {
            var settings = ReadSettings(mod);
            CopyCosts(mod, newCosts, FindCosts(settings));
            JsonFile.Write(SettingsPath(mod), settings);
            addNote($"{mod}/{SettingsFile}: carried over Triple Argo Costs, which this later copy would undo");
        }
    }

    private static void CopyCosts(string mod, Dictionary<string, JToken> newCosts, Dictionary<string, JToken> costs)
    {
        foreach (var newCost in newCosts)
        {
            if (!costs.TryGetValue(newCost.Key, out var cost))
            {
                throw new InstallException($"{mod}: the Argo cost {newCost.Key} was not found.");
            }
            cost["ConstantValue"] = newCost.Value["ConstantValue"].DeepClone();
        }
    }

    private string SettingsPath(string mod) => Path.Combine(modsFolder, mod, SettingsFile);

    private JObject ReadSettings(string mod) => JsonFile.ReadWithMissingCommas(SettingsPath(mod));

    /// <summary>Returns the cost constants, by the option they belong to and their name.</summary>
    private static Dictionary<string, JToken> FindCosts(JObject settings)
    {
        var costs = new Dictionary<string, JToken>();
        var argoCostOptions = settings["difficultyList"]
            .Where(difficulty => (string)difficulty["ID"] == "diff_argoUpgradeCost")
            .SelectMany(difficulty => difficulty["Options"]);
        foreach (var option in argoCostOptions)
        {
            foreach (var constant in option["DifficultyConstants"])
            {
                var name = (string)constant["ConstantName"];
                if (CostConstants.Contains(name))
                {
                    costs.Add($"{option["ID"]}|{name}", constant);
                }
            }
        }
        return costs;
    }
}
