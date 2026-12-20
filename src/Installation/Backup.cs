using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace BextInstaller;

public enum BackupState
{
    /// <summary>An install or undo is busy, or stopped half way.</summary>
    Started,

    /// <summary>The install finished. It can be undone.</summary>
    Installed,

    Undone
}

/// <summary>
/// Makes the changes to the game folder, and can undo them.
/// Every change is written to a journal before it is made, so that it can be undone after a crash or power cut too.
/// </summary>
public class Backup
{
    /// <summary>Paths are relative to the game folder, so that an undo still works after the game was moved.</summary>
    private class FolderMove
    {
        public string From;
        public string To;
    }

    private class Journal
    {
        [JsonConverter(typeof(StringEnumConverter))]
        public BackupState State;

        public List<FolderMove> MovedFolders = new();

        /// <summary>Game files that did not exist before. Paths are relative to the game folder.</summary>
        public List<string> AddedFiles = new();

        /// <summary>Game files of which the earlier version is in OldGameFiles.</summary>
        public List<string> ReplacedFiles = new();
    }

    private readonly GameFolder game;
    private readonly Journal journal;

    public readonly string Folder;

    public BackupState State => journal.State;
    public string OldMods => Path.Combine(Folder, "Mods");
    private string OldGameFiles => Path.Combine(Folder, "root");

    private Backup(GameFolder game, string folder, Journal journal)
    {
        this.game = game;
        Folder = folder;
        this.journal = journal;
    }

    public static Backup Create(GameFolder game)
    {
        var folder = Path.Combine(game.Backups, DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
        Directory.CreateDirectory(folder);
        var backup = new Backup(game, folder, new Journal());
        backup.SaveJournal();
        return backup;
    }

    /// <summary>All backups of this game folder, newest first.</summary>
    private static IEnumerable<Backup> FindAll(GameFolder game)
    {
        if (!Directory.Exists(game.Backups))
        {
            yield break;
        }
        foreach (var folder in Directory.GetDirectories(game.Backups).OrderByDescending(folder => folder))
        {
            if (File.Exists(JournalFile(folder)))
            {
                yield return new Backup(game, folder, LoadJournal(folder));
            }
        }
    }

    /// <summary>The backup of the last install that has not been undone, or only half, or null.</summary>
    public static Backup FindLast(GameFolder game) => FindAll(game).FirstOrDefault(backup => backup.State != BackupState.Undone);

    /// <summary>Moves a folder within the game folder, in a way that can be undone.</summary>
    public void RecordAndMoveFolder(string from, string to)
    {
        journal.MovedFolders.Add(new FolderMove
        {
            From = FileTools.RelativePath(game.Root, from),
            To = FileTools.RelativePath(game.Root, to)
        });
        SaveJournal();
        FileTools.MoveFolder(from, to);
    }

    /// <summary>Copies a file into the game folder. The file it replaces is kept.</summary>
    public void InstallGameFile(string sourceFile, string relativePath)
    {
        var gameFile = Path.Combine(game.Root, relativePath);
        if (File.Exists(gameFile))
        {
            var oldFile = Path.Combine(OldGameFiles, relativePath);
            FileTools.CreateParentFolder(oldFile);
            File.Copy(gameFile, oldFile);
            journal.ReplacedFiles.Add(relativePath);
        }
        else
        {
            journal.AddedFiles.Add(relativePath);
        }
        SaveJournal();
        FileTools.CreateParentFolder(gameFile);
        File.Copy(sourceFile, gameFile, true);
    }

    public void MarkInstalled()
    {
        journal.State = BackupState.Installed;
        SaveJournal();
    }

    /// <summary>
    /// Puts everything back. One locked game file does not stop the rest; what failed is in the exception.
    /// Can be called again until it succeeds.
    /// </summary>
    public void Undo()
    {
        if (State == BackupState.Installed && IsOldModsMissing())
        {
            throw new InstallException($"The old Mods folder is no longer in {Folder}, so it cannot be put back. Nothing was changed.");
        }
        journal.State = BackupState.Started;
        SaveJournal();

        var errors = new List<string>();
        foreach (var relativePath in journal.ReplacedFiles)
        {
            CollectError(errors, () => RestoreGameFile(relativePath));
        }
        foreach (var relativePath in journal.AddedFiles)
        {
            CollectError(errors, () => DeleteGameFile(relativePath));
        }
        CollectError(errors, MoveFoldersBack);
        if (errors.Count > 0)
        {
            throw new IOException(string.Join(" ", errors));
        }

        journal.State = BackupState.Undone;
        SaveJournal();
    }

    private bool IsOldModsMissing()
    {
        var hadMods = journal.MovedFolders.Any(move => Path.Combine(game.Root, move.To) == OldMods);
        return hadMods && !Directory.Exists(OldMods);
    }

    private static void CollectError(List<string> errors, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            errors.Add(e.Message);
        }
    }

