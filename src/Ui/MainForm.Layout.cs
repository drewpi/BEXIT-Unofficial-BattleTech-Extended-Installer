using System;
using System.Drawing;
using System.Windows.Forms;

namespace BextInstaller;

/// <summary>The controls of the window and their places. What they do is in MainForm.cs.</summary>
public partial class MainForm
{
    private const string WikiPage = "https://battletech-extended-3025.fandom.com/wiki/Getting_Started";
    private const string ModSpreadsheet =
        "https://docs.google.com/spreadsheets/d/1WOUP5tXFidmdEVWDyvDLMNHifyPbCie_s5S-Uwgk_hw/edit?gid=0#gid=0";

    private readonly ComboBox folderBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly Button browseButton = CreateButton("Browse...");
    private readonly Label folderNote = new() { AutoSize = true, Margin = new Padding(3, 2, 3, 6) };

    private readonly Button selectAllButton = CreateButton("Select all");
    private readonly Button clearButton = CreateButton("Clear");
    private readonly Button reuseBundlesButton = CreateButton("Reuse asset bundles from another game folder...");

    private readonly LinkLabel moreModsLabel = CreateMoreModsLabel();

    private readonly Label statusLabel = new() { Text = "Ready", AutoSize = true, Margin = new Padding(3, 8, 3, 2) };
    private readonly ProgressBar progressBar = new() { Maximum = 1000, Height = 18 };
    private readonly TextBox logBox = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        BackColor = SystemColors.Window
    };

    private readonly Button installButton = CreateButton("Install");
    private readonly Button undoButton = CreateButton("Undo last install");

    public static Button CreateButton(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(8, 2, 8, 2) };

    private void CreateLayout()
    {
        Text = "Unofficial BattleTech Extended: Tactics Installer Tool";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); // the exe's own icon, src/Ui/App.ico
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1060, 960);
        MinimumSize = new Size(760, 680);
        StartPosition = FormStartPosition.CenterScreen;

        var rows = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1 };
        AddRow(rows, CreateFolderRow());
        AddRow(rows, folderNote);
        AddRow(rows, browserDownloads);
        AddRow(rows, CreateChoiceButtons());
        AddRow(rows, CreateScrollingChoices(), heightPercent: 70);
        AddRow(rows, moreModsLabel);
        AddRow(rows, statusLabel);
        AddRow(rows, progressBar);
        AddRow(rows, logBox, heightPercent: 30);
        AddRow(rows, CreateInstallButtons());
        Controls.Add(rows);

        var banner = new Banner { Dock = DockStyle.Top };
        Controls.Add(banner);
        ClientSizeChanged += (_, _) => banner.Height = BannerHeight();
        banner.Height = BannerHeight();
    }

    /// <summary>The banner is large, but in a low window the list of mods needs the space more.</summary>
    private int BannerHeight()
    {
        var spaceForControls = LogicalToDeviceUnits(580);
        return Math.Max(0, Math.Min(ClientSize.Height * 4 / 10, ClientSize.Height - spaceForControls));
    }

    /// <summary>Without a percentage, a row is as high as its control.</summary>
    private static void AddRow(TableLayoutPanel rows, Control control, float? heightPercent = null)
    {
        control.Dock = DockStyle.Fill;
        rows.RowStyles.Add(heightPercent == null ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent, heightPercent.Value));
        rows.Controls.Add(control);
    }

    private static LinkLabel CreateMoreModsLabel()
    {
        const string wiki = "wiki";
        const string spreadsheet = "community spreadsheet";
        const string text = "Check Out Many More Amazing Mods at the " + wiki + " and the " + spreadsheet;

        var label = new LinkLabel { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 2) };
        label.Links.Clear(); // until then, the whole text is one link
        label.Links.Add(text.IndexOf(wiki), wiki.Length, WikiPage);
        label.Links.Add(text.IndexOf(spreadsheet), spreadsheet.Length, ModSpreadsheet);
        return label;
    }

    private Control CreateFolderRow()
    {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 3 };
        row.ColumnStyles.Add(new ColumnStyle());
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle());
        row.Controls.Add(new Label { Text = "BATTLETECH folder", AutoSize = true, Anchor = AnchorStyles.Left });
        row.Controls.Add(folderBox);
        row.Controls.Add(browseButton);
        return row;
    }

    private Control CreateChoiceButtons()
    {
        var row = new FlowLayoutPanel { AutoSize = true };
        row.Controls.Add(new Label
        {
            Text = "BEXT and the Community Asset Bundles are always installed. Add what you want:",
            AutoSize = true,
            Margin = new Padding(0, 10, 8, 0)
        });
        row.Controls.Add(selectAllButton);
        row.Controls.Add(clearButton);
        row.Controls.Add(reuseBundlesButton);
        return row;
    }

    /// <summary>The list is always as wide as the panel around it, so it only scrolls up and down.</summary>
    private Control CreateScrollingChoices()
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        modChoices.Dock = DockStyle.Top;
        panel.Controls.Add(modChoices);
        return panel;
    }

    private Control CreateInstallButtons()
    {
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        row.Controls.Add(installButton);
        row.Controls.Add(undoButton);
        return row;
    }
}
