# Changelog

## 2.6.2 — 2026-12-31

- **New in 03 Sort Button: empty the backpack with one click.** A second button next to the sort button moves everything in the worn backpack into the stash. What does not fit stays in the backpack. Not shown in raid, can be switched off.
- **New: 26 Skip Profile Selection.** The game no longer stops at "Select profile and mode" on every start and loads straight into the PvE zone. The screen still opens from the menu. Can be switched off.
- **Fewer conflicts with other mods** (reported by henry10167 on the Forge):
  - **04 Accept All** stays off when ReceiveAllChats is installed, **18 Fold Backpacks And Rigs** when Foldables is installed. The log says why.
  - **09 Lock Doors:** "Kicking in always succeeds" no longer overrules the kick prompt of ThisIsSparta. Doors you locked can be opened by other door mods again, the lock-out is only active with ORBIT.
  - **08 Hack Keycard Doors:** menu entries that other mods add at the card reader are kept.
  - Not tested together with these mods.
- **Not tested in the game yet, except the backpack button - please report problems.** If the game does not get past the start, set `Enabled = false` under `[26 Skip Profile Selection]` in `BepInEx/config/com.kaan.qol.cfg`.

## 2.6.1 — 2026-12-29

- **25 Server Settings: no more restarts.** Balm duration and Barter stacks now take effect at once. "No quest failures" counts after your next raid, because the game only fetches its quests again then.
- ⚠️ **Warning:** split bigger stacks **before** you lower the stack size or switch Barter stacks off. Stacks that are too big can cause problems.
- ⚠️ **Warning:** if you change "No quest failures" and go straight into a raid, that raid still has the old quest rules.
- **New: foldable sections in the F12 menu**, if you use the menu mod BetterBepInEx. Click a section name to open or close it. All sections are closed when the game starts. The search still finds everything.
- Update both the client and the server part.
- **Only briefly tested in the game - please report problems.**

## 2.6.0 — 2026-12-29

- **New: 25 Server Settings and 10 Map Extracts.** The settings of the server part are now in the F12 menu: All extracts (on/off, chance, spawn sides, time windows), Golden Star Balm duration, No quest failures and Barter stacks. Until now they could only be changed in the server's `config.json`. Asked for by Melt on the Forge.
- **All extracts can be changed while the server runs.** The change counts from the next raid. The other server settings count from the next start of server and game.
- **New: one switch for every single extract**, sorted by map, in the section "10 Map Extracts": every map has an entry that folds out. Off = this extract stays exactly as in the game, for example when a quest item lies inside an extract zone. The switches edit `allExtracts.exceptions` in `config.json`.
- The other lists (`effects`, the exceptions of quests and stacks) stay in `config.json`.
- **Only briefly tested in the game - please report problems.**

## 2.5.2 — 2026-12-26

- **Fixed: 17 Barter Item Stacks, hiding items for a quest used up the whole stack but counted only one piece.** Now one piece is taken each time and the rest stays in your inventory, so "Chumming" works with stacked gold chains. Reported by Jimmybrite on the Forge.
- **Not tested in the game yet - please report problems.**

## 2.5.1 — 2026-12-26

- **Fixed: 01 Auto Run, "+ Add key" did not record any key.** The F12 menu swallowed the key press. Start keys, double-tap keys and stop keys can be changed again, Shift, Ctrl and Alt included. Reported by Ndrxw on the Forge.
- **Not tested in the game yet - please report problems.**

## 2.5.0 — 2026-12-26

- **New: 23 Highlight Fitting Items.** Hold the mouse over a weapon, helmet or armor and every visible item that fits it lights up: attachments, magazines, plates and ammo. The delay can be changed in F12. Requested by MiLoZ on the Forge.
- **New: 24 Use Loose Loot.** Food, drinks and meds lying around get a "Use" entry in the menu next to "Take". They are used on the spot, without going through your inventory. Requested by MiLoZ on the Forge.
- **Not tested in the game yet - please report problems.**

## 2.4.0 — 2026-12-26

- **New: 21 Context Menu While Searching.** The right-click menu of items you have already found opens while the container or body is still being searched. Requested by Hidd on the Forge.
- **New: 22 Left Shoulder When Leaning.** Leaning left puts the weapon on the left shoulder, straightening up brings it back. **Off by default**, switch it on in F12. Requested by Hidd on the Forge.
- **19 Swap Items: swap targets are now blue.** While you drag an item, green again only marks what the game can combine. The blue marking can be switched off in F12. Reported by jabes on the Forge.
- **Not tested in the game yet - please report problems.**

## 2.3.2 — 2026-12-26

- **20 Top Up Magazines: loading display.** With the inventory closed, the screen now shows the magazine, a loading ring and the number of rounds. Can be switched off in F12.

## 2.3.1 — 2026-12-25

- **20 Top Up Magazines: fixed that the key only worked with the inventory open.** It now also works with the inventory closed and while you move. Closing the inventory no longer stops it. Reported by MiLoZ on the Forge.
  - Your character now lowers the weapon and has the hands busy while topping up.
  - Tap the key once to start. Tap it again, shoot, aim or switch the weapon to stop.
