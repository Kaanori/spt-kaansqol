// ---------------------------------------------------------------
//  Magazine swap (Magazine Swap)  -  NEW in Kaan's QoL 1.0.0
//
//  On a normal reload (R), the ejected old magazine goes
//  out of the box into the smallest free grid of vest or pockets -
//  so mostly into a 1x1 pocket, no matter where the new one came from. This
//  module instead puts it exactly where the NEW magazine
//  came from: same grid, same position, same rotation.
//
//  WHERE THE LEVER IS (looked up in the Assembly-CSharp of SPT 4.1.6):
//    InputTranslator.ReloadExternalMagazine(weapon, quickReload)
//      finds the new magazine and calculates a target slot for the
//      old one (GetPrioritizedGridsForUnloadedObject: vest, then
//      pockets, smallest grid first). Both go to
//      FirearmController.ReloadMag(neu, itemAddress) ->
//      Operation.ReloadMag -> ReloadExternalMagResult.Run(...).
//    Run() carries out the inventory change: old magazine from the
//      weapon into the target slot (Move), new magazine from its compartment into
//      the weapon (Move). First the old one has to get out, otherwise the
//      magazine well is occupied - and the new one's slot is meanwhile
//      still taken. That is why the target slot "where the new one came from" does not
//      work with Run() alone.
//
//  WHAT HAPPENS HERE: a prefix on Run() replaces the procedure ONLY in this one
//  case with what the game does anyway when you drag a magazine
//  onto a weapon with the mouse: ItemManipulator.Swap - both
//  items are removed at the same time and put in each other's
//  place. The result is wrapped into two MoveResult and put into
//  a normal ReloadExternalMagResult, so that animation,
//  round in the chamber, ergonomics etc. carry on unchanged.
//  Two small postfixes only make sure that the events for the
//  UI (RaiseEvents) and a rollback (RollBack) run in the
//  order that Swap itself uses: first both out, then
//  both in.
//
//  WHEN NOTHING HAPPENS (then the game runs as usual):
//    - Quick reload (double R): the old magazine deliberately drops
//      to the ground.
//    - The new magazine is not in a grid (e.g. in a compartment).
//    - The old magazine does not fit there (different shape/rotation).
//    - One of the two is pinned with the pin icon.
//    - Bots and other players (only your own player is touched).
//    - Any error in the module: it rolls back and lets the game take over.
//
//  OPTIONS (both off):
//    Empty magazines into the backpack  - an EMPTY old magazine goes
//      into the backpack first (takes priority over the swap).
//    Never magazines into the pockets   - neither the swap nor the
//      game's choice put a magazine into the pockets; if there is no room
//      anywhere else, the game behaviour (pockets) applies, so that
//      the magazine does not end up on the ground.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using HarmonyLib;

namespace KaansQoL.MagazineSwap
{
	internal sealed class MagazineSwapModule : QolModule
	{
		public override string Id => "MagazineSwap";

		public override string Section => "13 Magazine Swap";

		public override string Beschreibung =>
			"On reload, the ejected (old) magazine goes into exactly the grid slot the new magazine was taken from "
			+ "(same container, same position and rotation) if it fits. Otherwise the game behaves as usual. "
			+ "Quick reload (double R) is not changed.";

		// New module: no old mod, no old cfg.

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;
			Modul.LeereInRucksack = Cfg.Bind(cfg, s, "Empty magazines to backpack", false,
				"On: if the ejected magazine is empty it goes into the backpack first (if there is room), "
				+ "before the swap rule is tried.");
			Modul.NieInTaschen = Cfg.Bind(cfg, s, "Never put magazines in pockets", false,
				"On: the ejected magazine is never put into the pockets (neither by the swap nor by the game's own choice). "
				+ "The game's own choice then uses the vest first, then the backpack. "
				+ "If there is no other room at all, it still ends up in the pockets rather than on the ground.");
			Modul.ZiehenTauscht = Cfg.Bind(cfg, s, "Swap by dragging onto a loaded weapon", true,
				"On: drag a magazine onto a weapon that already has a magazine in it and the two are swapped - "
				+ "the old magazine goes where the new one was lying (or to another free place if it does not fit there). "
				+ "Works in the stash and in raid; with the weapon in your hands it starts a normal reload with that magazine. "
				+ "Off: the game refuses the drop as usual.");
			Modul.Protokoll = Cfg.Bind(cfg, s, "Write log", false,
				"Writes where each ejected magazine went (swap, backpack, vanilla) to the BepInEx console.");
		}

