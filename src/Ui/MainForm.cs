using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace BextInstaller;

public partial class MainForm : Form, IInstallerUi
{
    private enum WorkResult
    {
        Succeeded,
        Stopped,
        Failed
    }

    private readonly ModCatalog catalog = ModCatalog.Load();
    private readonly BrowserDownloadList browserDownloads;
    private readonly ModChoiceList modChoices;
    private readonly Timer downloadWatch = new() { Interval = 3000 };

    private CancellationTokenSource cancellationSource = new();
    private bool isGameFolderValid;
    private bool isWorking;
    private bool closeWhenStopped;

    /// <summary>The folder chosen with "Reuse asset bundles", or empty.</summary>
    private readonly List<string> bundleSources = new();

    public MainForm()
    {
        browserDownloads = new BrowserDownloadList(catalog);
        modChoices = new ModChoiceList(catalog, SystemFonts.MessageBoxFont);
        CreateLayout();

        browseButton.Click += (_, _) => BrowseForGame();
        folderBox.TextChanged += (_, _) => ShowGameFolder();
        selectAllButton.Click += (_, _) => modChoices.ChooseAll();
        clearButton.Click += (_, _) => modChoices.ChooseNone();
        reuseBundlesButton.Click += (_, _) => BrowseForBundles();
        moreModsLabel.LinkClicked += (_, e) => Process.Start((string)e.Link.LinkData);
        installButton.Click += (_, _) => InstallOrStop();
        undoButton.Click += (_, _) => UndoLastInstall();
        downloadWatch.Tick += (_, _) => LookForBrowserDownloads();
        modChoices.ChosenChanged += (_, _) => LookForBrowserDownloads();

        folderBox.Items.AddRange(InstalledGames.Find().ToArray<object>());
        if (folderBox.Items.Count > 0)
        {
            folderBox.SelectedIndex = 0;
        }
        ShowGameFolder();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Height = Math.Min(Height, Screen.FromControl(this).WorkingArea.Height); // or the buttons can be below the screen
        CenterToScreen();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        LookForBrowserDownloads();
        downloadWatch.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (isWorking)
        {
            e.Cancel = true;
            closeWhenStopped = true;
            StopWork();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            downloadWatch.Dispose();
            cancellationSource.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---- IInstallerUi, called from the worker thread ----

    public CancellationToken Cancellation => cancellationSource.Token;

    public void Log(string line)
    {
        OnUiThread(() => logBox.AppendText(line.Replace("\r", "").Replace("\n", "\r\n") + "\r\n"));
    }

    public void ShowProgress(string activity, double? fraction = null)
    {
        OnUiThread(() =>
        {
            // Messages that were still on their way must not hide "Stopping..." or the result.
            if (!isWorking || cancellationSource.IsCancellationRequested)
            {
                return;
            }
            statusLabel.Text = activity;
            progressBar.Style = fraction == null ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            if (fraction != null)
            {
                progressBar.Value = (int)(Math.Min(1, fraction.Value) * progressBar.Maximum);
            }
        });
    }

    private void OnUiThread(Action action) => BeginInvoke(action);

    // ---- The game folder ----

    private void BrowseForGame()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose the folder that holds BattleTech.exe",
            SelectedPath = folderBox.Text
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            folderBox.Text = dialog.SelectedPath;
        }
    }

    private void ShowGameFolder()
    {
        var problem = FindFolderProblem(out var lastInstall);
        isGameFolderValid = problem == null;
        folderNote.Text = problem ?? "Ready to install here. Your current Mods folder will be kept as a backup.";
        folderNote.ForeColor = isGameFolderValid ? SystemColors.ControlText : Color.Firebrick;
        installButton.Enabled = isGameFolderValid;
        undoButton.Enabled = isGameFolderValid && lastInstall != null;

        var installed = isGameFolderValid ? InstallRecord.Load(SelectedGame) : null;
        if (installed != null)
        {
            modChoices.Choose(installed.ChosenMods);
        }
    }

    private GameFolder SelectedGame => new(folderBox.Text.Trim());

    private string FindFolderProblem(out Backup lastInstall)
    {
        lastInstall = null;
        try
        {
            var problem = GameFolder.FindProblem(folderBox.Text.Trim());
            if (problem == null)
            {
                lastInstall = Backup.FindLast(SelectedGame);
            }
            return problem;
        }
        catch (InstallException e)
        {
            return e.Message;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            // The user may be half way through typing a path.
            return "This is not a valid folder.";
        }
    }

    private void LookForBrowserDownloads()
    {
        if (isWorking)
        {
            return;
        }
        browserDownloads.LookForFiles(PackagesOnThisPc(), modChoices.ChosenIds);
    }

    private PackageStore PackagesOnThisPc()
    {
        var cacheFolder = isGameFolderValid ? SelectedGame.Cache : GameFolder.CacheWithoutGame;
        return new PackageStore(cacheFolder, bundleSources, new Downloader(this, downloadsAllowed: false), Cancellation);
    }

