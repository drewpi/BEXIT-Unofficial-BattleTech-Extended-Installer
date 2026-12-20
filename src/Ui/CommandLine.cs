using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace BextInstaller;

/// <summary>Runs the installer without a window.</summary>
public class CommandLine : IInstallerUi
{
    private const string Help =
@"Unofficial-BattleTech-Extended-Tactics-Installer-Tool.exe, without options, opens the window. The options:
  --list                              options and their ids
  --check                             collision check of every possible set of options
  --content-hash ZIP                  the contentHash of a repository zip, for catalog.json
  --game DIR --install cac,ep,tbd     (or: all, or: none for BEXT + CAB only)
  --game DIR --restore                puts back the state before the last install
  --source DIR    also take packages from this folder, or asset bundles from this game folder (may be repeated)
  --offline       download nothing";

    private const int Success = 0;
    private const int Failure = 1;
    private const int WrongArguments = 2;
    private const int Stopped = 3;

    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(15);

    private readonly string[] args;
    private readonly CancellationTokenSource cancellationSource = new();
    private DateTime lastProgress;

    public CommandLine(string[] args)
    {
        this.args = args;
    }

    public CancellationToken Cancellation => cancellationSource.Token;

    public void Log(string line) => Console.WriteLine(line);

    public void ShowProgress(string activity, double? fraction = null)
    {
        if (DateTime.Now - lastProgress > ProgressInterval)
        {
            lastProgress = DateTime.Now;
            Console.WriteLine($"  {activity}");
        }
    }

    public int Run()
    {
        ConnectToConsole();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true; // stop in an orderly way instead of at once
            cancellationSource.Cancel();
        };

        try
        {
            return RunCommand();
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Stopped. Nothing in the game folder was changed.");
            return Stopped;
        }
        catch (InstallException e)
        {
            Console.WriteLine($"ERROR: {e.Message}");
            return Failure;
        }
        catch (Exception e)
        {
            Console.WriteLine($"ERROR: {e}");
            return Failure;
        }
    }

    private int RunCommand()
    {
        var catalog = ModCatalog.Load();
        if (HasFlag("--list"))
        {
            ListChoices(catalog);
            return Success;
        }
        if (HasFlag("--check"))
        {
            return CheckCollisions(catalog) ? Success : Failure;
        }
        if (FindValues("--content-hash").FirstOrDefault() is { } zipFile)
        {
            Console.WriteLine(PackageStore.HashContents(zipFile, Cancellation));
            return Success;
        }

        var gameFolder = FindValues("--game").FirstOrDefault();
        var modsToInstall = FindValues("--install").FirstOrDefault();
        if (gameFolder == null || (modsToInstall == null && !HasFlag("--restore")))
        {
            Console.WriteLine(Help);
            return WrongArguments;
        }

        var installer = new Installer(new GameFolder(gameFolder), catalog, this, FindValues("--source"), DownloadsAllowed);
        if (modsToInstall == null)
        {
            installer.UndoLastInstall();
        }
        else
        {
            installer.Install(ParseChoices(catalog, modsToInstall));
        }
        return Success;
    }

    private bool DownloadsAllowed => !HasFlag("--offline");

    private bool HasFlag(string name) => args.Contains(name);

    /// <summary>Returns the argument after each occurrence of this name.</summary>
    private List<string> FindValues(string name)
    {
        var values = new List<string>();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
            {
                values.Add(args[i + 1]);
            }
        }
        return values;
    }

    private static List<string> ParseChoices(ModCatalog catalog, string text)
    {
        switch (text)
        {
            case "all":
                return catalog.Choices.Select(mod => mod.Id).ToList();
            case "none":
                return new List<string>();
            default:
                return text.Split(',').ToList();
        }
    }

    private static void ListChoices(ModCatalog catalog)
    {
        foreach (var mod in catalog.Choices)
        {
            var required = mod.Requires.Count > 0 ? $"  (adds: {string.Join(", ", mod.Requires)})" : "";
            Console.WriteLine($"{mod.Id,-18} {mod.Name} {mod.Package.Version}{required}");
        }
    }

    private bool CheckCollisions(ModCatalog catalog)
    {
        var downloader = new Downloader(this, DownloadsAllowed);
        var store = new PackageStore(GameFolder.CacheWithoutGame, FindValues("--source"), downloader, Cancellation);
        using var packages = new PackageReader(store);
        return new CollisionCheck(catalog, packages).Run(Console.WriteLine);
    }

    /// <summary>A program with a window has no console of its own, so it has to use the one it was started from.</summary>
    private static void ConnectToConsole()
    {
        if (Console.IsOutputRedirected)
        {
            return;
        }
        const int parentProcess = -1;
        AttachConsole(parentProcess);
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.WriteLine();
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
