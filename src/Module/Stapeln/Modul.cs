// ---------------------------------------------------------------
//  Barter item stacks, client half  -  NEW in Kaan's QoL 2.2.0
//  (requested by MiLoZ on the Forge)
//
//  The stack size itself comes from the server part
//  (config.json, barterStacks). Merging, splitting, trading, selling
//  and quest hand-in work with stacks out of the box, because the
//  game counts StackObjectsCount there.
//
//  Two places in the hideout do not: they only treat money and ammo
//  (class StackableItem) as stacks. For everything else they
//    - ask for ONE piece per stack (GetItemReferences), and
//    - throw away the WHOLE stack (RemoveSpentItems).
//  With a stack of 10 screws an upgrade that needs 3 would send "1"
//  and delete all 10. Both are corrected here; the matching server
//  half is Server/src/TauschStapel.cs.
//
//  Third patch: found-in-raid and other items are not mixed in one
//  stack, because the whole stack would lose the mark.
//
//  Hiding items for a quest is in Verstecken.cs.
//
//  Items that are not stacked behave exactly as before.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using Diz.LanguageExtensions;
using EFT.Hideout;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using Il2CppListe = Il2CppSystem.Collections.Generic;

namespace KaansQoL.Stapeln
{
	internal sealed class StapelnModule : QolModule
	{
		public override string Id => "Stapeln";

		public override string Section => "17 Barter Item Stacks";

		public override string Beschreibung =>
			"Makes the hideout and quest hiding spots use up stacked barter items correctly and keeps found-in-raid items out of other stacks. "
			+ "Leave this on. The stack size is set in the server part: user/mods/KaansQoL/config.json, barterStacks "
			+ "(also the place to switch stacking off).";

		protected override void BindSettings(ConfigFile cfg)
		{
		}

		public override void Apply()
		{
			Aktivieren(new BedarfPatch());
			Aktivieren(new VerbrauchPatch());
			Aktivieren(new HerkunftPatch());
			Aktivieren(new SchnellPatch());
			Aktivieren(new VersteckenPatch());
		}
	}

	internal static class Stapel
	{
		/// <summary>A stack the game itself does not treat as one (not money, not ammo).</summary>
		internal static bool Eigener(Item item)
		{
			return item != null && item.StackObjectsCount > 1 && item.TryCast<StackableItem>() == null;
		}
	}

	/// <summary>Which items, and how many of each, go into an upgrade or a craft.</summary>
	internal class BedarfPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(HideoutRepresentation), nameof(HideoutRepresentation.GetItemReferences));
		}

		[PatchPostfix]
		private static void Nachher(Il2CppReferenceArray<ItemRequirement> requirements,
			Il2CppListe.List<HideoutItemReference> __result)
		{
			try
			{
				if (__result == null || requirements == null)
				{
					return;
				}
				bool betroffen = false;
				for (int i = 0; i < __result.Count && !betroffen; i++)
				{
					betroffen = Stapel.Eigener(__result[i].Item);
				}
				if (!betroffen)
				{
					return;
				}
				// The game has put the references in the order of the requirements, one piece
				// per stack. Go through them again and take as much from each stack as is needed.
				var neu = new System.Collections.Generic.List<HideoutItemReference>();
				int z = 0;
				foreach (ItemRequirement bedarf in requirements)
				{
					int offen = bedarf.IntCount;
					int vanilla = bedarf.IntCount;
					while (z < __result.Count && vanilla > 0 && bedarf.IsSuitableItem(__result[z].Item))
					{
						HideoutItemReference r = __result[z++];
						vanilla -= r.Count;
						if (offen <= 0)
						{
							continue;
						}
						int vorrat = Math.Max(1, r.Item.StackObjectsCount);
						r.Count = Math.Min(offen, vorrat);
						r.RemoveReferenceItem = r.Count >= vorrat;
						offen -= r.Count;
						neu.Add(r);
					}
				}
				if (z != __result.Count)
				{
					// Order was not as expected: rather change nothing than hand in the wrong thing.
					Plugin.Log.LogWarning("Barter Item Stacks: hideout item list not understood, left as it is.");
					return;
				}
				__result.Clear();
				foreach (HideoutItemReference r in neu)
				{
					__result.Add(r);
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (needed items): " + ex);
			}
		}
	}

	/// <summary>Takes the used pieces out of the stash - only the used ones, not the whole stack.</summary>
	internal class VerbrauchPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(HideoutRepresentation), nameof(HideoutRepresentation.ResolveReferenceAction));
		}

		[PatchPrefix]
		private static bool Vorher(HideoutRepresentation __instance,
			Il2CppListe.IEnumerable<HideoutItemReference> references,
			ref Il2CppListe.IEnumerable<IItemOperationResult> __result)
		{
			Il2CppListe.List<IItemOperationResult> fertig = null;
			try
			{
				var liste = references?.TryCast<Il2CppListe.List<HideoutItemReference>>();
				if (liste == null)
				{
					return true;
				}
				bool teilstapel = false;
				for (int i = 0; i < liste.Count && !teilstapel; i++)
				{
					HideoutItemReference r = liste[i];
					teilstapel = Stapel.Eigener(r.Item) && r.Item.StackObjectsCount > r.Count;
				}
				if (!teilstapel)
				{
					return true;
				}

				InventoryController inv = __instance._inventoryController;
				fertig = new Il2CppListe.List<IItemOperationResult>();
				for (int i = 0; i < liste.Count; i++)
				{
					HideoutItemReference r = liste[i];
					Item item = r.Item;
					if (item?.CurrentAddress == null)
					{
						continue;
					}
					if (item.StackObjectsCount > r.Count)
					{
						OperationResult<SplitToNowhereResult> teil =
							ItemManipulator.SplitToNowhere(item, r.Count, inv, false);
						if (teil.Succeeded)
						{
							fertig.Add(teil.Value.Cast<IItemOperationResult>());
						}
						else
						{
							Plugin.Log.LogError("Barter Item Stacks: " + teil.Error);
						}
					}
					else
					{
						OperationResult<RemoveResult> ganz = ItemManipulator.Remove(item, inv, false);
						if (ganz.Succeeded)
						{
							fertig.Add(ganz.Value.Cast<IItemOperationResult>());
						}
						else
						{
							Plugin.Log.LogError("Barter Item Stacks: " + ganz.Error);
						}
					}
				}
				__result = fertig.Cast<Il2CppListe.IEnumerable<IItemOperationResult>>();
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (used items): " + ex);
				if (fertig == null || fertig.Count == 0)
				{
					return true;
				}
				// Something was already taken: never let the game take it a second time.
				__result = fertig.Cast<Il2CppListe.IEnumerable<IItemOperationResult>>();
			}
			try
			{
				__instance.RecalculatePlayerItems();
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (recount): " + ex);
			}
			return false;
		}
	}

	/// <summary>No mixing of found-in-raid and other barter items.</summary>
	internal class HerkunftPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.TransferMaxStackCount));
		}

		[PatchPrefix]
		private static bool Vorher(Item source, Item target, ref OperationResult<TransferResult> __result)
		{
			try
			{
				if (source == null || target == null || source.TryCast<BarterItem>() == null
					|| source.SpawnedInSession == target.SpawnedInSession)
				{
					return true;
				}
				Error fehler = new StringError("Found in raid items cannot be stacked with other items");
				__result = fehler;
				return false;
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (found in raid): " + ex);
				return true;
			}
		}
	}
}
