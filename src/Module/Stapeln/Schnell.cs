// ---------------------------------------------------------------
//  Barter item stacks: Ctrl+click and picking up  -  NEW in 2.3.0
//  (reported by MiLoZ on the Forge)
//
//  Ctrl+click and "Take" on loose loot both end in
//  ItemManipulator.QuickFindAppropriatePlace. Before it looks for a
//  free place, the game looks for a stack to add to - but only for
//  money and ammo (class StackableItem, TryFindMergeableItem). So
//  barter items always went to a free place, although dragging them
//  onto a stack by hand worked.
//
//  The prefix does the same search for stackable barter items, in
//  the same containers and order, and uses the game's own
//  TransferOrMerge. If there is no stack with room, the game carries
//  on as usual.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Reflection;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using Il2CppListe = Il2CppSystem.Collections.Generic;

namespace KaansQoL.Stapeln
{
	internal class SchnellPatch : ModulePatch
	{
		private static readonly EquipmentSlot[] Getragen =
		{
			EquipmentSlot.TacticalVest, EquipmentSlot.Pockets, EquipmentSlot.Backpack, EquipmentSlot.SecuredContainer
		};

		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.QuickFindAppropriatePlace));
		}

		[PatchPrefix]
		private static bool Vorher(Item item, ItemController controller, Il2CppListe.IEnumerable<CompoundItem> targets,
			ItemManipulator.EMoveItemOrder order, bool simulate, ref OperationResult<IItemOperationResult> __result)
		{
			try
			{
				if (item == null || targets == null || (order & ItemManipulator.EMoveItemOrder.TryMerge) == 0
					|| item.TryCast<BarterItem>() == null || item.StackMaxSize < 2 || item.QuestItem
					|| item.PinLockState == EItemPinLockState.Locked || item.CurrentAddress == null)
				{
					return true;
				}
				// Bots use the same function: leave them alone.
				InventoryController eigene = controller?.TryCast<InventoryController>();
				if (eigene == null || (InGameStatus.InRaid && !MagazineSwap.Plaetze.IstEigenerSpieler(eigene)))
				{
					return true;
				}
				Item ziel = Suchen(item, targets);
				if (ziel == null)
				{
					return true;
				}
				OperationResult<ITransferOrMergeResult> r = ItemManipulator.TransferOrMerge(item, ziel, controller, simulate);
				if (r == null || !r.Succeeded || r.Value == null)
				{
					return true;
				}
				__result = new OperationResult<IItemOperationResult>(r.Value.Cast<IItemOperationResult>());
				return false;
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (quick move): " + ex);
				return true;
			}
		}

		/// <summary>A stack that takes the whole item; otherwise the first one with any room.</summary>
		private static Item Suchen(Item item, Il2CppListe.IEnumerable<CompoundItem> ziele)
		{
			Item teilweise = null;
			IContainer eigener = item.CurrentAddress.Container;
			foreach (Grid raster in RasterVon(ziele))
			{
				// Ctrl+click means "to the other side", not "tidy up right here".
				if (raster == null || (eigener != null && eigener.Pointer == raster.Pointer))
				{
					continue;
				}
				foreach (Item x in Aufzaehlen(raster.Items))
				{
					if (x == null || x.Pointer == item.Pointer || x.TemplateId != item.TemplateId
						|| x.SpawnedInSession != item.SpawnedInSession || x.PinLockState == EItemPinLockState.Locked)
					{
						continue;
					}
					int frei = x.StackMaxSize - x.StackObjectsCount;
					if (frei >= item.StackObjectsCount)
					{
						return x;
					}
					if (frei > 0 && teilweise == null)
					{
						teilweise = x;
					}
				}
			}
			return teilweise;
		}

		private static IEnumerable<Grid> RasterVon(Il2CppListe.IEnumerable<CompoundItem> ziele)
		{
			foreach (CompoundItem ziel in Aufzaehlen(ziele))
			{
				InventoryEquipment ausruestung = ziel?.TryCast<InventoryEquipment>();
				if (ausruestung == null)
				{
					if (ziel?.Grids != null)
					{
						foreach (Grid g in ziel.Grids)
						{
							yield return g;
						}
					}
					continue;
				}
				foreach (EquipmentSlot fach in Getragen)
				{
					CompoundItem behaelter = ausruestung.GetSlot(fach)?.ContainedItem?.TryCast<CompoundItem>();
					if (behaelter?.Grids == null)
					{
						continue;
					}
					foreach (Grid g in behaelter.Grids)
					{
						yield return g;
					}
				}
			}
		}

		private static List<T> Aufzaehlen<T>(Il2CppListe.IEnumerable<T> quelle)
		{
			List<T> liste = new List<T>();
			Sammeln(quelle, liste);
			return liste;
		}

		/// <summary>Copies a game enumeration into a normal list (foreach does not work on it).</summary>
		internal static void Sammeln<T>(Il2CppListe.IEnumerable<T> quelle, List<T> liste)
		{
			if (quelle == null)
			{
				return;
			}
			Il2CppListe.IEnumerator<T> e = quelle.GetEnumerator();
			Il2CppSystem.Collections.IEnumerator schritt = e.Cast<Il2CppSystem.Collections.IEnumerator>();
			while (schritt.MoveNext())
			{
				liste.Add(e.Current);
			}
		}
	}
}
