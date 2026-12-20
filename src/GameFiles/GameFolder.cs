using System;
using System.Diagnostics;
using System.IO;

namespace BextInstaller;

/// <summary>A BATTLETECH folder, and the places in it that the installer uses.</summary>
public class GameFolder
{
    public readonly string Root;

    public GameFolder(string root)
    {
        Root = Path.GetFullPath(root).TrimEnd('\\');
    }

    /// <summary>Where packages are kept while there is no game folder to keep them in.</summary>
    public static string CacheWithoutGame => Path.Combine(Path.GetTempPath(), "BEXT-Installer-cache");

    public string Mods => Path.Combine(Root, "Mods");

    private string InstallerFolder => Path.Combine(Root, "BEXT-Installer");
    public string Cache => Path.Combine(InstallerFolder, "cache");
    public string UnpackedBundles => Path.Combine(InstallerFolder, "cabs");
    public string Staging => Path.Combine(InstallerFolder, "stage");
    public string Backups => Path.Combine(InstallerFolder, "backups");
    public string InstallRecord => Path.Combine(InstallerFolder, "installed.json");
    public string Report => Path.Combine(InstallerFolder, "report.txt");

    public long FreeDiskSpace => new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace;

    /// <summary>Why BEXT cannot be installed here, or null when it can.</summary>
    public static string FindProblem(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return "Choose your BATTLETECH folder.";
        }

        var gameExe = Path.Combine(folder, "BattleTech.exe");
        if (!File.Exists(gameExe) || !Directory.Exists(Path.Combine(folder, "BattleTech_Data")))
        {
            return "This is not a BATTLETECH folder: BattleTech.exe and BattleTech_Data were not found.";
        }

        var unityVersion = ReadUnityVersion(folder);
        if (!unityVersion.StartsWith("2018.4"))
        {
            return $"BEXT needs the normal game (Unity 2018.4). This folder has Unity {unityVersion}.";
        }

        return FindWriteProblem(gameExe);
    }

    private static string ReadUnityVersion(string folder)
    {
        var unityPlayer = Path.Combine(folder, "UnityPlayer.dll");
        var version = File.Exists(unityPlayer) ? FileVersionInfo.GetVersionInfo(unityPlayer).FileVersion : null;
        return string.IsNullOrEmpty(version) ? "unknown" : version;
    }

    /// <summary>Windows refuses write access to a running program, so this notices a game that runs from this folder.</summary>
    private static string FindWriteProblem(string gameExe)
    {
        try
        {
            using (new FileStream(gameExe, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                return null;
            }
        }
        catch (UnauthorizedAccessException)
        {
            return "Windows does not allow changes in this folder. Run the installer as administrator, or move the game.";
        }
        catch (IOException)
        {
            return "The game in this folder is running. Close it first.";
        }
    }
}
