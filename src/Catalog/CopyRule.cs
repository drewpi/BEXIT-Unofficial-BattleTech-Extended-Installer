using System.Collections.Generic;
using System.Linq;

namespace BextInstaller;

/// <summary>Copies one folder of a package into the game folder.</summary>
public class CopyRule
{
    /// <summary>Folder in the package. Empty means the whole package.</summary>
    public string From = "";

    /// <summary>
    /// Folder in the game folder. Empty means the game folder itself.
    /// A path that starts with StagingFolder.MergeInput is not installed; a merge reads it.
    /// </summary>
    public string To = "";

    /// <summary>For a package that holds more zips: pattern for the name of the zip to use.</summary>
    public string InsideZip;

    /// <summary>Files and folders, relative to From, that are not copied.</summary>
    public List<string> Skip = new();

    /// <summary>The rule only applies when this mod is being installed too.</summary>
    public string OnlyWith;

    /// <summary>The rule does not apply when this mod is being installed too.</summary>
    public string NotWith;

    /// <summary>The rule does not apply when any of these mods is being installed too.</summary>
    public List<string> NotWithAny = new();

    /// <summary>
    /// Takes only pictures, and puts them all in one folder. The folders they were in become part of the file name,
    /// after this prefix.
    /// </summary>
    public string FlattenPicturesWithPrefix;

    /// <summary>With FlattenPicturesWithPrefix: pictures with one of these words in their path are left out.</summary>
    public List<string> SkipPicturesWith = new();

    public bool AppliesTo(ISet<string> selectedIds)
    {
        if (OnlyWith != null && !selectedIds.Contains(OnlyWith))
        {
            return false;
        }
        if (NotWithAny.Any(selectedIds.Contains))
        {
            return false;
        }
        return NotWith == null || !selectedIds.Contains(NotWith);
    }
}
