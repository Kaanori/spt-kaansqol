// ---------------------------------------------------------------
//  Magazine swap by drag and drop  -  NEW in Kaan's QoL 2.2.0
//  (requested by MiLoZ on the Forge)
//
//  Vanilla: dragging a magazine onto a weapon that already has a
//  magazine in it is refused ("slot is occupied"). You first have to
//  pull the old magazine out and put it somewhere.
//
//  With this patch the drop is turned into a swap: the new magazine
//  goes into the weapon and the old one goes where the new one was
//  lying. If it does not fit there, a free place is searched.
//
//  WHERE THE LEVER IS: every drop onto a weapon - onto the weapon
//  icon in a grid as well as onto the weapon in an equipment slot -
//  ends in ItemController.ExecutePossibleAction -> Weapon.Apply.
//  For a magazine, Apply tries ItemManipulator.Move into the magazine
//  slot and fails because the slot is taken. The postfix below
//  replaces that failure by the result of ItemManipulator.Swap, the
//  same operation the game itself uses for "Reload" in the context
//  menu (ItemUiContext.ReloadWeapon). The game then shows the swap
//  highlight colour and runs the swap as a normal transaction.
//
//  WEAPON IN YOUR HANDS: there the plain swap would only play "pull
//  the magazine out" (FirearmController.Idling.Execute looks at the
//  first item only), so weapon model and inventory would not match.
//  For this case the drop starts a real reload with exactly this
//  magazine - FirearmController.ReloadMag, the same call as the R
//  key. The hook sits on AcceptItem of the two drop targets because
//  ItemController.RunNetworkTransaction is inlined into GridView.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace KaansQoL.MagazineSwap
{
	internal class ZiehenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Weapon), nameof(Weapon.Apply),
				new[] { typeof(ItemController), typeof(Item), typeof(int), typeof(bool) });
		}

		[PatchPostfix]
		private static void Nachher(Weapon __instance, ItemController itemController, Item item, bool simulate,
			ref OperationResult __result)
		{
			try
			{
				if (!Modul.An.Value || !Modul.ZiehenTauscht.Value || __instance == null || itemController == null)
				{
					return;
				}
				// The game found something to do on its own (e.g. empty magazine well): leave it.
				if (__result != null && __result.Succeeded && __result.Value != null)
				{
					return;
				}
				Magazine neu = item?.TryCast<Magazine>();
				if (neu == null)
				{
					return;
				}
				// "Player is busy" comes back as a plain text error: respect it.
				if (__result != null && __result.Error != null && __result.Error.TryCast<StringError>() != null)
				{
					return;
				}
				if (HandTausch.InDerHand(__instance) && (!simulate || !HandTausch.Bereit(__instance, itemController, neu)))
				{
					return;
				}
				OperationResult<SwapResult> tausch = Planen(__instance, itemController, neu, simulate, out ItemAddress ziel);
				if (tausch == null)
				{
					return;
				}
				__result = tausch;
				if (!simulate)
				{
					Modul.Melde("drag swap: old magazine -> " + ziel);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Magazine Swap (drag): " + ex);
			}
		}

		/// <summary>The swap that would happen, or null if none is possible.</summary>
		internal static OperationResult<SwapResult> Planen(Weapon waffe, ItemController steuerung, Magazine neu,
			bool simulate, out ItemAddress ziel)
		{
			ziel = null;
			Slot fach = waffe.GetMagazineSlot();
			Magazine alt = fach?.ContainedItem?.TryCast<Magazine>();
			if (alt == null || alt.Pointer == neu.Pointer || neu.Parent == null || !fach.CanReplace(neu))
			{
				return null;
			}
			if (!steuerung.Examined(neu) || !steuerung.Examined(alt) || !steuerung.Examined(waffe))
			{
				return null;
			}
			// Pinned magazines stay where the player pinned them.
			if (neu.PinLockState != EItemPinLockState.Free || alt.PinLockState != EItemPinLockState.Free)
			{
				return null;
			}
			ItemAddress fachAdresse = fach.CreateItemAddress();
			foreach (ItemAddress platz in Ziele(waffe, steuerung, alt, neu))
			{
				OperationResult<SwapResult> tausch = ItemManipulator.Swap(alt, platz, neu, fachAdresse, steuerung, simulate);
				if (tausch != null && tausch.Succeeded)
				{
					ziel = platz;
					return tausch;
				}
			}
			return null;
		}

		/// <summary>Places for the old magazine, best first. Each one is only tried, nothing is moved here.</summary>
		private static IEnumerable<ItemAddress> Ziele(Weapon waffe, ItemController steuerung, Magazine alt, Magazine neu)
		{
			InventoryController eigene = steuerung.TryCast<InventoryController>();
			InventoryEquipment ausruestung = eigene != null && Plaetze.IstEigenerSpieler(eigene) ? eigene.Inventory?.Equipment : null;
			GridItemAddress platz = neu.Parent.TryCast<GridItemAddress>();
			bool taschenTabu = Modul.NieInTaschen.Value && ausruestung != null;

			// Option "Empty magazines to backpack" also applies here.
			if (ausruestung != null && Modul.LeereInRucksack.Value && alt.Count == 0)
			{
				GridItemAddress rucksack = Plaetze.InRucksack(ausruestung, alt);
				if (rucksack != null)
				{
					yield return rucksack;
				}
			}
			if (platz != null && !(taschenTabu && Plaetze.InTaschen(platz)))
			{
				// 1) Exactly where the new magazine was lying.
				yield return platz;
				// 2) Somewhere else in the same grid.
				GridItemAddress daneben = platz.Grid.FindLocationForItem(alt);
				if (daneben != null)
				{
					yield return daneben;
				}
			}
			if (ausruestung != null)
			{
				// 3) Vest, then backpack; pockets last (unless the option forbids them).
				GridItemAddress getragen = Plaetze.OhneTaschen(ausruestung, alt);
				if (getragen != null)
				{
					yield return getragen;
				}
				if (!taschenTabu)
				{
					GridItemAddress tasche = Plaetze.InBehaelter(ausruestung.GetSlot(EquipmentSlot.Pockets).ContainedItem, alt);
					if (tasche != null)
					{
						yield return tasche;
					}
				}
			}
			// 4) The grid the weapon itself is lying in (stash, a case, a backpack).
			GridItemAddress waffenPlatz = waffe.Parent?.TryCast<GridItemAddress>();
			if (waffenPlatz != null)
			{
				GridItemAddress beiWaffe = waffenPlatz.Grid.FindLocationForItem(alt);
				if (beiWaffe != null)
				{
					yield return beiWaffe;
				}
			}
		}
	}

	/// <summary>Drop onto the weapon in the player's own hands: a real reload instead of an inventory swap.</summary>
	internal static class HandTausch
	{
		private static Player.FirearmController Haende()
		{
			if (!Singleton<GameWorld>.Instantiated)
			{
				return null;
			}
			Player spieler = Singleton<GameWorld>.Instance?.MainPlayer;
			return spieler == null ? null : spieler.HandsController?.TryCast<Player.FirearmController>();
		}

		internal static bool InDerHand(Weapon waffe)
		{
			Item gehalten = Haende()?.Item;
			return gehalten != null && waffe != null && gehalten.Pointer == waffe.Pointer;
		}

		/// <summary>Same conditions as the game's own reload with a chosen magazine (GamePlayerOwner.SwitchMagazine).</summary>
		internal static bool Bereit(Weapon waffe, ItemController steuerung, Magazine neu)
		{
			Player.FirearmController haende = Haende();
			if (haende == null || haende.Blindfire || !haende.CanStartReload())
			{
				return false;
			}
			if (waffe.ReloadMode != Weapon.EReloadMode.ExternalMagazine
				&& waffe.ReloadMode != Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport)
			{
				return false;
			}
			if (waffe.MalfState.State == Weapon.EMalfunctionState.Feed)
			{
				return false;
			}
			// Only magazines you carry yourself, not straight out of a crate or a body.
			InventoryController eigene = steuerung.TryCast<InventoryController>();
			return eigene != null && Plaetze.IstEigenerSpieler(eigene)
				&& neu.Owner != null && neu.Owner.ID == eigene.ID;
		}

		/// <summary>True if the reload was started; the game must then not handle the drop itself.</summary>
		internal static bool Nachladen(DragItemContext gezogen, Item ziel, ItemController steuerung)
		{
			if (!Modul.An.Value || !Modul.ZiehenTauscht.Value || steuerung == null)
			{
				return false;
			}
			Magazine neu = gezogen?.Item?.TryCast<Magazine>();
			Weapon waffe = ziel?.TryCast<Weapon>();
			if (neu == null || waffe == null || waffe.GetCurrentMagazine() == null || !InDerHand(waffe)
				|| !Bereit(waffe, steuerung, neu))
			{
				return false;
			}
			if (ZiehenPatch.Planen(waffe, steuerung, neu, true, out ItemAddress platz) == null)
			{
				return false;
			}
			gezogen.DragCancelled();
			Haende().ReloadMag(neu, platz, null);
			Modul.Melde("drag onto the weapon in hands: reload, old magazine -> " + platz);
			return true;
		}
	}

	internal class AblegenRasterPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(GridView), nameof(GridView.AcceptItem));
		}

		[PatchPrefix]
		private static bool Vorher(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext,
			ref Il2CppSystem.Threading.Tasks.Task __result)
		{
			try
			{
				if (targetItemContext == null || !HandTausch.Nachladen(itemContext, targetItemContext.Item, __instance._itemController))
				{
					return true;
				}
				__result = Il2CppSystem.Threading.Tasks.Task.CompletedTask;
				return false;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Magazine Swap (drop on grid): " + ex);
				return true;
			}
		}
	}

	internal class AblegenFachPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(SlotView), nameof(SlotView.AcceptItem));
		}

		[PatchPrefix]
		private static bool Vorher(SlotView __instance, DragItemContext itemContext,
			ref Il2CppSystem.Threading.Tasks.Task __result)
		{
			try
			{
				if (!HandTausch.Nachladen(itemContext, __instance.Slot?.ContainedItem, __instance.ItemController))
				{
					return true;
				}
				__result = Il2CppSystem.Threading.Tasks.Task.CompletedTask;
				return false;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Magazine Swap (drop on slot): " + ex);
				return true;
			}
		}
	}
}
