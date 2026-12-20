using System.IO;
using System.IO.Compression;

namespace BextInstaller;

/// <summary>A file in a package, and where it goes.</summary>
public class PackageFile
{
    private readonly ZipArchiveEntry entry;

    /// <summary>Path in the game folder, with forward slashes: "Mods/MissionControl/mod.json".</summary>
    public readonly string TargetPath;

    public PackageFile(ZipArchiveEntry entry, string targetPath)
    {
        this.entry = entry;
        TargetPath = targetPath;
    }

    public byte[] ReadAllBytes() => ReadAllBytes(entry);

    public static byte[] ReadAllBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var memory = new MemoryStream((int)entry.Length);
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
