using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

public static class JsonExtensions
{
    /// <summary>Returns an object that has to be there. If it is not, the file is not the version this installer knows.</summary>
    public static JObject RequireObject(this JObject parent, string name)
    {
        return parent[name] as JObject ?? throw new InstallException($"A settings file does not have the expected \"{name}\".");
    }

    public static JArray GetOrAddList(this JObject parent, string name)
    {
        var value = parent[name];
        if (value is JArray list)
        {
            return list;
        }
        if (value != null && value.Type != JTokenType.Null)
        {
            throw new InstallException($"\"{name}\" in a settings file is not a list.");
        }
        list = new JArray();
        parent[name] = list;
        return list;
    }

    /// <summary>Returns the texts in a list, or nothing when there is no such list.</summary>
    public static List<string> Texts(this JToken parent, string name)
    {
        return (parent?[name] as JArray)?.Select(item => (string)item).ToList() ?? new List<string>();
    }

    /// <summary>Adds the texts that are not in the list yet. Returns true when there were any.</summary>
    public static bool AddMissing(this JArray list, IEnumerable<string> texts)
    {
        var missing = texts.Where(text => list.All(item => (string)item != text)).ToList();
        foreach (var text in missing)
        {
            list.Add(text);
        }
        return missing.Count > 0;
    }
}
