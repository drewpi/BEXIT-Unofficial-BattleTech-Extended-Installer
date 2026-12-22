using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BextInstaller;

/// <summary>
/// The mods to tick, on four pages. Ticking one ticks what it requires; clearing one clears what requires it.
/// Utility mods and cheats have pages of their own, and "Select all" leaves them out.
/// </summary>
public class ModChoiceList : TabControl
{
    /// <summary>The pages: the title, and the Tab of the mods on it.</summary>
    private static readonly (string Title, string Tab)[] Pages =
    {
        ("Recommended Core Add-ons", ""),
        ("More mods", "more"),
        ("Utility mods", "utility"),
        ("Cheats and shortcuts", "cheats")
    };

    /// <summary>Mods on these pages are only ticked on purpose, never by "Select all".</summary>
    private static readonly string[] OnPurposeOnlyTabs = { "utility", "cheats" };

    private readonly ModCatalog catalog;
    private readonly Dictionary<string, CheckBox> checkBoxes = new();

    /// <summary>A mod listed under another mod too, with the same state as its own checkbox.</summary>
    private readonly Dictionary<string, List<CheckBox>> mirrors = new();

    private readonly ToolTip descriptions = new();
    private readonly Font headingFont;
    private readonly List<TableLayoutPanel> tables = new();
    private bool isUpdating;

    /// <summary>Raised after the ticked mods changed.</summary>
    public event EventHandler ChosenChanged;

    public ModChoiceList(ModCatalog catalog, Font font)
    {
        this.catalog = catalog;
        Font = font;
        headingFont = new Font(font, FontStyle.Bold);

        foreach (var page in Pages)
        {
            AddPage(page.Title, page.Tab, CreateTable());
        }
        SizeChanged += (_, _) => WrapLabels();

        var preselected = catalog.Choices.Where(mod => mod.Preselected).Select(mod => mod.Id);
        Choose(catalog.WithRequirements(preselected).Where(checkBoxes.ContainsKey).ToList());
    }

    /// <summary>The ticked mods.</summary>
    public List<string> ChosenIds => checkBoxes.Where(pair => pair.Value.Checked).Select(pair => pair.Key).ToList();

