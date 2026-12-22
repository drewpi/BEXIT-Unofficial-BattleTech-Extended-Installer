using System.Collections.Generic;

namespace BextInstaller;

/// <summary>One entry of catalog.json.</summary>
public class Mod
{
    public string Id;
    public string Name;

    /// <summary>The heading this mod is listed under in the window.</summary>
    public string Group;

    public string Description;

    /// <summary>The window page this mod is listed on: empty for the first, then "more", "utility" and "cheats".</summary>
    public string Tab = "";

    /// <summary>Ticked when the window opens.</summary>
    public bool Preselected;

    /// <summary>The mod this one is listed under, as an indented line. It is not listed on its own.</summary>
    public string ListedUnder = "";

    /// <summary>Lists everything this mod requires under it, as ticked lines.</summary>
    public bool ShowRequirements;

    /// <summary>Works with the Unofficial Community Update (UCU): "yes", "no", or "unknown" when nobody has tested it.</summary>
    public string Ucu = "unknown";

    /// <summary>The pictures in this mod were made with an AI image generator.</summary>
    public bool AiGenerated;

    /// <summary>BEXT, ModTek and the asset bundles: installed every time, never offered as a choice.</summary>
    public bool AlwaysInstalled;

    /// <summary>Only installed because another mod requires it, so not offered as a choice either.</summary>
    public bool Hidden;

    /// <summary>Ids of the mods that have to be installed with this one.</summary>
    public List<string> Requires = new();

    /// <summary>Ids of mods the window also ticks with this one. The user can clear them again.</summary>
    public List<string> Suggests = new();

    public Package Package;

    /// <summary>Set for Community Asset Bundles only. They are moved or copied as a whole folder.</summary>
    public AssetBundle Bundle;

    public bool IsAssetBundle => Bundle != null;

    /// <summary>Folders in Mods that are deleted before this mod's files are added.</summary>
    public List<string> RemoveFirst = new();

    /// <summary>Which files of the package go where. Not used for asset bundles.</summary>
    public List<CopyRule> Copy = new();

    /// <summary>The files of other mods that this mod is allowed to replace.</summary>
    public List<ReplaceRule> MayReplace = new();
}

public class AssetBundle
{
    public string Folder;
    public int FileCount;
    public long TotalBytes;
}
