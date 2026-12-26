// ---------------------------------------------------------------
//  Swap items by dragging  -  NEW in Kaan's QoL 2.3.0
//  (requested by MiLoZ on the Forge)
//
//  Drop an item onto another one and the two trade places, if both
//  fit. Vanilla refuses such a drop.
//
//  WHERE THE LEVER IS: a drop onto an item asks
//  ItemController.ExecutePossibleAction(context, target item, ...)
//  what could be done (merge, load, attach, put inside). Only if the
//  game finds nothing, the postfix offers ItemManipulator.Swap - the
//  operation the game uses itself when it swaps magazines. The game
//  shows the colour and runs it as a normal transaction.
//
//  NOT SWAPPED: containers, backpacks and rigs as target (dropping
//  there means "put inside"), ammo onto magazines or weapons,
//  weapon parts onto weapons, pinned items, equipment slots, and
//  outside of a raid anything that is not in your own inventory.
//
//  COLOUR (2.4.0, requested by jabes on the Forge): while an item is
//  dragged the game marks everything that accepts it in green
//  (GridItemView.ShowAcceptHighlight). Because of the swap that was
//  nearly every item. Swap targets are now blue or not marked at all,
//  green is again only what the game itself can combine.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KaansQoL.PlatzTausch
{
	internal sealed class PlatzTauschModule : QolModule
	{
		public override string Id => "PlatzTausch";

		public override string Section => "19 Swap Items";

		public override string Beschreibung =>
			"Drag an item onto another one and the two trade places, if both fit. "
			+ "Only happens where the game would otherwise refuse the drop: stacking, loading, attaching and "
			+ "putting things into containers work as usual. Works in grids (stash, backpack, rig, loot), not in equipment slots.";

		internal static ConfigEntry<bool> Markieren;

		protected override void BindSettings(ConfigFile cfg)
		{
			Markieren = Cfg.Bind(cfg, Section, "Mark swap targets in blue", true,
				"While you drag an item, items it can only trade places with are marked in blue. "
				+ "Green stays for what the game can combine. Off: swap targets are not marked.");
		}

		public override void Apply()
		{
			Aktivieren(new AblegenPatch());
			Aktivieren(new FarbePatch());
		}
	}

	/// <summary>Marks items that only accept the dragged one because of the swap in their own colour.</summary>
	internal class FarbePatch : ModulePatch
	{
		private static readonly Color Blau = new Color(0.1f, 0.45f, 1f, 0.3f);

		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(GridItemView), nameof(GridItemView.ShowAcceptHighlight));
		}

		[PatchPrefix]
		private static void Vorher()
		{
			AblegenPatch.TauschAngeboten = false;
		}

		[PatchPostfix]
		private static void Nachher(GridItemView __instance)
		{
			if (!AblegenPatch.TauschAngeboten)
			{
				return;
			}
			AblegenPatch.TauschAngeboten = false;
			try
			{
				if (!__instance.HighlightedGlobally)
				{
					// The game does not mark it after all.
					return;
				}
				if (PlatzTauschModule.Markieren.Value)
				{
					__instance.SelectedColor = Blau;
					__instance.UpdateColor();
				}
				else
				{
					__instance.HideAcceptHighlight();
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Swap Items, colour: " + ex);
			}
		}
	}

	internal class AblegenPatch : ModulePatch
	{
		/// <summary>The last check succeeded only because of the swap (read by FarbePatch).</summary>
		internal static bool TauschAngeboten;

		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemController), nameof(ItemController.ExecutePossibleAction),
				new[] { typeof(ItemContext), typeof(Item), typeof(bool), typeof(bool) });
		}

		[PatchPostfix]
		private static void Nachher(ItemController __instance, ItemContext itemContext, Item targetItem,
			bool partialTransferOnly, bool simulate, ref OperationResult __result)
		{
			try
			{
				if (partialTransferOnly || __instance == null || targetItem == null
					|| (__result != null && __result.Succeeded))
				{
					return;
				}
				DragItemContext gezogen = itemContext?.TryCast<DragItemContext>();
				Item a = gezogen?.Item;
				if (a == null || !Erlaubt(__instance, a, targetItem))
				{
					return;
				}
				OperationResult<SwapResult> tausch = Planen(__instance, a, gezogen.ItemRotation, targetItem, simulate);
				if (tausch != null)
				{
					__result = tausch;
					TauschAngeboten = true;
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Swap Items: " + ex);
			}
		}

		private static bool Erlaubt(ItemController steuerung, Item a, Item b)
		{
			if (a.Pointer == b.Pointer || a.TryCast<CollectiveItem>() is not null || steuerung.TryCast<InventoryController>() == null)
			{
				return false;
			}
			if (a.PinLockState != EItemPinLockState.Free || b.PinLockState != EItemPinLockState.Free)
			{
				return false;
			}
			if (!steuerung.Examined(a) || !steuerung.Examined(b))
			{
				return false;
			}
			// Same kind and stackable: the stack is full or must not be mixed, trading places changes nothing.
			if (a.TemplateId == b.TemplateId && a.StackMaxSize > 1)
			{
				return false;
			}
			CompoundItem behaelter = b.TryCast<CompoundItem>();
			if (behaelter?.Grids != null && behaelter.Grids.Length > 0)
			{
				return false;
			}
			bool waffe = b.TryCast<Weapon>() != null;
			if (a.TryCast<Ammo>() != null && (waffe || b.TryCast<Magazine>() != null))
			{
				return false;
			}
			if (waffe && a.TryCast<Mod>() != null)
			{
				return false;
			}
			if (InGameStatus.InRaid)
			{
				return true;
			}
			// The server can only swap inside one and the same profile (no mail, no trader, no scav box).
			IItemOwner besitzerA = a.Owner;
			IItemOwner besitzerB = b.Owner;
			return besitzerA != null && besitzerB != null
				&& besitzerA.OwnerType == EOwnerType.Profile && besitzerB.OwnerType == EOwnerType.Profile
				&& besitzerA.ID == besitzerB.ID;
		}

		/// <summary>Both items to the corner where the other one was; first as they are turned now, then turned.</summary>
		private static OperationResult<SwapResult> Planen(ItemController steuerung, Item a, ItemRotation drehungA, Item b, bool simulate)
		{
			GridItemAddress vonA = a.Parent?.TryCast<GridItemAddress>();
			GridItemAddress vonB = b.Parent?.TryCast<GridItemAddress>();
			if (vonA == null || vonB == null || SteckIn(b, a) || SteckIn(a, b))
			{
				return null;
			}
			LocationInGrid ortA = vonA.LocationInGrid;
			LocationInGrid ortB = vonB.LocationInGrid;
			if (ortA is null || ortB is null || !vonB.Grid.CheckCompatibility(a) || !vonA.Grid.CheckCompatibility(b))
			{
				return null;
			}
			for (int i = 0; i < 4; i++)
			{
				ItemRotation rA = (i & 1) == 0 ? drehungA : Andere(drehungA);
				ItemRotation rB = (i & 2) == 0 ? ortB.r : Andere(ortB.r);
				GridItemAddress nachB = vonB.Grid.CreateItemAddress(new LocationInGrid(ortB.x, ortB.y, rA));
				GridItemAddress nachA = vonA.Grid.CreateItemAddress(new LocationInGrid(ortA.x, ortA.y, rB));
				OperationResult<SwapResult> r = ItemManipulator.Swap(a, nachB, b, nachA, steuerung, simulate);
				if (r != null && r.Succeeded)
				{
					return r;
				}
			}
			return null;
		}

		private static ItemRotation Andere(ItemRotation r)
		{
			return r == ItemRotation.Horizontal ? ItemRotation.Vertical : ItemRotation.Horizontal;
		}

		/// <summary>True if "teil" is somewhere inside "ganzes".</summary>
		private static bool SteckIn(Item teil, Item ganzes)
		{
			Item x = teil;
			for (int i = 0; i < 20 && x != null; i++)
			{
				x = x.CurrentAddress?.Container?.ParentItem;
				if (x != null && x.Pointer == ganzes.Pointer)
				{
					return true;
				}
			}
			return false;
		}
	}
}