    public void Choose(ICollection<string> ids)
    {
        isUpdating = true;
        foreach (var pair in checkBoxes)
        {
            pair.Value.Checked = ids.Contains(pair.Key);
        }
        foreach (var pair in mirrors)
        {
            pair.Value.ForEach(box => box.Checked = ids.Contains(pair.Key));
        }
        isUpdating = false;
        ChosenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ticks every mod except the utility mods and cheats, which are only ticked on purpose.</summary>
    public void ChooseAll()
    {
        var onPurposeOnly = catalog.Choices.Where(mod => OnPurposeOnlyTabs.Contains(mod.Tab)).Select(mod => mod.Id).ToHashSet();
        Choose(checkBoxes.Keys.Where(id => !onPurposeOnly.Contains(id)).ToList());
    }

    public void ChooseNone() => Choose(Array.Empty<string>());

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            descriptions.Dispose();
            headingFont.Dispose();
        }
    }

    private static TableLayoutPanel CreateTable()
    {
        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(6, 0, 6, 6) };
        table.Controls.Add(new Label
        {
            Text = "UCU (Unofficial Community Update):  \u2713 works   \u2717 do not use   ? not tested",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        });
        return table;
    }

    private static string UcuMark(Mod mod)
    {
        switch (mod.Ucu)
        {
            case "yes":
                return "\u2713";
            case "no":
                return "\u2717 do not use";
            default:
                return "?";
        }
    }

    private void AddPage(string title, string tab, TableLayoutPanel table)
    {
        // The table is as wide as the page and as high as it needs to be, so the page only scrolls up and down.
        var page = new TabPage(title) { AutoScroll = true, BackColor = SystemColors.Window };
        table.Dock = DockStyle.Top;
        page.Controls.Add(table);
        TabPages.Add(page);
        tables.Add(table);
        FillTable(table, tab);
    }

    private void FillTable(TableLayoutPanel table, string tab)
    {
        foreach (var group in catalog.Choices.Where(mod => mod.Tab == tab && mod.ListedUnder == "").GroupBy(mod => mod.Group))
        {
            var heading = new Label { Text = group.Key, Font = headingFont, AutoSize = true, Margin = new Padding(0, 10, 0, 4) };
            table.Controls.Add(heading);
            foreach (var mod in group)
            {
                AddMod(table, mod);
            }
        }
    }

    private void AddMod(TableLayoutPanel table, Mod mod)
    {
        var checkBox = new CheckBox { Text = $"{mod.Name}   [UCU {UcuMark(mod)}]", AutoSize = true, Margin = new Padding(8, 2, 0, 0) };
        checkBox.CheckedChanged += (_, _) => UpdateRelatedMods(mod, checkBox.Checked);
        checkBoxes[mod.Id] = checkBox;
        var description = new Label { Text = Describe(mod), AutoSize = true, Margin = new Padding(26, 0, 0, 4) };
        table.Controls.Add(checkBox);
        table.Controls.Add(description);
        if (mod.ShowRequirements)
        {
            AddRequirements(table, mod);
        }
    }

    /// <summary>What a mod needs, as indented lines under it. A mod that is listed elsewhere too is shown a second time.</summary>
    private void AddRequirements(TableLayoutPanel table, Mod mod)
    {
        var requiredIds = catalog.WithRequirements(mod.Requires);
        foreach (var required in catalog.Choices.Where(choice => requiredIds.Contains(choice.Id) && choice.Id != mod.Id))
        {
            var isListedUnderMod = required.ListedUnder == mod.Id;
            var box = new CheckBox { Text = $"{required.Name}   [UCU {UcuMark(required)}]", AutoSize = true, Margin = new Padding(34, 0, 0, 0) };
            descriptions.SetToolTip(box, required.Description);
            box.CheckedChanged += (_, _) => UpdateRelatedMods(required, box.Checked);
            if (isListedUnderMod)
            {
                checkBoxes[required.Id] = box;
            }
            else
            {
                if (!mirrors.ContainsKey(required.Id))
                {
                    mirrors[required.Id] = new List<CheckBox>();
                }
                mirrors[required.Id].Add(box);
            }
            table.Controls.Add(box);
        }
    }

    private string Describe(Mod mod)
    {
        var requiredIds = catalog.WithRequirements(mod.Requires);
        var requiredChoices = catalog.Choices.Where(choice => requiredIds.Contains(choice.Id)).Select(choice => choice.Name).ToList();
        var text = mod.AiGenerated ? $"{mod.Description}\nThe pictures are AI generated." : mod.Description;
        if (mod.ShowRequirements)
        {
            return $"{text}\nIncludes:";
        }
        return requiredChoices.Count == 0
            ? text
            : $"{text}\nAlso selects: {string.Join(", ", requiredChoices)}.";
    }

    private void UpdateRelatedMods(Mod mod, bool isChosen)
    {
        // Choose() ticks boxes too, and those changes should not set off others.
        if (isUpdating)
        {
            return;
        }
        Choose(isChosen ? AddRelated(mod) : RemoveDependents(mod));
    }

    private HashSet<string> AddRelated(Mod mod)
    {
        var ids = catalog.WithRequirements(new[] { mod.Id });
        ids.UnionWith(ids.SelectMany(id => catalog.Find(id).Suggests).ToList());
        ids.UnionWith(ChosenIds);
        return ids;
    }

    private List<string> RemoveDependents(Mod mod)
    {
        return ChosenIds.Where(id => !catalog.WithRequirements(new[] { id }).Contains(mod.Id)).ToList();
    }

    /// <summary>A label only wraps its text when it has a maximum width.</summary>
    private void WrapLabels()
    {
        var width = Math.Max(200, ClientSize.Width - 80);
        foreach (var label in tables.SelectMany(table => table.Controls.OfType<Label>()))
        {
            label.MaximumSize = new Size(width, 0);
        }
    }
}
