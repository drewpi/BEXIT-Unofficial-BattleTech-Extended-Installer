using System.Text.RegularExpressions;

namespace BextInstaller;

/// <summary>Allows a mod to replace certain files of one other mod. Without a rule, that is a collision.</summary>
public class ReplaceRule
{
    private string files;
    private Regex filesRegex;

    /// <summary>Pattern for the paths, see FilePattern.</summary>
    public string Files
    {
        get => files;
        set
        {
            files = value;
            filesRegex = FilePattern.ToRegex(value);
        }
    }

    /// <summary>Id of the mod whose files may be replaced.</summary>
    public string Of;

    /// <summary>Why this is right. Shown in the report.</summary>
    public string Because;

    public bool Allows(string path) => filesRegex.IsMatch(path);
}
