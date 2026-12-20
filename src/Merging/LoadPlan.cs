using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BextInstaller;

/// <summary>A mod.json, as far as it matters for loading.</summary>
public class LoadedMod
{
    public string Name;
    public string Folder;
    public string Dll;
    public List<string> DependsOn;
    public List<string> OptionallyDependsOn;
    public List<string> ConflictsWith;
}

/// <summary>Works out which mods ModTek will load, in which order, and what would go wrong.</summary>
public class LoadPlan
{
    private const string ModTek = "ModTek";

    private readonly Dictionary<string, LoadedMod> enabledMods = new();

    public readonly List<LoadedMod> Order = new();
    public readonly List<string> Problems = new();

    public LoadPlan(IEnumerable<string> modFolders)
    {
        foreach (var folder in modFolders)
        {
            // ModTek also loads mods that are in a folder of another mod.
            foreach (var modJson in FileTools.FilesIn(folder, "mod.json"))
            {
                AddMod(modJson);
            }
        }
        foreach (var mod in enabledMods.Values)
        {
            CheckMod(mod);
        }
        SortInLoadOrder();
    }

    private void AddMod(string modJson)
    {
        var folder = Path.GetDirectoryName(modJson);
        try
        {
            var json = JsonFile.Read(modJson);
            if ((bool?)json["Enabled"] == false)
            {
                return;
            }
            var mod = new LoadedMod
            {
                Name = (string)json["Name"],
                Folder = folder,
                Dll = (string)json["DLL"],
                DependsOn = json.Texts("DependsOn"),
                OptionallyDependsOn = json.Texts("OptionallyDependsOn"),
                ConflictsWith = json.Texts("ConflictsWith")
            };

            if (string.IsNullOrEmpty(mod.Name))
            {
                Problems.Add($"{FileTools.WithoutLongPathPrefix(folder)}: mod.json has no Name");
            }
            else if (enabledMods.TryGetValue(mod.Name, out var other))
            {
                Problems.Add(
                    $"Two mods are named \"{mod.Name}\": " +
                    $"{FileTools.WithoutLongPathPrefix(other.Folder)} and {FileTools.WithoutLongPathPrefix(folder)}");
            }
            else
            {
                enabledMods[mod.Name] = mod;
            }
        }
        catch (InstallException e)
        {
            Problems.Add(e.Message);
        }
    }

    private void CheckMod(LoadedMod mod)
    {
        foreach (var name in mod.DependsOn.Where(name => !IsInstalled(name)))
        {
            Problems.Add($"{mod.Name} needs {name}, which is not installed");
        }
        foreach (var name in mod.ConflictsWith.Where(enabledMods.ContainsKey))
        {
            Problems.Add($"{mod.Name} conflicts with {name}");
        }
        if (!string.IsNullOrEmpty(mod.Dll) && !File.Exists(FileTools.LongPath(mod.Folder, mod.Dll)))
        {
            Problems.Add($"{mod.Name}: {mod.Dll} is missing");
        }
    }

    private bool IsInstalled(string name) => name == ModTek || enabledMods.ContainsKey(name);

    /// <summary>
    /// Does what ModTek does (compared with the load_order.json it writes): go through the mods by lower-case name
    /// and load each one whose dependencies are loaded. Start over until a round loads nothing.
    /// </summary>
    private void SortInLoadOrder()
    {
        var loaded = new HashSet<string> { ModTek };
        var waiting = enabledMods.Values
            .Where(mod => mod.Name != ModTek) // it has a mod.json, but it is the loader itself
            .OrderBy(mod => mod.Name.ToLowerInvariant(), StringComparer.Ordinal)
            .ToList();

        bool CanLoad(LoadedMod mod) =>
            mod.DependsOn.All(loaded.Contains)
            && mod.OptionallyDependsOn.Where(enabledMods.ContainsKey).All(loaded.Contains);

        int loadedThisRound;
        do
        {
            loadedThisRound = 0;
            foreach (var mod in waiting.Where(CanLoad))
            {
                loaded.Add(mod.Name);
                Order.Add(mod);
                loadedThisRound++;
            }
            waiting.RemoveAll(mod => loaded.Contains(mod.Name));
        }
        while (loadedThisRound > 0);

        // Mods with a dependency that is not installed have been reported already.
        foreach (var mod in waiting.Where(mod => mod.DependsOn.All(IsInstalled)))
        {
            Problems.Add($"{mod.Name} would not load: it waits for a mod that does not load, or two mods wait for each other");
        }
    }
}
