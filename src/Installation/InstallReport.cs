using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BextInstaller;

/// <summary>The text file that tells what was installed, merged and replaced.</summary>
public class InstallReport
{
    public List<Mod> Mods;
    public List<string> MergeNotes;
    public List<Replacement> Replacements;
    public List<LoadedMod> LoadOrder;
    public List<string> ModsNoLongerInstalled;

    private readonly StringBuilder text = new();

    public void Write(GameFolder game, Backup backup)
    {
        text.AppendLine($"Unofficial BattleTech Extended: Tactics Installer Tool report, {DateTime.Now:yyyy-MM-dd HH:mm}");
        text.AppendLine($"Game: {game.Root}");
        text.AppendLine($"Backup: {backup.Folder}");

        AddSection("INSTALLED", Mods.Select(mod => $"{mod.Name}  {mod.Package.Version}"));
        AddSection("MERGED FILES", MergeNotes);
        AddSection(
            $"PLANNED REPLACEMENTS ({Replacements.Count}). Every other file belongs to one mod, or is the same in each.",
            DescribeReplacements());
        AddSection($"LOAD ORDER ({LoadOrder.Count})", LoadOrder.Select(mod => mod.Name));
        if (ModsNoLongerInstalled.Count > 0)
        {
            AddSection("IN YOUR OLD MODS FOLDER, NOT INSTALLED NOW", ModsNoLongerInstalled);
        }

        File.WriteAllText(game.Report, text.ToString(), Encoding.UTF8);
    }

    private void AddSection(string title, IEnumerable<string> lines)
    {
        text.AppendLine();
        text.AppendLine(title);
        foreach (var line in lines)
        {
            text.AppendLine("  " + line);
        }
    }

    private IEnumerable<string> DescribeReplacements()
    {
        string NameOf(string id) => Mods.First(mod => mod.Id == id).Name;

        var groups = Replacements.GroupBy(replacement =>
            $"{NameOf(replacement.NewOwner)} over {string.Join(" + ", replacement.PreviousOwners.Select(NameOf))}: {replacement.Reason}");
        foreach (var group in groups)
        {
            yield return group.Key;
            foreach (var replacement in group)
            {
                yield return "  " + replacement.Path;
            }
        }
    }
}
