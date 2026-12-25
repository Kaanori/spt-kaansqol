# Kaan's QoL

One client plugin plus one small server mod that bundle my **former stand-alone quality-of-life mods** and add new ones such as **Magazine Swap**, **Barter Item Stacks**, **Fold Backpacks And Rigs** and **Smooth Sun**. On SPT 5.0 this is the only version of those mods - the stand-alone ones are not continued. Every module has its own section in the F12 menu with an **Enabled** switch at the top, so you only run what you want.

## How this mod was made (AI disclosure)

This mod was **programmed by Claude**, an AI assistant made by Anthropic.
**Kaan was the tester**: Kaan has no programming background, played with the mod
on SPT 5.0.0, reported what went wrong, and Claude fixed it. No human programmer
has reviewed the code. It is open source so anyone can check it — if you find a
bug, please open an [issue](https://github.com/Kaanori/spt-kaansqol/issues).

## Requirements

- SPT 5.0.0 (EFT 1.3.5.1). This version does not run on SPT 4.1 - see the older releases for that. This mod has a client part and a server part; the ZIP contains both.
- Replaces the stand-alone mods listed in the table. Remove their old DLLs/folders when upgrading.

## Installation

1. Download `KaansQoL-2.2.0.zip` from the [Releases](https://github.com/Kaanori/spt-kaansqol/releases) page.
2. Extract it **into your SPT game folder** (the folder that contains `EscapeFromTarkov.exe`).
   The ZIP already has the right layout; the mod ends up in `BepInEx/plugins/` (client part) and `SPT_Runtime/user/mods/KaansQoL/` (server part).
   On Windows, make sure "Extract All" does not add an extra subfolder.
3. Restart the SPT server and the game.

## Uninstall

**First split all stacks of barter items and unfold all backpacks and rigs in the game**, otherwise items can overlap in your stash.

Delete the mod's files from `BepInEx/plugins/` (client part) and `SPT_Runtime/user/mods/KaansQoL/` (server part) (settings: `BepInEx/config/` for client mods) and restart the SPT server and the game.

## What's inside – at a glance

| Module | Former mod | What it's for |
|---|---|---|
| Auto Run | AutoLaufen | Double-tap W and keep walking – no holding the key on long routes. |
| Turn To Look Direction | Blickrichtung | After free-look, your body turns to where you looked. |
| Sort Button | Sortierknopf | The stash's sort button for secure container, backpack and other containers – also in raid. |
| Accept All | AllesAnnehmen | One click takes all trader messages/items into the stash. |
| Weightless Secure Container | BehaelterOhneGewicht | What's inside the secure container doesn't count as weight. |
| Calm Wind | Windstille | Quieter wind ambience. |
| No Painkiller Filter | KeinSchmerzmittelFilter | No grey screen on painkillers – they still work. |
| Hack Keycard Doors | KartentuerHacken | Hack keycard doors instead of needing the card. |
| Lock Doors | TuerAbschliessen | Lock doors behind you, kick in any door, bots stay out. |
| Map Arrow Tip | PfeilSpitze | DynamicMaps arrows point with their tip at your position. |
| **Magazine Swap** | *new* | On reload the old magazine goes exactly where the new one came from. Drag a magazine onto a loaded weapon to swap them. |
| Zone Kills | ZonenKills | A kill counts for zone quests while *you* stand in the zone. |
| Dialogue Consequences | GespraechsFolgen | Shows below a reply which quests it completes, fails or unlocks. |
| **Smooth Sun** | *new* | Sunlight and shadows glide instead of jumping. |
| **Barter Item Stacks** | *new* | Screws, wires, tools and other barter items stack (default up to 10). |
| **Fold Backpacks And Rigs** | *new* | Empty backpacks and rigs without armour plates fold to half the width and height. |
| Golden Star Balm duration (server) | BalsamDauer | The balm's pain/radiation relief lasts longer (default 15 min). |
| All extracts (server) | AlleAusgaenge | Every extract of every map is always available. |
| No quest failures (server) | KeinAufgabenFehlschlag | Quests no longer fail by playing (kills, death, reputation, time limits). |

**Works together with** (optional, the matching module switches itself off if the partner is missing): DynamicMaps, ORBIT, VisitAPI.

| | |
|---|---|
| **Tested with** | SPT 5.0.0 (EFT 1.3.5.1), BepInEx 6, developed and played on Linux (Proton). |
| **Client** | `KaansQoL.dll` -> `BepInEx/plugins/KaansQoL/` (GUID `com.kaan.qol`) |
| **Server** | `KaansQoL.Server.dll` -> `SPT_Runtime/user/mods/KaansQoL/` (.NET 10) |
| **Optional partners** | DynamicMaps (module 12), ORBIT (module 09, only for the bot lock-out) - a module whose partner is missing simply stays off |
| **License** | MIT |

> **Quick context:** SPT is a purely *offline* version of Escape from Tarkov. Nothing here is meant for BSG's official servers. The hacking/lock/door modules and the sort-in-raid feature change single-player rules only.

## Modules

Every module is on by default (except where noted). F12 -> sections `01` ... `18` (10 and 11 were 4.1-only modules and are gone). All settings have English labels and tooltips.

| F12 section | Module (former mod) | What it does |
|---|---|---|
| **01 Auto Run** | AutoLaufen | Double-tap `W` (or press `Home`) and the character keeps walking forward. Stop keys (default `W A S D Space`), start keys, double-tap keys and window are editable with an in-menu key recorder (`+ Add key`). Optional: keep running with the inventory open, continuous sprint, on-screen hint. |
| **02 Turn To Look Direction** | Blickrichtung | Releasing the look-around key (middle mouse) turns the *body* to where you looked instead of snapping the head back. Option: adopt pitch too. |
| **03 Sort Button** | Sortierknopf | Adds the stash's sort button to the secure container and backpack (or every container) and lifts the game's "no sorting in raid" block for your own containers. Position, size and level are adjustable. |
| **04 Accept All** | AllesAnnehmen | One button (and hotkey `F9`) in the messenger window that takes **all** trader attachments from **all** traders straight into the stash, redeems profile bonuses and marks everything as read. Can also take over the paperclip button of each trader. |
| **05 Weightless Secure Container** | BehaelterOhneGewicht | The *contents* of the secure container no longer count towards carry weight (the container itself still weighs). |
| **06 Calm Wind** | Windstille | Dampens the wind ambience loop (the game never goes below 0.2 volume). Threshold and volumes adjustable. |
| **07 No Painkiller Filter** | KeinSchmerzmittelFilter | Removes the grey desaturation while a painkiller is active; the painkiller itself still works. |
| **08 Hack Keycard Doors** | KartentuerHacken | Adds **Hack** to locked keycard doors (hack time, range, success chance, label adjustable) and optionally shows only the matching card at the reader. |
| **09 Lock Doors** | TuerAbschliessen | Adds **Lock** to the door menu (with the key animation and sound), lets you kick in any door, stops bots from kicking in doors, and keeps bots out of doors *you* locked. A door kicked in from the side it normally opens towards swings away from you (it then opens in a direction the map was not built for, so in some places it can visibly stick into a wall or a door frame; can be switched off). Optionally also locks doors without a keyhole. |
| **12 Map Arrow Tip** | PfeilSpitze | DynamicMaps arrows point with their *tip* at your position and rotate around the tip. Needs DynamicMaps. |
| **13 Magazine Swap** | *new* | See below. |
| **14 Zone Kills** | ZonenKills | A kill counts for zone quests while *you* stand in the zone, wherever the enemy is. |
| **15 Dialogue Consequences** | GespraechsFolgen | Shows below each reply in a trader conversation which quests it completes, fails or unlocks. Known limit: quest flags and variable groups of VisitAPI packs cannot be read with VisitAPI 1.4, so the preview may be incomplete there. |
| **16 Smooth Sun** | *new* | The sunlight and all sun shadows glide every frame between the game's sun updates instead of jumping every 1 s / 0.5 s / 0.1 s (shadow quality Low / Medium / High). Idle on Ultra. Optional own update interval, jump threshold, log line. |
| **17 Barter Item Stacks** | *new* | See below. The stack size is set in the server part. |
| **18 Fold Backpacks And Rigs** | *new* | See below. |

### 13 Magazine Swap (new)

Vanilla: when you reload (`R`) the ejected magazine goes into the **smallest free grid of vest or pockets** - usually a pocket, whichever place the new magazine came from.

With this module the ejected magazine goes to **exactly the place the new magazine was taken from**: same container (vest, pocket, backpack, a case inside the backpack...), same position, same rotation - like dragging a magazine onto the weapon does it. If it does not fit there, the game behaves as usual.

| Setting | Default | |
|---|---|---|
| Enabled | on | |
| Empty magazines to backpack | off | An *empty* ejected magazine goes into the backpack first (if there is room), before the swap rule. |
| Never put magazines in pockets | off | The ejected magazine is never put into the pockets - neither by the swap nor by the game's own choice (which then uses the vest first, then the backpack). If there is absolutely no other room it still lands in the pockets rather than on the ground. |
| Swap by dragging onto a loaded weapon | on | Drag a magazine onto a weapon that already has one in it and the two are swapped, in the stash and in raid. The old magazine goes where the new one was lying, or to another free place if it does not fit there. With the weapon in your hands it starts a normal reload with that magazine (only with magazines you carry yourself). |
| Write log | off | Logs where each ejected magazine went. |

What it does **not** touch: quick reload (double `R` - the old magazine still drops on purpose), bots and other players, reloads with ammo/internal magazines, and magazines that are pinned. Limits: the old magazine must fit the new one's cell (different sizes -> vanilla), and the module is built on the game's own swap operation, so a game update that changes `ReloadExternalMagResult` may need a rebuild.

How it works (for the curious): a prefix on `Player.FirearmController.ReloadExternalMagResult.Run` replaces the move sequence by the game's own `ItemManipulator.Swap` (both items leave and enter at the same moment) and packs the result into a normal `ReloadExternalMagResult`, so animation, chamber round and ergonomics run unchanged. Two tiny prefixes make the UI events and a possible rollback run in swap order.

### 17 Barter Item Stacks (new)

Barter items stack up to 10 (`barterStacks.maxStack` in the server's `config.json`). Merge and split them like ammo or money. Trading, selling, quest hand-ins, crafts and hideout upgrades take only the pieces they need.

* **Not stacked:** dog tags, fuel, filters and everything else with a fill level, quest items, and graphics cards (the bitcoin farm would swallow a whole stack).
* **Found in raid stays found in raid:** such items cannot be put on a stack of other items, because the whole stack would lose the mark.
* Loot is not multiplied: crates and airdrops still contain single pieces.
* Leave the client module on while you use stacks. To switch stacking off, set `barterStacks.enabled` to `false`.
* **Split your stacks before you remove the mod, switch stacking off or lower `maxStack`.**

### 18 Fold Backpacks And Rigs (new)

Fold an **empty** backpack or rig with the middle mouse button or **Fold** in the context menu. It then takes up half the width and half the height (rounded up). Unfold it the same way; there must be enough room for the full size.

* Works on backpacks and on rigs **without** slots for armour plates. Headphones cannot be folded.
* It has to lie in a container or the stash to be folded, and nothing can be put into it while it is folded.
* `Enabled = off` only stops new folding; items that are already folded stay folded and can be unfolded.
* Needs both the client and the server part.
* **Unfold everything before you remove the mod**, otherwise the items go back to full size and overlap their neighbours.

## Server part (`KaansQoL.Server.dll`)

Replaces the server mods **BalsamDauer**, **AlleAusgaenge** and **KeinAufgabenFehlschlag**. Settings live in `user/mods/KaansQoL/config.json` (created on first start; edit and restart the server, no rebuild):

```json
{
  "balsamDuration": { "enabled": true, "minutes": 15, "effects": ["Pain", "RadExposure"] },
  "allExtracts":    { "enabled": true, "chance": true, "entryPoints": true, "timeWindows": true, "exceptions": ["E6"] },
  "noQuestFailures": { "enabled": true, "noFailures": true, "noTimeLimits": true, "includeDailies": true,
                       "keepStoryBranches": true, "liftSingleRaid": false, "noWaitTimes": false, "exceptions": [] },
  "barterStacks":   { "enabled": true, "maxStack": 10, "exceptions": [] }
}
```

* **balsamDuration** - Golden Star Balm keeps its Pain/RadExposure effects for `minutes` (vanilla 5:50 / 6:40 min). The tiny per-second energy/hydration buffs are deliberately not stretched.
* **allExtracts** - every extract of every map is always reachable: chance 100 %, all entry points merged, time windows opened (trains stay excluded). `exceptions` (since 1.2.0) lists extract names that are left as they are; default `E6` = Streets "Scav Checkpoint", which sits right next to the Labs transit and would pull you out before you reach the transit door.
* **noQuestFailures** - quests no longer fail by playing (kills, death, reputation, time limits). Story branches (quest against quest, dialogue choices) are kept on purpose. `liftSingleRaid` and `noWaitTimes` are extras and off by default.
* **barterStacks** - see module 17. `exceptions` lists item template ids that stay single. An existing `config.json` gets this section on the first start.

On the first start without a `config.json` the values of the old `user/mods/BalsamDauer/balsam.json` and `user/mods/AlleAusgaenge/ausgaenge.json` are copied over (log line `Migrated N settings from ...`); the old files are never changed or deleted. If you already moved the old server mod folders away, copy `balsam.json` / `ausgaenge.json` into `user/mods/KaansQoL/` before the first start - they are picked up from there too. If an old server mod is still installed next to it, a warning is logged (both would apply the same change - harmless but redundant).

## Installation

1. Close the game and the server.
2. Client: copy `KaansQoL.dll` to `BepInEx/plugins/KaansQoL/`.
3. Server: copy `KaansQoL.Server.dll` to `SPT_Runtime/user/mods/KaansQoL/`.
4. **If you used the former stand-alone mods, remove them** (see next section). Start game and server.

## Upgrading from the separate mods

* **Settings are migrated automatically.** On the first start (when `com.kaan.qol.cfg` does not exist yet, or for every setting that is new in it) the plugin reads the old files `BepInEx/config/<old GUID>.cfg` and copies every matching value into its own section. The log shows `Migrated N settings from <mod>`. The old `.cfg` files are only read - they are never changed or deleted.
* **No double patching.** If the old DLL of a module is still installed, that module stays **off** and the log says so (`Module '01 Auto Run' stays OFF: the old stand-alone mod AutoLaufen (com.kaan.autolaufen) is still installed ...`). The detection uses the old plugin GUID, so a half-finished update cannot patch the same game method twice. Remove the old DLL and restart to switch the module on.
* Removing the old DLLs is a manual step on purpose (the build never touches them): rename `X.dll` to `X.dll.vor-kaansqol-<date>` (BepInEx ignores that), and for the server mods move the folders out of `user/mods`.

| Old mod | Old DLL (`BepInEx/plugins/`) | Old GUID |
|---|---|---|
| AutoLaufen | `AutoLaufen.dll` | `com.kaan.autolaufen` |
| Blickrichtung | `Blickrichtung.dll` | `kaan.blickrichtung` |
| Sortierknopf | `Sortierknopf/Sortierknopf.dll` | `com.kaan.sortierknopf` |
| AllesAnnehmen | `AllesAnnehmen.dll` | `com.kaan.allesannehmen` |
| BehaelterOhneGewicht | `BehaelterOhneGewicht/BehaelterOhneGewicht.dll` | `com.kaan.behaelterohnegewicht` |
| Windstille | `Windstille.dll` | `com.kaan.windstille` |
| KeinSchmerzmittelFilter | `KeinSchmerzmittelFilter.dll` | `com.kaan.keinschmerzmittelfilter` |
| KartentuerHacken | `KartentuerHacken.dll` | `com.kaan.kartentuerhacken` |
| TuerAbschliessen | `TuerAbschliessen.dll` | `com.kaan.tuerabschliessen` |
| PfeilSpitze | `PfeilSpitze.dll` | `com.kaan.pfeilspitze` |
| BalsamDauer (server) | `user/mods/BalsamDauer/` | `com.kaan.balsamdauer` |
| AlleAusgaenge (server) | `user/mods/AlleAusgaenge/` | `com.kaan.alleausgaenge` |

## Formerly separate mods

These were published (or kept) as individual mods. Their Forge pages stay as they are for SPT 4.1; this combined mod supersedes them.

| Former mod | Forge page |
|---|---|
| AutoLaufen (Auto Run) | https://sp-mod.com/mod/3275/autolaufen-auto-run |
| Blickrichtung (Turn To Look Direction) | https://sp-mod.com/mod/3277/blickrichtung-turn-to-look-direction |
| AllesAnnehmen (Accept All) | https://sp-mod.com/mod/3271/allesannehmen-accept-all |
| BehaelterOhneGewicht (Weightless Secure Container) | https://sp-mod.com/mod/3272/behaelterohnegewicht-weightless-secure-container |
| Windstille (Calm Wind) | https://sp-mod.com/mod/3270/windstille-calm-wind |
| KartentuerHacken (Hack Keycard Doors) | https://sp-mod.com/mod/3278/kartentuerhacken-hack-keycard-doors |
| TuerAbschliessen (Lock Doors) | https://sp-mod.com/mod/3280/tuerabschliessen-lock-doors |
| AlleAusgaenge (All Extracts, server) | https://sp-mod.com/mod/3281/alleausgaenge-all-extracts |
| BalsamDauer (Golden Star Balm Duration, server) | https://sp-mod.com/mod/3282/balsamdauer-golden-star-balm-duration |
| Sortierknopf, KeinSchmerzmittelFilter, PfeilSpitze | never published separately |

## Building from source

Needs the .NET 10 SDK and an SPT 5.0.0 installation (the server DLLs are referenced from there; the client references come from NuGet).
The DynamicMaps mod must be installed in that folder as well.

```bash
./build.sh             # Linux: build only
./build.sh --install   # build and copy into the game folder
```
```powershell
.\build.ps1            # Windows
.\build.ps1 -Install
```

The game folder is set in `Directory.Build.props` (Windows default `C:/SPT`)
or via the environment variable `SPT_DIR`.

## Support

Bugs and questions: [GitHub issues](https://github.com/Kaanori/spt-kaansqol/issues).

## License

MIT — see [LICENSE](https://github.com/Kaanori/spt-kaansqol/blob/main/LICENSE).
