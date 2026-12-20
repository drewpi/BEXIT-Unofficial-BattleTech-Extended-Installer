using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace BextInstaller;

/// <summary>The mods that were chosen for the install in this game folder. The window ticks them again.</summary>
public class InstallRecord
{
    private const string CopyInBackup = "installed-by-this-run.json";

    public List<string> ChosenMods = new();

    /// <summary>Returns null when nothing is installed, or when the record cannot be read.</summary>
    public static InstallRecord Load(GameFolder game)
    {
        if (!File.Exists(game.InstallRecord))
        {
            return null;
        }
        try
        {
            return JsonConvert.DeserializeObject<InstallRecord>(File.ReadAllText(game.InstallRecord));
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            // Without it, the user only has to tick the mods again.
            return null;
        }
    }

    public static void Save(GameFolder game, Backup backup, List<string> chosenIds)
    {
        var record = new InstallRecord { ChosenMods = chosenIds };
        File.WriteAllText(game.InstallRecord, JsonConvert.SerializeObject(record, Formatting.Indented));
        File.Copy(game.InstallRecord, Path.Combine(backup.Folder, CopyInBackup), true);
    }

    /// <summary>After an undo: goes back to the record of the install before that one, if there was one.</summary>
    public static void GoBackTo(GameFolder game, Backup earlierInstall)
    {
        File.Delete(game.InstallRecord);
        if (earlierInstall == null)
        {
            return;
        }
        var earlierRecord = Path.Combine(earlierInstall.Folder, CopyInBackup);
        if (File.Exists(earlierRecord))
        {
            File.Copy(earlierRecord, game.InstallRecord);
        }
    }
}
