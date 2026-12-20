# Unofficial BattleTech Extended: Tactics Installer Tool

One program, `BEXT-Installer.exe`, that installs BattleTech Extended Tactics (BEXT) 2.0.0.4 with all 13 Community Asset Bundles (CAB), plus the add-ons you tick.

## Use

1. Download two files in your browser, because their site has no direct link for programs. Leave them in Downloads:
   - [Extended_Tactics_2_0_0_4.zip](https://discourse.modsinexile.com/t/battletech-extended-tactics/1859)
   - [The Big Deal Add-On, BEX 2.0 Full Pack](https://discourse.modsinexile.com/t/the-big-deal-add-on-for-battletech-extended-tactics/631), only if you want The Big Deal or the Lore Pack
2. Start `BEXT-Installer.exe` (from [Releases](https://github.com/drewpi/Unofficial-BattleTech-Extended-Tactics-Installer-Tool/releases)), choose the BATTLETECH folder, tick what you want, and press Install.

Everything else comes from each author's GitHub, at a fixed version that is checked after download. Asset bundles that are already in the Mods folder are kept. With "Reuse asset bundles from another game folder" they are copied from another install. Only missing ones are downloaded (12 GB for all 13).

Your old Mods folder is replaced and kept as a backup. "Undo last install" puts it back. If an undo is blocked by an open file, close that program and undo again: it goes on where it stopped. Undo also works after the game folder was moved or renamed. Mods and settings you added yourself stay in the backup; they are not carried over.

## Options

| Option | Also installs |
|---|---|
| CAC | |
| Expansion Pack | CAC |
| Solaris 7 | |
| The Big Deal | Improved Medical Upgrades (can be cleared) |
| Lore Pack: 4th Succession War | CAC, The Big Deal, Solaris 7, More Missions, Company Decorations |
| Blacknova: More Missions, Command Abilities, No Easy Fix | CAC |
| Blacknova: Company Decorations | |
| Cato: Custom Voices BEXT | CAC |
| Cato: Rep Dialogue Variety, Loading Tips, Triple Argo Costs, Better Clan Salvage, Directorate Restored, Friendly Fire | |
| Cato: Pilot Sprites | Commander Portrait Loader |

Blacknova's Family Business, Hard to Resolve and Rusted Metal are not in the list: their repositories hold only a README.

## How collisions are prevented

The whole Mods folder is built in a side folder first. Every file has one owner. A second mod may touch a file only when its content is the same, or when `catalog.json` has a rule for that path and that owner. Anything else stops the install before the game folder is touched. Files that two mods both need to change are merged (`src/Merging`). `BEXT-Installer\report.txt` in the game folder lists every merge and replacement.

## The Big Deal

- The edition with or without CAC is picked from what you ticked.
- Its whole copies of MechAffinity's settings and affinities would undo BEXT's and the Expansion Pack's, so only what they add is merged in. No chassis is placed twice, which would stop the game from loading.
- With Solaris 7, its patch is one added line in `BT_Extended_Timeline/mod.json`. The patch's own files are not copied: they would drop CAC and Expansion Pack settings.
- Its JwTweaks is left out when the Expansion Pack brings its own.

## Command line

    BEXT-Installer --list
    BEXT-Installer --check
    BEXT-Installer --game DIR --install cac,ep,tbd      (or: all, none)
    BEXT-Installer --game DIR --restore
      --source DIR    also take packages, or asset bundles, from this folder
      --offline       download nothing
    BEXT-Installer --content-hash ZIP     the contentHash of a repository zip, for catalog.json

## Changing the code

`src` has one folder per step of an install:

| Folder | What it does |
|---|---|
| `Catalog` | Reads `catalog.json`: the mods, their versions, and which files they may replace |
| `Packages` | Finds or downloads the zips and asset bundles, and lists the files in them |
| `Staging` | Builds the new Mods folder to one side, and detects collisions |
| `Merging` | Merges files that several mods change, and works out ModTek's load order |
| `Installation` | Puts the result in the game folder, with backup, undo and report. Start reading at `Installer.cs` |
| `GameFiles` | Finds the game, and file helpers |
| `Ui` | The window and the command line |

    dotnet build src -c Release -o build

## Changing a version or adding a mod

1. Edit `catalog.json`. Mods are installed in the order of that file. The fields are explained in `src/Catalog`.
2. For a `gitHubSource` package, download the repository's zip for that commit and get its `contentHash` with `--content-hash`. The other kinds use the zip's SHA-256.
3. Build, and run `--check`. It tries every possible set of options and lists any collision. It takes a few minutes.
4. When two mods have different versions of one file, decide which one is right and add a `mayReplace` rule, or write a merge in `src/Merging/SharedFileMerges.cs` when both are needed.

## License

The installer is under the [MIT License](LICENSE). It contains Newtonsoft.Json, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The mods are not part of this repository. They belong to their authors, and are downloaded from where the authors published them. This is a fan project, not connected to the makers of BATTLETECH.