- Not tried in the game yet - please report problems.

## 2.3.0 — 2026-12-25

- **17 Barter Item Stacks: fixed Ctrl+click and picking up loose loot.** Both now add to a stack you already have. Before, that only worked by dragging. Reported by MiLoZ on the Forge.
- **New: 19 Swap Items.** Drag an item onto another one and the two trade places, if both fit. Only where the game would otherwise refuse the drop. Requested by MiLoZ on the Forge.
- **New: 20 Top Up Magazines.** Press `K` in a raid to fill the magazines in your rig and pockets with the best ammo you carry there. Press it again to stop. Requested by MiLoZ on the Forge.
- Not tried in the game yet - please report problems.

## 2.2.0 — 2026-12-25

- **13 Magazine Swap:** new setting **Swap by dragging onto a loaded weapon** (default: on). Drag a magazine onto a weapon that already has a magazine in it and the two are swapped - no need to pull the old one out first. The old magazine goes where the new one was lying, or to another free place if it does not fit there. With the weapon in your hands it starts a normal reload with exactly that magazine. Requested by MiLoZ on the Forge.
  - Weapon in your hands: only magazines you carry yourself, not straight out of a crate or a body.
- **New: 17 Barter Item Stacks.** Barter items stack up to 10 (server `config.json`, `barterStacks`). Not stacked: dog tags, fuel, filters, quest items and graphics cards. Found-in-raid items cannot be mixed with others. Hideout upgrades, crafts and the cultist circle count the pieces of a stack correctly. Requested by MiLoZ on the Forge.
- **New: 18 Fold Backpacks And Rigs.** Empty backpacks and rigs without armour plates fold to half the width and half the height: middle mouse button or context menu. Needs the client and the server part. Requested by MiLoZ on the Forge.
- **Before you remove the mod:** split your stacks and unfold everything.
- Not tried in the game yet - please report problems.

## 2.1.1 — 2026-12-23

- **No quest failures (server): fixed story quests that could no longer progress.** On SPT 5.0 the module also removed the fail conditions of 9 story-line steps and 5 invisible helper quests. The story uses these to reset a step, so some story missions got stuck. Story quests (`isStoryQuest`) and invisible helper quests (`notDisplayedQuest`) are now left completely untouched; normal trader quests still cannot fail. Thanks to Ndrxw for the report.
  - Takes effect after a server and game restart. No profile change is needed: the mod never wrote anything into the profile.

## 2.1.0 — 2026-12-23

- **09 Lock Doors:** new setting **Kicked doors swing away from you** (default: on). A door you kick in from the side it normally opens towards now swings away from you instead of through you. It gets its normal direction back once it is shut again. Only has an effect together with "Kicking in always succeeds". Requested on the Forge.
  - Note: the door then opens in a direction the map was not built for, so in some places it can visibly stick into a wall or a door frame.
  - Not tried in a raid yet - please report doors where it looks wrong.

## 2.0.0 — 2026-12-23

- Ported to **SPT 5.0.0** (EFT 1.3.5.1, BepInEx 6). This version does **not** run on SPT 4.1; the 4.1 releases stay available on GitHub.
- On SPT 5.0 this mod replaces the stand-alone mods it contains; they get no separate 5.0 version.
- **Dialogue Consequences:** the game has internal helper quests without a name. They were shown as a bare id (`69c07eda4e4a455718064e9b`) and are now left out. Known limit: VisitAPI 1.4 no longer offers the quest flags and variable groups this module asks for, so its preview can be incomplete for VisitAPI packs.
- Removed **10 Icebreaker Heli Without Flare** and **11 Belt Slot Fix** (4.1-only). The other modules keep their F12 section numbers.
- All in-game messages are in English now.
- All 14 modules load on SPT 5.0. Not every one of them has been tried in a raid yet, in particular sorting during a raid, Magazine Swap and Auto Run with the inventory open - please report problems.

## 1.2.0 - 2026-11-09

**New module**
- **16 Smooth Sun**: the sunlight (and with it all sun shadows) glides every frame between the game's sun updates instead of
  jumping every 1 s / 0.5 s / 0.1 s (Shadows quality Low / Medium / High). Same method the game uses itself on Ultra; idle on Ultra.
  Optional own update interval, jump threshold for time skips, diagnostics line in the log.
- Offline test: 16 modules.

**Changed (server part)**
- **All extracts**: new `exceptions` list (extract names left untouched). Default `E6` = Streets "Scav Checkpoint": BSG set it to 0 % and it sits 4 m next to the Labs transit, pulling you out before you reach the transit door.

## 1.1.0 - 2026-11-08

Three more of the author's mods moved in. Client plugin `com.kaan.qol` + server mod `KaansQoL`, both 1.1.0.

**Merged (former stand-alone mods):**
ZonenKills 1.0.0, GespraechsFolgen 1.0.0 (client + server route), KeinAufgabenFehlschlag 1.0.0 (server).

