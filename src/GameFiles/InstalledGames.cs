using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BextInstaller;

/// <summary>Finds the BATTLETECH folders that Steam and GOG know about.</summary>
public static class InstalledGames
{
    public static List<string> Find()
    {
        return SteamFolders()
            .Concat(GogFolders())
            .Append(@"C:\GOG Games\BATTLETECH")
            .Where(folder => File.Exists(Path.Combine(folder, "BattleTech.exe")))
            .Select(folder => Path.GetFullPath(folder).TrimEnd('\\'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<string> SteamFolders()
    {
        var steamFolders = new[]
        {
            ReadRegistry(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
            ReadRegistry(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
        };
        return steamFolders
            .OfType<string>()
            .SelectMany(SteamLibraries)
            .Select(library => Path.Combine(library, @"steamapps\common\BATTLETECH"));
    }

    private static object ReadRegistry(string key, string name)
    {
        try
        {
            return Registry.GetValue(key, name, null);
        }
        catch (Exception e) when (e is IOException or SecurityException)
        {
            // Steam is only a convenience here: the user can always browse to the folder.
            return null;
        }
    }

    private static IEnumerable<string> SteamLibraries(string steamFolder)
    {
        yield return steamFolder.Replace('/', '\\');

        var libraryList = Path.Combine(steamFolder, @"steamapps\libraryfolders.vdf");
        if (!File.Exists(libraryList))
        {
            yield break;
        }
        foreach (Match match in Regex.Matches(File.ReadAllText(libraryList), "\"path\"\\s+\"([^\"]+)\""))
        {
            yield return match.Groups[1].Value.Replace(@"\\", @"\");
        }
    }

    private static IEnumerable<string> GogFolders()
    {
        using var games = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (games == null)
        {
            yield break;
        }
        foreach (var gameId in games.GetSubKeyNames())
        {
            using var game = games.OpenSubKey(gameId);
            var name = game?.GetValue("gameName") as string ?? "";
            if (name.ToUpperInvariant().Contains("BATTLETECH") && game.GetValue("path") is string folder)
            {
                yield return folder;
            }
        }
    }
}
