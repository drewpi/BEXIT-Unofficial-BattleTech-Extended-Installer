# BEXTI - BattleTech Extended Tactics Installer

One program, `BEXTI.exe`, that installs BattleTech Extended Tactics (BEXT) 2.0.0.4 with all 13 Community Asset Bundles (CAB), plus the add-ons you tick.

## Use

1. Start `BEXTI.exe` (from [Releases](https://github.com/drewpi/BEXTI-Unofficial-BattleTech-Extended-Tactics-Installer/releases)), choose the BATTLETECH folder, tick what you want, and press Install.
2. One file has to be downloaded in your browser, because its site has no direct link for programs: [Extended_Tactics_2_0_0_4.zip](https://discourse.modsinexile.com/t/battletech-extended-tactics/1859). When it is missing, the installer opens its page for you. Save it in Downloads, then press Install again.
3. The Big Deal is ticked by default, but optional. If you keep it (or the Lore Pack, which needs it), a second file comes the same way: [The Big Deal Add-On, BEX 2.0 Full Pack](https://discourse.modsinexile.com/t/the-big-deal-add-on-for-battletech-extended-tactics/631).

Everything else comes from each author's GitHub, at a fixed version that is checked after download. Asset bundles that are already in the Mods folder are kept. With "Reuse asset bundles from another game folder" they are copied from another install. Only missing ones are downloaded (12 GB for all 13).

Your old Mods folder is replaced and kept as a backup. "Undo last install" puts it back. If an undo is blocked by an open file, close that program and undo again: it goes on where it stopped. Undo also works after the game folder was moved or renamed. Mods and settings you added yourself stay in the backup; they are not carried over.

## Options

The first tab, "Recommended Core Add-ons", has CAC, Solaris 7, Expansion Pack, The Big Deal and the Lore Pack ticked when the window opens. The Big Deal's Improved Medical Upgrades is not. The Lore Pack lists what it needs under it: CAC, Solaris 7, The Big Deal, More Missions and Company Decorations. "Clear" unticks everything.

| Option | Also installs |
|---|---|
| CAC | |
| Expansion Pack | CAC |
| Solaris 7 | |
| The Big Deal (needs one more browser download) | Improved Medical Upgrades (can be cleared) |
| Lore Pack: 4th Succession War | CAC, The Big Deal, Solaris 7, More Missions, Company Decorations |
| Blacknova: More Missions | CAC |
| Blacknova: Company Decorations | |

Blacknova's Family Business, Hard to Resolve and Rusted Metal are not in the list: their repositories hold only a README.

## More mods, utility mods, cheats (other tabs)

The "More mods" tab lists the other optional mods of the [community spreadsheet](https://docs.google.com/spreadsheets/d/1WOUP5tXFidmdEVWDyvDLMNHifyPbCie_s5S-Uwgk_hw), Blacknova's Command Abilities and No Easy Fix, and Cato's mods: Rep Dialogue Variety, Loading Tips, Triple Argo Costs, Better Clan Salvage, Directorate Restored and Friendly Fire. Utility mods and cheats and shortcuts have tabs of their own, and "Select all" does not tick anything on them.

## UCU marks and AI-generated art

Each mod in the list shows how it runs with the Unofficial Community Update (UCU): `[UCU ✓]` works, `[UCU ✗ do not use]` does not work, `[UCU ?]` not tested. The marks come from the "UCU ok?" column of the community spreadsheet: TRUE is ✓; FALSE is ? unless the spreadsheet says the mod must not be used with UCU, which is ✗; mods that are not on the spreadsheet are ?. Today only Crystal Clear is ✗: UCU has it built in. Set it per mod with `"ucu": "yes"`, `"no"` or `"unknown"` (the default) in `catalog.json`.

Mods whose pictures were made with an AI image generator have `"aiGenerated": true`, and the list says so. Only BTEP has it: its README says the images were generated from a concept word per folder.

## How collisions are prevented

The whole Mods folder is built in a side folder first. Every file has one owner. A second mod may touch a file only when its content is the same, or when `catalog.json` has a rule for that path and that owner. Anything else stops the install before the game folder is touched. Files that two mods both need to change are merged (`src/Merging`). `BEXT-Installer\report.txt` in the game folder lists every merge and replacement.

## The Big Deal (optional)

Nothing else needs The Big Deal except the Lore Pack. When you do tick it:

- The edition with or without CAC is picked from what you ticked.
- Its whole copies of MechAffinity's settings and affinities would undo BEXT's and the Expansion Pack's, so only what they add is merged in. No chassis is placed twice, which would stop the game from loading.
- With Solaris 7, its patch is one added line in `BT_Extended_Timeline/mod.json`. The patch's own files are not copied: they would drop CAC and Expansion Pack settings.
- Warning, shown before the install: if all of the Solaris patch's files were installed, its whole copy of `BT_Extended_Timeline/mod.json` would undo what CAC and the Expansion Pack change in that file. So only its one added line is applied. The patch's other file, the Solaris7 faction in The Big Deal's `enums/Faction.json`, is not added.
- Its JwTweaks is left out when the Expansion Pack brings its own.

## Command line

Options of `BEXTI.exe`:

    --list
    --check
    --game DIR --install cac,ep,tbd      (or: all, none)
    --game DIR --restore
      --source DIR    also take packages, or asset bundles, from this folder
      --offline       download nothing
    --content-hash ZIP     the contentHash of a repository zip, for catalog.json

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

The installer is under the [MIT License](LICENSE), except for the banner and the icon: `src/Ui/Banner.jpg` and `src/BEXTI.ico` are artwork from the game BATTLETECH and belong to their owners, and the title in `src/Ui/BannerTitle.png` is set in the font Battletech Oldstyle by Jason M. Knight, which is free for non-profit use. It contains Newtonsoft.Json, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The mods are not part of this repository. They belong to their authors, and are downloaded from where the authors published them. This is a fan project, not connected to the makers of BATTLETECH.
