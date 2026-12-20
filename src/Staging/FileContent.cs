using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

public static class FileContent
{
    /// <summary>True when the bytes are equal, or when both are the same JSON with a different layout.</summary>
    public static bool IsSame(string path, byte[] first, byte[] second)
    {
        if (first.Length == second.Length && first.SequenceEqual(second))
        {
            return true;
        }
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        try
        {
            return JToken.DeepEquals(JsonFile.Parse(first), JsonFile.Parse(second));
        }
        catch (JsonException)
        {
            // Some mods ship JSON with small mistakes. What cannot be compared counts as different.
            return false;
        }
    }
}
