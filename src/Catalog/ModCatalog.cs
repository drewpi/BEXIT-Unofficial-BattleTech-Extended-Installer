using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace BextInstaller;

/// <summary>The contents of catalog.json: every mod, in the order in which they are installed.</summary>
public class ModCatalog
{
    public List<Mod> Mods = new();

    /// <summary>The mods the user can choose.</summary>
    public IEnumerable<Mod> Choices => Mods.Where(mod => !mod.AlwaysInstalled && !mod.Hidden);

    public static ModCatalog Load()
    {
        // A misspelled field name in the catalog has to fail, not be ignored.
        var settings = new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error };
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog.json");
        using var reader = new StreamReader(stream);
        return JsonConvert.DeserializeObject<ModCatalog>(reader.ReadToEnd(), settings);
    }

    public Mod Find(string id)
    {
        return Mods.FirstOrDefault(mod => mod.Id == id) ?? throw new InstallException($"Unknown mod: {id}");
    }

    /// <summary>The chosen mods, the ones that are always installed, and everything those require.</summary>
    public HashSet<string> WithRequirements(IEnumerable<string> chosenIds)
    {
        var selected = new HashSet<string>(Mods.Where(mod => mod.AlwaysInstalled).Select(mod => mod.Id));
        var toAdd = new Stack<string>(chosenIds);
        while (toAdd.Count > 0)
        {
            var mod = Find(toAdd.Pop());
            if (!selected.Add(mod.Id))
            {
                continue;
            }
            foreach (var required in mod.Requires)
            {
                toAdd.Push(required);
            }
        }
        return selected;
    }

    public List<Mod> InInstallOrder(ISet<string> selectedIds)
    {
        return Mods.Where(mod => selectedIds.Contains(mod.Id)).ToList();
    }
}
