# Kaan's QoL

**26 quality-of-life features in one mod.** It bundles my **former stand-alone mods** and adds new ones. Every client module has its own section in the F12 menu with an **Enabled** switch at the top, so you only run what you want.

> **New in 2.5** (not tested in the game yet - please report problems)
> - **Fitting items light up** when you hold the mouse over a weapon, helmet or armor
> - **Use food, drinks and meds straight from the ground**
>
> **New in 2.4** (not tested in the game yet - please report problems)
> - **Right-click menu while searching** containers and bodies
> - **Weapon to the left shoulder when you lean left** (off by default)
> - **Swap targets are marked in blue**, green is again only what can be combined

---

## Features

The number is the section in the F12 menu.

### 🎒 Inventory and stash

| Module | What it does |
|---|---|
| **03 Sort Button** | The stash's sort button for secure container, backpack and other containers - also in raid. 🆕 A second button empties the worn backpack into the stash |
| **04 Accept All** | One click takes all trader messages and items into the stash |
| **05 Weightless Secure Container** | What's inside the secure container doesn't count as weight |
| **13 Magazine Swap** | On reload the old magazine goes exactly where the new one came from. Drag a magazine onto a loaded weapon to swap them |
| **17 Barter Item Stacks** | Screws, wires, tools and other barter items stack |
| **18 Fold Backpacks And Rigs** | Empty backpacks and rigs without armour plates fold to half the width and height |
| **19 Swap Items** | Drag an item onto another one and the two trade places |
| **20 Top Up Magazines** | One key fills the magazines in your rig and pockets with the best ammo you carry there |
| **21 Context Menu While Searching** 🆕 | The right-click menu also opens while a container or body is still being searched |
| **23 Highlight Fitting Items** 🆕 | Hold the mouse over a weapon, helmet or armor and everything that fits it lights up |
| **24 Use Loose Loot** 🆕 | Eat, drink and heal straight from the ground, without picking the item up |

### 🚪 Movement and doors

| Module | What it does |
|---|---|
| **01 Auto Run** | Double-tap `W` and keep walking - no holding the key on long routes |
| **02 Turn To Look Direction** | After free-look, your body turns to where you looked |
| **08 Hack Keycard Doors** | Hack keycard doors instead of needing the card |
| **09 Lock Doors** | Lock doors behind you, kick in any door, bots stay out |
| **22 Left Shoulder When Leaning** 🆕 | Lean left and the weapon goes to the left shoulder. Off by default |

### 📜 Quests and map

| Module | What it does |
|---|---|
| **12 Map Arrow Tip** | DynamicMaps arrows point with their tip at your position |
| **14 Zone Kills** | A kill counts for zone quests while *you* stand in the zone |
| **15 Dialogue Consequences** | Shows below a reply which quests it completes, fails or unlocks |
| **No quest failures** (server) | Quests no longer fail by playing (kills, death, reputation, time limits) |
| **All extracts** (server) | Every extract of every map is always available |
| **10 Map Extracts** 🆕 | Switch every single extract on or off, map by map, without a restart |
| **25 Server Settings** 🆕 | The settings of the server part, right in the F12 menu |
| **26 Skip Profile Selection** 🆕 | No more "Select profile and mode" on game start, straight into the PvE zone |

### 🌤️ Sight, sound and healing

| Module | What it does |
|---|---|
| **06 Calm Wind** | Quieter wind ambience |
| **07 No Painkiller Filter** | No grey screen on painkillers - they still work |
| **16 Smooth Sun** | Sunlight and shadows glide instead of jumping |
| **Golden Star Balm duration** (server) | The balm's pain and radiation relief lasts longer (default 15 min) |

**Works together with** DynamicMaps, ORBIT and VisitAPI. All three are optional: without them only the matching function stays off.

**Another mod does the same?** Then only that one module of ours stays off and the log says why: **04 Accept All** with ReceiveAllChats, **18 Fold Backpacks And Rigs** with Foldables. With ThisIsSparta, its kick prompt decides whether the kick succeeds. Note: Foldables 2.0.1 marks itself as incompatible and does not load next to Kaan's QoL at all.

> **Quick context:** SPT is a purely *offline* version of Escape from Tarkov. Nothing here is meant for BSG's official servers. The hacking/lock/door modules and the sort-in-raid feature change single-player rules only.

---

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

