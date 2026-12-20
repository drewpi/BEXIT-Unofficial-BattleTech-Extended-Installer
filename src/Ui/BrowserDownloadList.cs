using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace BextInstaller;

/// <summary>Shows which of the files that only a browser can download are on this PC already.</summary>
public class BrowserDownloadList : FlowLayoutPanel
{
    private readonly List<Mod> mods;
    private List<string> shownFiles;

    public BrowserDownloadList(ModCatalog catalog)
    {
        AutoSize = true;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;

        // Two mods can come in the same package. The first is enough.
        mods = catalog.Mods
            .Where(mod => mod.Package.Kind == PackageKind.BrowserDownload)
            .GroupBy(mod => mod.Package.Sha256)
            .Select(group => group.First())
            .ToList();
    }

    public void LookForFiles(PackageStore packages)
    {
        var files = mods.Select(mod => packages.FindLocalFile(mod.Package)).ToList();
        if (shownFiles != null && files.SequenceEqual(shownFiles))
        {
            return;
        }
        shownFiles = files;

        SuspendLayout();
        foreach (var row in Controls.Cast<Control>().ToList())
        {
            row.Dispose(); // this also takes it out of Controls
        }
        for (var i = 0; i < mods.Count; i++)
        {
            Controls.Add(files[i] != null ? FoundRow(mods[i]) : MissingRow(mods[i]));
        }
        ResumeLayout();
    }

    private static Control FoundRow(Mod mod)
    {
        return new Label { Text = $"Found{(mod.AlwaysInstalled ? "" : " (optional)")}: {mod.Package.File}", AutoSize = true, Margin = new Padding(3, 2, 6, 2) };
    }

    private static Control MissingRow(Mod mod)
    {
        // A file for an add-on must not read as something every install needs.
        var need = mod.AlwaysInstalled ? "Download needed" : $"Optional download, only if you tick {mod.Name}";
        var openPage = MainForm.CreateButton("Open download page");
        openPage.Click += (_, _) => Process.Start(mod.Package.Page);

        var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        row.Controls.Add(new Label
        {
            Text = $"{need}: {mod.Package.File}",
            AutoSize = true,
            Margin = new Padding(3, 9, 6, 2)
        });
        row.Controls.Add(openPage);
        row.Controls.Add(new Label { Text = "Save it in Downloads; it shows up here.", AutoSize = true, Margin = new Padding(6, 9, 0, 0) });
        return row;
    }
}