		public override void Apply()
		{
			Aktivieren(new LadenPatch());
			Aktivieren(new EreignissePatch());
			Aktivieren(new ZurueckrollenPatch());
			Aktivieren(new ZiehenPatch());
			Aktivieren(new AblegenRasterPatch());
			Aktivieren(new AblegenFachPatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> LeereInRucksack;

		internal static ConfigEntry<bool> NieInTaschen;

		internal static ConfigEntry<bool> ZiehenTauscht;

		internal static ConfigEntry<bool> Protokoll;

		// Results that WE have built (swap). Only for them do the
		// adjusted event/rollback orders apply.
		// A list instead of ConditionalWeakTable: under IL2CPP a
		// weak table is tied to the C# wrapper object, not the game object. An entry
		// is only needed while the reload operation is running.
		private const int MerkGrenze = 64;

		private static readonly List<Player.FirearmController.ReloadExternalMagResult> _getauscht =
			new List<Player.FirearmController.ReloadExternalMagResult>();

		internal static void MerkeTausch(Player.FirearmController.ReloadExternalMagResult r)
		{
			if (_getauscht.Count >= MerkGrenze)
			{
				_getauscht.RemoveAt(0);
			}
			_getauscht.Add(r);
		}

		internal static bool IstTausch(Player.FirearmController.ReloadExternalMagResult r)
		{
			return _getauscht.Contains(r);
		}

		internal static void Melde(string text)
		{
			if (Protokoll != null && Protokoll.Value)
			{
				Log.LogInfo("Magazine Swap: " + text);
			}
		}
	}

	/// <summary>Helpers for finding target slots.</summary>
	internal static class Plaetze
	{
		internal static bool IstEigenerSpieler(InventoryController steuerung)
		{
			if (!Singleton<GameWorld>.Instantiated)
			{
				return false;
			}
			Player spieler = Singleton<GameWorld>.Instance?.MainPlayer;
			return spieler != null && spieler.InventoryController == steuerung;
		}

		private static Grid[] Raster(Item behaelter)
		{
			CompoundItem c = behaelter as CompoundItem;
			return c == null || c.Grids == null ? new Grid[0] : (Grid[])c.Grids;
		}

		/// <summary>First slot in the backpack that takes the magazine.</summary>
		internal static GridItemAddress InRucksack(InventoryEquipment ausruestung, Item magazin)
		{
			Item rucksack = ausruestung.GetSlot(EquipmentSlot.Backpack).ContainedItem;
			foreach (Grid g in Raster(rucksack))
			{
				GridItemAddress a = g.FindLocationForItem(magazin);
				if (a != null)
				{
					return a;
				}
			}
			return null;
		}

		/// <summary>First slot in any container item (vest, pockets, ...) that takes the magazine.</summary>
		internal static GridItemAddress InBehaelter(Item behaelter, Item magazin)
		{
			foreach (Grid g in Raster(behaelter))
			{
				GridItemAddress a = g.FindLocationForItem(magazin);
				if (a != null)
				{
					return a;
				}
			}
			return null;
		}

		/// <summary>
		/// Like the game's choice (smallest grid with room first), but only vest, then
		/// backpack - never the pockets.
		/// </summary>
		internal static GridItemAddress OhneTaschen(InventoryEquipment ausruestung, Item magazin)
		{
			Item weste = ausruestung.GetSlot(EquipmentSlot.TacticalVest).ContainedItem;
			GridItemAddress ziel = Raster(weste)
				.Select(g => g.FindLocationForItem(magazin))
				.Where(a => a != null)
				.OrderBy(a => a.Grid.GridWidth * a.Grid.GridHeight)
				.FirstOrDefault();
			return ziel ?? InRucksack(ausruestung, magazin);
		}

		internal static bool InTaschen(ItemAddress adresse)
		{
			GridItemAddress g = adresse as GridItemAddress;
			return g != null && g.Grid.ParentItem is Pockets;
		}
	}

	internal class LadenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Player.FirearmController.ReloadExternalMagResult), nameof(Player.FirearmController.ReloadExternalMagResult.Run));
		}

		[PatchPrefix]
		private static bool Vorher(ItemController itemController, Weapon weapon, Magazine nextMagazine,
			bool quickReload, bool isKnownMalfunction, ref ItemAddress vestTargetAddress,
			ref Option<Player.FirearmController.ReloadExternalMagResult> __result)
		{
			try
			{
				// Quick reload: the old magazine deliberately drops to the ground.
				if (!Modul.An.Value || quickReload || weapon == null || nextMagazine == null)
				{
					return true;
				}
				InventoryController steuerung = itemController as InventoryController;
				if (steuerung == null || !Plaetze.IstEigenerSpieler(steuerung))
				{
					return true;
				}
				Magazine alt = weapon.GetCurrentMagazine();
				if (alt == null)
				{
					return true;
				}
				InventoryEquipment ausruestung = steuerung.Inventory.Equipment;

				// 1) Empty magazine into the backpack first (the game then puts it there).
				if (Modul.LeereInRucksack.Value && alt.Count == 0)
				{
					GridItemAddress rucksack = Plaetze.InRucksack(ausruestung, alt);
					if (rucksack != null)
					{
						vestTargetAddress = rucksack;
						Modul.Melde("empty magazine -> backpack " + rucksack);
						return true;
					}
				}

				// 2) Swap: old magazine into the new one's slot.
				// 5.0-CHECK: __result is a struct of the game (Option<T>) that is returned here from the
				// prefix; only a reload in game shows whether it arrives intact.
				if (Tausch.Versuchen(itemController, weapon, alt, nextMagazine, isKnownMalfunction, ref __result))
				{
					return false;
				}

				// 3) Game's choice, but without pockets.
				if (Modul.NieInTaschen.Value && Plaetze.InTaschen(vestTargetAddress))
				{
					GridItemAddress anders = Plaetze.OhneTaschen(ausruestung, alt);
					if (anders != null)
					{
						vestTargetAddress = anders;
						Modul.Melde("not into pockets -> " + anders);
					}
				}
				return true;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Magazine Swap: " + ex);
				return true;
			}
		}
	}

	internal static class Tausch
	{
		/// <summary>
		/// Replaces ReloadExternalMagResult.Run for the swap case. Returns true if the result
		/// (success OR error) is set; false = the game should run completely normally.
		/// Until true is set, the inventory stays unchanged (otherwise it is rolled back).
		/// </summary>
		internal static bool Versuchen(ItemController steuerung, Weapon weapon, Magazine alt, Magazine neu,
			bool isKnownMalfunction, ref Option<Player.FirearmController.ReloadExternalMagResult> ergebnis)
		{
			// Slot of the new magazine: must be a grid slot.
			GridItemAddress platz = neu.Parent as GridItemAddress;
			if (platz == null)
			{
				return false;
			}
			if (Modul.NieInTaschen.Value && Plaetze.InTaschen(platz))
			{
				return false;
			}
			// The game handles pinned items specially on a normal move.
			if (neu.PinLockState != EItemPinLockState.Free || alt.PinLockState != EItemPinLockState.Free)
			{
				return false;
			}
			Slot fach = weapon.GetMagazineSlot();
			if (fach == null || alt.Parent == null)
			{
				return false;
			}
			ItemAddress fachAdresse = fach.CreateItemAddress();

			// Trial without consequences: does the old magazine fit into the new one's slot?
			OperationResult<SwapResult> probe = ItemManipulator.Swap(alt, platz, neu, fachAdresse, steuerung, simulate: true);
			if (probe.Failed)
			{
				Modul.Melde("no swap (" + probe.Error + ") - vanilla");
				return false;
			}

			// As in the game: remember chamber, state.
			Slot kammer = weapon.HasChambers ? weapon.Chambers[0] : null;
			Ammo patrone = kammer?.ContainedItem as Ammo;

			OperationResult<SwapResult> tausch = ItemManipulator.Swap(alt, platz, neu, fachAdresse, steuerung);
			if (tausch.Failed)
			{
				return false;
			}
			SwapResult sw = tausch.Value;
			var loesenAlt = new Il2CppSystem.Collections.Generic.List<UnbindResult>();
			var loesenNeu = new Il2CppSystem.Collections.Generic.List<UnbindResult>();
			// Under IL2CPP OperationResult is a class: default() would be null.
			// So remember the values ourselves (null = nothing happened).
			RemoveResult ausKammer = null;
			IItemOperationResult nachladen = null;

			void ZurueckRollen()
			{
				nachladen?.RollBack();
				foreach (UnbindResult u in loesenNeu) u.RollBack();
				foreach (UnbindResult u in loesenAlt) u.RollBack();
				sw.RollBack();
				ausKammer?.RollBack();
			}

			try
			{
				// Cartridge from the chamber (as in the game when the bolt has to be opened).
				Weapon.EMalfunctionState zustand = weapon.MalfState.State;
				if (zustand == Weapon.EMalfunctionState.Misfire)
				{
					weapon.MalfState.ChangeStateSilent(Weapon.EMalfunctionState.None);
				}
				OperationResult<RemoveResult> entnahme = null;
				if (patrone != null && weapon.MustBoltBeOpennedForExternalReload)
				{
					entnahme = ItemManipulator.Remove(patrone, steuerung);
				}
				weapon.MalfState.ChangeStateSilent(zustand);
				if (entnahme != null)
				{
					if (entnahme.Failed)
					{
						sw.RollBack();
						ergebnis = entnahme.Error;
						return true;
					}
					ausKammer = entnahme.Value;
				}

				// Release quick bar bindings, as ItemManipulator.Move would for both.
				ItemManipulator.TryUnbindItems(steuerung, alt, ref loesenAlt, simulate: false);
				ItemManipulator.TryUnbindItems(steuerung, neu, ref loesenNeu, simulate: false);

				MoveResult altBewegt = new MoveResult(sw.Item, sw._from, sw.To, steuerung,
					sw._destroyResult1, sw._removeResult1, sw._addResult1, null, loesenAlt, null);
				MoveResult neuBewegt = new MoveResult(sw.Item2, sw._from2, sw.To2, steuerung,
					sw._destroyResult2, sw._removeResult2, sw._addResult2, null, loesenNeu, null);

				// From here on like ReloadExternalMagResult.Run.
				bool passt = neu.IsAmmoCompatible(weapon.Chambers);
				if ((kammer != null && kammer.ContainedItem == null && neu.Count > 0) & passt)
				{
					bool darf = weapon.MalfState.State == Weapon.EMalfunctionState.None
						|| ((weapon.MalfState.State == Weapon.EMalfunctionState.Misfire) & isKnownMalfunction);
					Weapon.EMalfunctionState zustand2 = weapon.MalfState.State;
					if (darf && weapon.MalfState.State != Weapon.EMalfunctionState.None)
					{
						weapon.MalfState.ChangeStateSilent(Weapon.EMalfunctionState.None);
					}
					if (darf)
					{
						OperationResult<IItemOperationResult> gezogen = neu.Cartridges.PopTo(steuerung, kammer.CreateItemAddress());
						if (zustand2 != Weapon.EMalfunctionState.None)
						{
							weapon.MalfState.ChangeStateSilent(zustand2);
						}
						if (gezogen.Failed)
						{
							Error fehler = gezogen.Error;
							foreach (UnbindResult u in loesenNeu) u.RollBack();
							foreach (UnbindResult u in loesenAlt) u.RollBack();
							sw.RollBack();
							ausKammer?.RollBack();
							ergebnis = fehler;
							return true;
						}
						nachladen = gezogen.Value;
					}
				}

				Player.FirearmController.ReloadExternalMagResult r = new Player.FirearmController.ReloadExternalMagResult(
					steuerung, ausKammer, null, altBewegt, neuBewegt, nachladen, weapon, passt, false, isKnownMalfunction);
				Modul.MerkeTausch(r);
				ergebnis = r;
				Modul.Melde("swapped: old magazine -> " + sw.To);
				return true;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Magazine Swap: swap failed, rolling back the inventory - " + ex);
				try
				{
					ZurueckRollen();
				}
				catch (Exception ex2)
				{
					Modul.Log.LogError("Magazine Swap: rollback failed - " + ex2);
				}
				return false;
			}
		}
	}

	/// <summary>
	/// Events for the UI in Swap order: first both removals, then both placements.
	/// (In the original the old magazine's placement would come BEFORE the new one's removal - at the same slot.)
	/// </summary>
	internal class EreignissePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Player.FirearmController.ReloadExternalMagResult), nameof(Player.FirearmController.ReloadExternalMagResult.RaiseEvents));
		}

		[PatchPrefix]
		private static bool Vorher(Player.FirearmController.ReloadExternalMagResult __instance,
			ItemController controller, CommandStatus status)
		{
			if (!Modul.IstTausch(__instance))
			{
				return true;
			}
			__instance.Weapon.Parent.RaiseRemoveEvent(__instance.Weapon,
				(status != CommandStatus.Begin) ? CommandStatus.Failed : CommandStatus.Begin, controller);
			__instance.RemoveFromChamberResult?.RaiseEvents(controller, status);
			MoveResult alt = __instance.MoveOldMagResult;
			MoveResult neu = __instance.InsertNextMagResult;
			Entnahme(alt, controller, status);
			Entnahme(neu, controller, status);
			alt._addResult.RaiseEvents(controller, status);
			neu._addResult.RaiseEvents(controller, status);
			__instance.PopNewAmmoResult?.RaiseEvents(controller, status);
			return false;
		}

		// MoveResult.RaiseEvents without the last step (placement).
		private static void Entnahme(MoveResult m, IItemOwner controller, CommandStatus status)
		{
			if (m._setPinLockResults != null)
			{
				foreach (SetPinLockResult r in m._setPinLockResults) r.RaiseEvents(controller, status);
			}
			if (m._setTagResults != null)
			{
				foreach (SetTagResult r in m._setTagResults) r.RaiseEvents(controller, status);
			}
			if (m._unbindResults != null)
			{
				foreach (UnbindResult r in m._unbindResults) r.RaiseEvents(controller, status);
			}
			m._destroyResult.RaiseEvents(controller, status);
			m._removeResult.RaiseEvents(controller, status);
		}
	}

	/// <summary>Roll back in Swap order: first undo both placements, then restore both removals.</summary>
	internal class ZurueckrollenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Player.FirearmController.ReloadExternalMagResult), nameof(Player.FirearmController.ReloadExternalMagResult.RollBack));
		}

		[PatchPrefix]
		private static bool Vorher(Player.FirearmController.ReloadExternalMagResult __instance)
		{
			if (!Modul.IstTausch(__instance))
			{
				return true;
			}
			MoveResult alt = __instance.MoveOldMagResult;
			MoveResult neu = __instance.InsertNextMagResult;
			__instance.PopNewAmmoResult?.RollBack();
			neu._addResult.RollBack();
			alt._addResult.RollBack();
			neu._removeResult.RollBack();
			alt._removeResult.RollBack();
			if (neu._unbindResults != null) foreach (UnbindResult u in neu._unbindResults) u.RollBack();
			if (alt._unbindResults != null) foreach (UnbindResult u in alt._unbindResults) u.RollBack();
			neu._destroyResult.RollBack();
			alt._destroyResult.RollBack();
			__instance.RemoveFromChamberResult?.RollBack();
			return false;
		}
	}
}