    private void BrowseForBundles()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose a BATTLETECH folder that already has the asset bundles (CAB-... folders in Mods). It is only read."
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            bundleSources.Clear();
            bundleSources.Add(dialog.SelectedPath);
            statusLabel.Text = $"Asset bundles will be copied from {dialog.SelectedPath} where they match.";
        }
    }

    // ---- Install and undo ----

    private void InstallOrStop()
    {
        if (isWorking)
        {
            StopWork();
            return;
        }

        var game = SelectedGame;
        var chosenIds = modChoices.ChosenIds;
        var missingDownloads = FindMissingBrowserDownloads(chosenIds);
        if (missingDownloads.Count > 0)
        {
            OfferDownloadPages(missingDownloads);
            return;
        }

        var question =
            $"Install into {game.Root}?\n\n" +
            "Your Mods folder is replaced. The old one is kept as a backup; mods and settings you added yourself stay there.\n\n" +
            "Saves made with other mods may not load. Asset bundles already on this PC are reused; " +
            "only missing ones are downloaded (12 GB for all of them).";
        var selectedIds = catalog.WithRequirements(chosenIds);
        if (selectedIds.Contains("tbd") && selectedIds.Contains("solaris"))
        {
            question += "\n\n" + SolarisPatchWarning;
        }
        if (Confirm(question, MessageBoxIcon.Question))
        {
            StartWork(
                () => CreateInstaller(game).Install(chosenIds),
                "Installed. The first start of the game takes longer than usual.");
        }
    }

    private const string SolarisPatchWarning =
        "The Big Deal with Solaris 7: the Solaris patch of The Big Deal replaces whole files that CAC and the Expansion Pack " +
        "also change (BT_Extended_Timeline/mod.json). Installing all of its files would undo those settings, so only the " +
        "patch's one added line is applied to that file. Its other file, the Solaris7 faction in The Big Deal's " +
        "enums/Faction.json, is not added.";

    private List<Package> FindMissingBrowserDownloads(List<string> chosenIds)
    {
        var packages = PackagesOnThisPc();
        return catalog.InInstallOrder(catalog.WithRequirements(chosenIds))
            .Select(mod => mod.Package)
            .Where(package => package.Kind == PackageKind.BrowserDownload && packages.FindLocalFile(package) == null)
            .GroupBy(package => package.Page) // two mods can come in the same package
            .Select(group => group.First())
            .ToList();
    }

    private void OfferDownloadPages(List<Package> packages)
    {
        var question =
            "These files are still needed, and their site only lets a browser download them:\n\n" +
            string.Join("\n", packages.Select(package => package.File)) +
            "\n\nOpen the download pages now? Save the files in your Downloads folder, then press Install again.";
        if (Confirm(question, MessageBoxIcon.Information))
        {
            foreach (var package in packages)
            {
                Process.Start(package.Page);
            }
        }
    }

    private void UndoLastInstall()
    {
        var game = SelectedGame;
        const string question =
            "Put back the Mods folder and game files from before the last install? The Mods folder in use now is deleted.";
        if (Confirm(question, MessageBoxIcon.Warning))
        {
            StartWork(() => CreateInstaller(game).UndoLastInstall(), "The earlier state is back.");
        }
    }

    private bool Confirm(string question, MessageBoxIcon icon)
    {
        return MessageBox.Show(this, question, Text, MessageBoxButtons.OKCancel, icon) == DialogResult.OK;
    }

    private Installer CreateInstaller(GameFolder game) => new(game, catalog, this, bundleSources, downloadsAllowed: true);

    private void StartWork(Action work, string successMessage)
    {
        cancellationSource.Dispose();
        cancellationSource = new CancellationTokenSource();
        logBox.Clear();
        SetWorking(true);

        var thread = new Thread(() =>
        {
            var result = WorkResult.Failed;
            string message;
            try
            {
                work();
                result = WorkResult.Succeeded;
                message = successMessage;
            }
            catch (OperationCanceledException)
            {
                result = WorkResult.Stopped;
                message = "Stopped. Your game folder was not changed.";
            }
            catch (InstallException e)
            {
                message = e.Message;
            }
            catch (Exception e)
            {
                message = $"Something unexpected went wrong.\n{e}";
            }
            OnUiThread(() => FinishWork(result, message));
        });
        thread.IsBackground = true;
        thread.Start();
    }

    private void StopWork()
    {
        cancellationSource.Cancel();
        statusLabel.Text = "Stopping...";
    }

    private void FinishWork(WorkResult result, string message)
    {
        var succeeded = result == WorkResult.Succeeded;
        SetWorking(false);
        progressBar.Style = ProgressBarStyle.Blocks;
        progressBar.Value = succeeded ? progressBar.Maximum : 0;
        statusLabel.Text = message.Split('\n')[0];
        Log(message);

        // This ticks what is installed. After a failure, the user wants to keep what they had ticked.
        var chosenIds = modChoices.ChosenIds;
        ShowGameFolder();
        if (!succeeded)
        {
            modChoices.Choose(chosenIds);
        }

        // Someone who closed the window still has to know when something went wrong.
        if (!closeWhenStopped || result == WorkResult.Failed)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, succeeded ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        if (closeWhenStopped)
        {
            Close();
        }
    }

    private void SetWorking(bool working)
    {
        isWorking = working;
        installButton.Text = working ? "Stop" : "Install";
        var lockedWhileWorking = new Control[]
        {
            folderBox, browseButton, modChoices, selectAllButton, clearButton, reuseBundlesButton, undoButton
        };
        foreach (var control in lockedWhileWorking)
        {
            control.Enabled = !working;
        }
    }
}