**New modules / parts**
- Module **14 Zone Kills**: a kill counts for zone quests while *you* stand in the zone, wherever the enemy is
  (vanilla only checks the zones of the victim). Kills of enemies inside the zone still count.
- Module **15 Dialogue Consequences**: under each answer in VisitAPI conversations it shows, before you pick it, which
  quests the answer completes, fails or unlocks (inline lines or a tooltip marker). Needs VisitAPI (soft dependency).
  Reads quest data through the server route `/gespraechsfolgen/quests`, which is now part of `KaansQoL.Server.dll`
  (the URL is unchanged).
- Server part **No quest failures** (`noQuestFailures` in `config.json`): quests no longer fail through play (kills,
  death, reputation, wrong place, time limits); accepted daily/weekly quests survive the reset with their progress.
  Story branches (quest-vs-quest "either/or" and dialogue-choice variables) are kept on purpose - Dialogue
  Consequences shows what they do. Optional: lift the one-raid rule, remove wait times, per-quest exceptions.

**Migration / safety**
- `Zone Kills` and `Dialogue Consequences` take over the settings of the old `com.kaan.zonenkills.cfg` /
  `com.kaan.gespraechsfolgen.cfg` on the first start; they stay off while the old DLL is still installed.
- The server config section `noQuestFailures` is filled from the old `user/mods/KeinAufgabenFehlschlag/config.json`
  (or `kein-aufgaben-fehlschlag.json` copied into the KaansQoL folder). An existing 1.0.x `config.json` gets the new
  section added once; its other values stay.
- If the old server mod `KeinAufgabenFehlschlag` is still installed, the quest rebuild stays off (log warning); if the
  old `GespraechsFolgen` server mod is still installed, the new route passes through and the old one answers.
- Tests: new `tests/GespraechsFolgenTest` (offline check of the dialogue/quest calculation on the real "Blue Fire" case);
  `ServerConfigTest` and `OfflineTest` extended (migration, duplicate guard, new config section).

## 1.0.1 - 2026-11-07

**Fixed**
- **03 Sort Button**, sorting during a raid: the raid inventory controller had no operation for the sort result
  (`operationResult is of unexpected type ApplySortItemsPositionResult` in `errors.log`). Without other mods nothing
  was sorted and the button stayed busy; with UIFixes "Stack before sort" the items were moved but no events were
  raised, so the open grid kept its old picture and the moved items showed up hatched ("not searched") after
  reopening. In raid the sort now runs as the same `ApplyInventoryChangesOperation` the stash uses, so the open view
  refreshes at once and the items stay known. Only for the player's own containers; the stash path is unchanged.
- **03 Sort Button**: no more "SetUnlockStatus skipped" warning when the button is created (the stash template has
  no canvas group; nothing was broken).

## 1.0.0 - 2026-11-07

First combined release. Client plugin `com.kaan.qol` + server mod `KaansQoL`.

**Merged (former stand-alone mods, each now a module with its own F12 section and an Enabled switch):**
AutoLaufen 1.2.0, Blickrichtung 1.0.0, Sortierknopf 1.0.1, AllesAnnehmen 1.2.0, BehaelterOhneGewicht 1.0.0,
Windstille 1.0.0, KeinSchmerzmittelFilter 1.0.0, KartentuerHacken 1.0.0, TuerAbschliessen 1.1.1,
HeliOhneFackel 1.0.0, GuertelFix 1.0.0, PfeilSpitze 1.0.0; server: BalsamDauer 1.0.0, AlleAusgaenge 1.0.0.

**New**
- Module **13 Magazine Swap**: on reload the ejected magazine goes to the place the new magazine came from
  (same container, position, rotation) if it fits; options "Empty magazines to backpack" and
  "Never put magazines in pockets" (both off by default).
- One shared F12 layout: sections `01` ... `13`, "Enabled" first, English labels and tooltips.
- Settings migration: the values of the old `BepInEx/config/<old GUID>.cfg` files are copied on the first start
  (`Migrated N settings from <mod>` in the log); old files are never changed or deleted.
- Server settings in `user/mods/KaansQoL/config.json`; migrated from the old `balsam.json` / `ausgaenge.json`.
- Duplicate guard: a module stays off (with a log warning) while the old stand-alone DLL is still installed.
- Each module patches with its own Harmony instance, so a module can be switched on/off at runtime
  (Heli Without Flare applies at the next raid; locking doors off mid-raid leaves locked doors locked).
- Optional partners (DynamicMaps, Trenchfoot-BeltSlot, Manimal's Icebreaker) are soft dependencies: a module whose
  partner is missing stays off instead of stopping the whole plugin.

**Changed**
- Setting names are English (old German names are migrated automatically); `Start key mode` values are now
  `Toggle` / `Hold`. Default texts: button "ACCEPT ALL", menu entries "Hack", "Lock", "Unlock"; the auto-run hint reads "Auto run".
- Build copies into the game only with `-p:Installieren=true`.