1. Download `KaansQoL-2.6.2.zip` from the [Releases](https://github.com/Kaanori/spt-kaansqol/releases) page.
2. Extract it **into your SPT game folder** (the folder that contains `EscapeFromTarkov.exe`).
   The ZIP already has the right layout; the mod ends up in `BepInEx/plugins/` (client part) and `SPT_Runtime/user/mods/KaansQoL/` (server part).
   On Windows, make sure "Extract All" does not add an extra subfolder.
3. Restart the SPT server and the game.

## Uninstall

**First split all stacks of barter items and unfold all backpacks and rigs in the game**, otherwise items can overlap in your stash.

Delete the mod's files from `BepInEx/plugins/` (client part) and `SPT_Runtime/user/mods/KaansQoL/` (server part) (settings: `BepInEx/config/` for client mods) and restart the SPT server and the game.

---

## The new modules in detail

### 13 Magazine Swap

Without the mod, the ejected magazine goes into the smallest free spot of vest or pockets. With it, the magazine goes to **exactly the place the new one was taken from**: same container, same position, same rotation. If it does not fit there, the game behaves as usual.

| Setting | Default | What it does |
|---|---|---|
| **Swap by dragging onto a loaded weapon** | on | Drag a magazine onto a weapon that already has one in it and the two are swapped, in the stash and in raid. The old one goes where the new one was lying, or to another free place. With the weapon in your hands it starts a normal reload (only with magazines you carry yourself). |
| **Empty magazines to backpack** | off | An *empty* magazine goes into the backpack first, if there is room. |
| **Never put magazines in pockets** | off | Vest first, then backpack. Pockets only if there is no other room, so nothing lands on the ground. |
| **Write log** | off | Logs where each ejected magazine went. |

**Not touched:** quick reload (double `R` still drops the magazine), bots and other players, internal magazines, and pinned magazines.

### 17 Barter Item Stacks

Merge and split barter items like ammo or money, up to 10 per stack. Ctrl+click and picking up loose loot add to a stack you already have. Trading, selling, quest hand-ins, crafts and hideout upgrades take only the pieces they need.

- **Stack size and off switch:** `barterStacks` in the server's `config.json`. Leave the client module on while you use stacks.
- **Not stacked:** dog tags, fuel, filters and everything else with a fill level, quest items, and graphics cards (the bitcoin farm would swallow a whole stack).
- **Found in raid stays found in raid:** such items cannot be mixed with others, because the whole stack would lose the mark.
- **Hiding items for a quest:** each time you hide something, one piece is taken from the stack. If a spot needs 3, hide 3 times.
- **Loot is not multiplied:** crates and airdrops still contain single pieces.

> **Important:** split your stacks before you remove the mod, switch stacking off or lower `maxStack`.

### 18 Fold Backpacks And Rigs

Fold an **empty** backpack or rig with the **middle mouse button** or **Fold** in the context menu. It then takes up half the width and half the height (rounded up). Unfold it the same way; there must be enough room for the full size.

- **Works on** backpacks and on rigs **without** slots for armour plates. Headphones cannot be folded.
- **To fold it,** it has to lie in the stash or a container. Nothing can be put into it while it is folded.
- **Switched off,** nothing new can be folded; folded items stay folded and can be unfolded.
- **Needs both** the client and the server part.

> **Important:** unfold everything before you remove the mod, otherwise the items go back to full size and overlap their neighbours.

### 19 Swap Items

Drop an item onto another one and the two trade places, if both fit (turned if needed). Works in every grid: stash, backpack, rig, pockets and loot containers.

- **Only where the game would refuse the drop.** Stacking, loading ammo, attaching parts and putting things into containers work as usual.
- **Not swapped:** containers, backpacks and rigs as the target (dropping there means "put inside"), pinned items and equipment slots.
- **Outside of a raid** only inside your own inventory, not with mail or the scav box.
- **Colours while dragging:** blue = the two would trade places, green = the game can combine them. **Mark swap targets in blue** (on by default) switches the blue marking off.

### 20 Top Up Magazines

Tap `K` in a raid. The magazines in your rig and pockets are filled one after the other, the ones for the weapon in your hands first. The round with the highest penetration is used first. It works with the inventory closed and while you move; your character lowers the weapon and gets the hands busy meanwhile. A loading ring on the screen shows the magazine and its rounds.

| Setting | Default | What it does |
|---|---|---|
| **Hotkey** | `K` | Tap to start, tap again to stop. No need to hold it. |
| **Ammo from backpack and secure container** | off | Also uses ammo lying directly in the backpack or secure container. |
| **Show loading display** | on | Shows the magazine, a loading ring and the number of rounds on the screen while topping up. |

Every round takes the normal loading time. It also stops when you shoot, aim, switch the weapon or load something by hand. The game uses `K` for push-to-talk as well - change one of the two if you play with voice chat.

### 21 Context Menu While Searching

The game refuses the right-click menu while a container or body is being searched. With this module it opens for every item that is already found.

### 22 Left Shoulder When Leaning

**Off by default.** Lean left and the weapon goes to the left shoulder, straighten up and it comes back. If you were already on the left shoulder, it stays there. Where the game does not allow the left shoulder (prone, some weapons), nothing changes.

### 23 Highlight Fitting Items

Hold the mouse over a weapon, a helmet or armor. Every visible item that fits it lights up in green: attachments, magazines, plates and ammo, also what fits the parts already attached. Items you have not examined yet are not marked.

| Setting | Default | What it does |
|---|---|---|
| **Delay in seconds** | 0.25 | How long the mouse has to rest on the item before the fitting items light up. |

It only checks whether an item fits a slot. Two parts that block each other are both marked.

### 24 Use Loose Loot

Food, drinks and meds lying around get a **Use** entry in the menu next to **Take** - also when your inventory is full. Food and drinks are used completely. What is left of a med kit stays on the ground. Only for items you have examined.

### Foldable sections in the F12 menu

With the menu mod BetterBepInEx, the sections of Kaan's QoL can be folded: `[+]` = closed, `[-]` = open. Click the section name. All sections are closed when the game starts, and the search still finds everything. With the menu that comes with SPT the sections stay as they are.

### 25 Server Settings

The server features (All extracts, Golden Star Balm duration, No quest failures, Barter stacks) used to be set only in the server's `config.json`. Their switches and numbers are now in the F12 menu too.

- **The server keeps the values.** After the game has started, the section shows what is in `config.json`. A change in the menu is sent to the server and written to that file.
- **All extracts** (section **10 Map Extracts**) counts from the next raid.
- **Balm duration and barter stacks** take effect at once.
  - ⚠️ **Warning:** split bigger stacks **before** you lower the stack size or switch stacking off. Stacks that are too big can cause problems.
- **No quest failures** counts after your next raid, because the game only fetches its quests again then. No restart needed.
  - ⚠️ **Warning:** if you change it and go straight into a raid, that raid still has the old quest rules.
- **Lists** (`effects`, the exceptions of quests and stacks) are still edited in `config.json`.
- **Needs both** the client and the server part in version 2.6.1 or newer. With an older server part these changes still need a restart.

### 26 Skip Profile Selection

The game no longer stops at "Select profile and mode" on every start. It loads straight into the PvE zone, the only one SPT can select. If there is no selectable PvE profile (for example a new account without a character), the screen stays as usual, and it still opens when you call it up from the menu. A change of the switch counts from the next game start.

### 10 Map Extracts

The extracts have their own section: the main switches of All extracts, and below them one entry per map that folds out and shows one ON/OFF button for every single extract. Off = "All extracts" leaves this extract exactly as in the game - useful when a quest item lies inside an extract zone and the extract would pull you out first. It counts from the next raid.

---

## The other modules in detail

Every module except 22 is on by default. Sections 10 and 11 were for SPT 4.1 only and are gone.

- **01 Auto Run:** double-tap `W` or press `Home`. Start keys, stop keys (default `W A S D Space`) and the double-tap window can be changed in the menu (`+ Add key`). Optional: keep running with the inventory open, continuous sprint, on-screen hint.
- **02 Turn To Look Direction:** releasing the look-around key (middle mouse) turns the *body* instead of snapping the head back. Option: adopt pitch too.
- **03 Sort Button:** for the secure container and backpack, or for every container. Position, size and level are adjustable.
  - **Empty backpack button:** sits next to the sort button of the worn backpack and moves everything in it into the stash. Stacks are filled up first. What does not fit, and locked items, stay in the backpack. Not shown in raid. Can be switched off.
- **04 Accept All:** button and hotkey `F9` in the messenger window. Takes the attachments of **all** traders, redeems profile bonuses and marks everything as read. Can also take over the paperclip button of each trader.
- **05 Weightless Secure Container:** only the *contents* are weightless, the container itself still weighs.
- **06 Calm Wind:** threshold and volumes are adjustable (the game itself never goes below 0.2 volume).
- **07 No Painkiller Filter:** removes only the grey filter, not the effect of the painkiller.
- **08 Hack Keycard Doors:** hack time, range, success chance and label are adjustable. Optionally shows only the matching card at the reader.
- **09 Lock Doors:** adds **Lock** to the door menu, with the key animation and sound. Bots cannot kick in doors and stay out of doors *you* locked (the lock-out needs ORBIT). Optionally also locks doors without a keyhole.
  - A door kicked in from the side it normally opens towards swings away from you. It then opens in a direction the map was not built for, so in some places it can visibly stick into a wall or a door frame. Can be switched off.
- **12 Map Arrow Tip:** the arrow also rotates around its tip. Needs DynamicMaps.
- **14 Zone Kills:** it does not matter where the enemy is.
- **15 Dialogue Consequences:** quest flags and variable groups of VisitAPI packs cannot be read with VisitAPI 1.4, so the preview may be incomplete there.
- **16 Smooth Sun:** the game moves the sun only every 1 s / 0.5 s / 0.1 s (shadow quality Low / Medium / High); this fills the gaps. Idle on Ultra. Optional own update interval and jump threshold.

---

## Server settings

The server part is set in `SPT_Runtime/user/mods/KaansQoL/config.json`. The file is created on the first start. If you edit the file by hand, restart the server. The switches and numbers are also in the F12 menu, section **25 Server Settings**.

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

---

## Upgrading from the separate mods

1. **Remove the old mods** from the table below. If an old client mod is still installed, its module stays **off** and the log says so.
2. **Your settings are taken over automatically.** The plugin reads the old files `BepInEx/config/<old GUID>.cfg`, the server part the old `balsam.json`, `ausgaenge.json` and quest settings. The old files are never changed or deleted.
3. If the old server mod folders are already gone, copy `balsam.json` / `ausgaenge.json` into `user/mods/KaansQoL/` before the first start.

The old Forge pages stay as they are for SPT 4.1. On SPT 5.0 this is the only version of these mods.

| Former mod | Now | Old GUID |
|---|---|---|
| [AutoLaufen](https://sp-mod.com/mod/3275/autolaufen-auto-run) | 01 Auto Run | `com.kaan.autolaufen` |
| [Blickrichtung](https://sp-mod.com/mod/3277/blickrichtung-turn-to-look-direction) | 02 Turn To Look Direction | `kaan.blickrichtung` |
| Sortierknopf | 03 Sort Button | `com.kaan.sortierknopf` |
| [AllesAnnehmen](https://sp-mod.com/mod/3271/allesannehmen-accept-all) | 04 Accept All | `com.kaan.allesannehmen` |
| [BehaelterOhneGewicht](https://sp-mod.com/mod/3272/behaelterohnegewicht-weightless-secure-container) | 05 Weightless Secure Container | `com.kaan.behaelterohnegewicht` |
| [Windstille](https://sp-mod.com/mod/3270/windstille-calm-wind) | 06 Calm Wind | `com.kaan.windstille` |
| KeinSchmerzmittelFilter | 07 No Painkiller Filter | `com.kaan.keinschmerzmittelfilter` |
| [KartentuerHacken](https://sp-mod.com/mod/3278/kartentuerhacken-hack-keycard-doors) | 08 Hack Keycard Doors | `com.kaan.kartentuerhacken` |
| [TuerAbschliessen](https://sp-mod.com/mod/3280/tuerabschliessen-lock-doors) | 09 Lock Doors | `com.kaan.tuerabschliessen` |
| PfeilSpitze | 12 Map Arrow Tip | `com.kaan.pfeilspitze` |
| ZonenKills | 14 Zone Kills | `com.kaan.zonenkills` |
| GespraechsFolgen | 15 Dialogue Consequences | `com.kaan.gespraechsfolgen` |
| [BalsamDauer](https://sp-mod.com/mod/3282/balsamdauer-golden-star-balm-duration) (server) | Golden Star Balm duration | `com.kaan.balsamdauer` |
| [AlleAusgaenge](https://sp-mod.com/mod/3281/alleausgaenge-all-extracts) (server) | All extracts | `com.kaan.alleausgaenge` |
| KeinAufgabenFehlschlag (server) | No quest failures | - |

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

<sub>☕ If you like the mod: [ko-fi.com/lowbuget](https://ko-fi.com/lowbuget)</sub>