    private void RestoreGameFile(string relativePath)
    {
        var oldFile = Path.Combine(OldGameFiles, relativePath);
        var gameFile = Path.Combine(game.Root, relativePath);

        // A file that was locked during the install never changed, and may still be locked now. Leave it alone.
        var isUnchanged = File.Exists(gameFile) && FileTools.Sha256OfFile(gameFile) == FileTools.Sha256OfFile(oldFile);
        if (!isUnchanged)
        {
            FileTools.CreateParentFolder(gameFile);
            File.Copy(oldFile, gameFile, true);
        }
    }

    private void DeleteGameFile(string relativePath)
    {
        // File.Delete accepts a missing file, but not a missing folder.
        var gameFile = Path.Combine(game.Root, relativePath);
        if (File.Exists(gameFile))
        {
            File.Delete(gameFile);
        }
    }

    /// <summary>
    /// Undoes the moves, last one first. Each builds on the one after it, so this stops at the first that fails.
    /// A move that was undone leaves the journal: undoing it again would take asset bundles out of the old Mods folder.
    /// </summary>
    private void MoveFoldersBack()
    {
        while (journal.MovedFolders.Count > 0)
        {
            var move = journal.MovedFolders.Last();
            var from = Path.Combine(game.Root, move.From);
            var to = Path.Combine(game.Root, move.To);

            // The journal is written first, so the last move in it may not have happened.
            var hasMoved = FileTools.FolderExists(to) && !FileTools.FolderExists(from);
            if (hasMoved)
            {
                FileTools.MoveFolder(to, from);
            }
            journal.MovedFolders.RemoveAt(journal.MovedFolders.Count - 1);
            SaveJournal();
        }
    }

    private static string JournalFile(string folder) => Path.Combine(folder, "journal.json");

    private static Journal LoadJournal(string folder)
    {
        try
        {
            return JsonConvert.DeserializeObject<Journal>(File.ReadAllText(JournalFile(folder)))
                   ?? throw new JsonException("The file is empty.");
        }
        catch (JsonException e)
        {
            // Going on without it could skip the undo of a half finished install.
            throw new InstallException($"{JournalFile(folder)} cannot be read: {e.Message}", e);
        }
    }

    /// <summary>Writes a new file and swaps it in, so that a crash while writing does not leave half a journal.</summary>
    private void SaveJournal()
    {
        var journalFile = JournalFile(Folder);
        var newFile = journalFile + ".new";
        using (var stream = File.Create(newFile))
        {
            var content = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(journal, Formatting.Indented));
            stream.Write(content, 0, content.Length);
            stream.Flush(flushToDisk: true); // or a power cut can leave an empty file
        }
        if (File.Exists(journalFile))
        {
            File.Replace(newFile, journalFile, null);
        }
        else
        {
            File.Move(newFile, journalFile);
        }
    }
}
