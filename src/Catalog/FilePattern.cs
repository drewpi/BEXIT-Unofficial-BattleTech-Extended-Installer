using System.Text.RegularExpressions;

namespace BextInstaller;

/// <summary>Path patterns in catalog.json: * matches within one folder, ** matches across folders.</summary>
public static class FilePattern
{
    public static Regex ToRegex(string pattern)
    {
        const string anyDepth = "\u0001";
        var regex = Regex.Escape(pattern)
            .Replace(@"\*\*", anyDepth)
            .Replace(@"\*", "[^/]*")
            .Replace(anyDepth, ".*");
        return new Regex($"^{regex}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
