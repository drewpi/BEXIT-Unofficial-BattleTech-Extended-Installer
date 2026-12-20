using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BextInstaller;

/// <summary>The list of mods to tick. Ticking one ticks what it requires; clearing one clears what requires it.</summary>
public class ModChoiceList : TableLayoutPanel
{
    private readonly ModCatalog catalog;
    private readonly Dictionary<string, CheckBox> checkBoxes = new();
    private readonly Font headingFont;
    private bool isUpdating;

    public ModChoiceList(ModCatalog catalog, Font font)
    {
        this.catalog = catalog;
        Font = font;
        headingFont = new Font(font, FontStyle.Bold);
        AutoScroll = true;
        Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth, 0); // or a horizontal scroll bar appears too
        ColumnCount = 1;

        foreach (var group in catalog.Choices.GroupBy(mod => mod.Group))
        {
            Controls.Add(new Label { Text = group.Key, Font = headingFont, AutoSize = true, Margin = new Padding(0, 10, 0, 4) });
            foreach (var mod in group)
            {
                AddMod(mod);
            }
        }
        SizeChanged += (_, _) => WrapLabels();
    }

    public List<string> ChosenIds => checkBoxes.Where(pair => pair.Value.Checked).Select(pair => pair.Key).ToList();

    public void Choose(ICollection<string> ids)
    {
        isUpdating = true;
        foreach (var pair in checkBoxes)
        {
            pair.Value.Checked = ids.Contains(pair.Key);
        }
        isUpdating = false;
    }

    public void ChooseAll() => Choose(checkBoxes.Keys);

    public void ChooseNone() => Choose(Array.Empty<string>());

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            headingFont.Dispose();
        }
    }

    private void AddMod(Mod mod)
    {
        var checkBox = new CheckBox { Text = mod.Name, AutoSize = true, Margin = new Padding(8, 2, 0, 0) };
        checkBox.CheckedChanged += (_, _) => UpdateRelatedMods(mod, checkBox.Checked);
        checkBoxes[mod.Id] = checkBox;
        Controls.Add(checkBox);
        Controls.Add(new Label { Text = Describe(mod), AutoSize = true, Margin = new Padding(26, 0, 0, 4) });
    }

    private string Describe(Mod mod)
    {
        var requiredIds = catalog.WithRequirements(mod.Requires);
        var requiredChoices = catalog.Choices.Where(choice => requiredIds.Contains(choice.Id)).Select(choice => choice.Name).ToList();
        return requiredChoices.Count == 0
            ? mod.Description
            : $"{mod.Description}\nAlso selects: {string.Join(", ", requiredChoices)}.";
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
        var width = Math.Max(200, ClientSize.Width - 60);
        foreach (var label in Controls.OfType<Label>())
        {
            label.MaximumSize = new Size(width, 0);
        }
    }
}
