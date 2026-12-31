// ---------------------------------------------------------------
//  Fold backpacks and rigs  -  NEW in Kaan's QoL 2.2.0
//  (requested by MiLoZ on the Forge)
//
//  The game can fold weapon stocks: FoldableComponent, the context
//  menu entries Fold/Unfold, the middle mouse button, the inventory
//  operation and the server route "Fold" all exist. This module only
//  hangs that component on backpacks and on rigs without armour
//  plates and fills the gaps:
//
//    ErzeugenPatch   adds the component when an item is created and
//                    reads the saved state (the game only knows a
//                    "Foldable" field on stocks and weapons)
//    SpeichernPatch  writes the state when the game sends items to
//                    the server (end of raid)
//    GroessePatch    size while folded: half the width, half the
//                    height, rounded up
//    PlatzPatch      changes the occupied cells; the game's own
//                    Resize_Helper skips everything but weapons
//    DarfPatch       only empty and searched items can be folded
//    VollPatch       nothing can be put into a folded item
//
//  The server half (item size) is Server/src/Falten.cs. The size
//  rule must be the same in both files.
//
//  "Enabled = off" only stops NEW folding. Everything else stays
//  active, otherwise items that are already folded would jump back
//  to full size and overlap their neighbours.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using SPTushonka.Reflection.Patching;
using Il2CppListe = Il2CppSystem.Collections.Generic;

namespace KaansQoL.Falten
{
	internal sealed class FaltenModule : QolModule
	{
		internal const string FoldablesGuid = "com.ozen.foldables";

		// Folds the same backpacks and rigs in its own way.
		public override string[] KonfliktPlugins => new[] { FoldablesGuid };

		public override string Id => "Falten";

		public override string Section => "18 Fold Backpacks And Rigs";

		public override string Beschreibung =>
			"Empty backpacks and rigs without armour plates can be folded: middle mouse button or Fold in the context menu. "
			+ "Folded they take up half the width and half the height. Off: nothing new can be folded, "
			+ "but folded items stay folded and can be unfolded. Unfold everything before you remove this mod.";

		public override bool PatchBleibtBeiAus => true;

		protected override void BindSettings(ConfigFile cfg)
		{
			Falter.An = Enabled;
		}

		public override void Apply()
		{
			Aktivieren(new ErzeugenPatch());
			Aktivieren(new SpeichernPatch());
			Aktivieren(new GroessePatch());
			Aktivieren(new PlatzPatch());
			Aktivieren(new DarfPatch());
			Aktivieren(new VollPatch());
		}
	}

	internal static class Falter
	{
		internal static ConfigEntry<bool> An;

		// Shared by all items. SizeReduceRight stays 0: the size comes from GroessePatch alone.
		private static StockTemplate _vorlage;

		/// <summary>False until the first folded item shows up - keeps the size patch free of cost.</summary>
		internal static bool GibtGefaltete;

		/// <summary>Backpack, or rig without slots for armour plates, that gets smaller by folding.</summary>
		internal static bool Faltbar(Item item)
		{
			if (item == null)
			{
				return false;
			}
			if (item.TryCast<Backpack>() == null)
			{
				Vest weste = item.TryCast<Vest>();
				if (weste == null || (weste.Slots != null && weste.Slots.Length > 0))
				{
					return false;
				}
			}
			ItemTemplate t = item.Template;
			return t != null && (t.Width > 1 || t.Height > 1);
		}

		/// <summary>Our component, or null if the item is not one of ours.</summary>
		internal static FoldableComponent Teil(Item item)
		{
			return Faltbar(item) ? item.GetItemComponent<FoldableComponent>() : null;
		}

		internal static bool Gefaltet(Item item)
		{
			FoldableComponent teil = Teil(item);
			return teil != null && teil.Folded;
		}

		// Same rule in Server/src/Falten.cs.
		internal static IntVec2 Groesse(Item item, bool gefaltet)
		{
			int b = item.Template.Width;
			int h = item.Template.Height;
			return gefaltet ? new IntVec2((b + 1) / 2, (h + 1) / 2) : new IntVec2(b, h);
		}

		internal static FoldableComponent Anhaengen(Item item)
		{
			if (_vorlage == null)
			{
				_vorlage = new StockTemplate { Foldable = true, FoldedSlot = "", SizeReduceRight = 0 };
			}
			var teil = new FoldableComponent(item, _vorlage);
			item.Components.Add(teil.Cast<IItemComponent>());
			return teil;
		}
	}

	internal class ErzeugenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemFactory), nameof(ItemFactory.CreateItem),
				new[] { typeof(string), typeof(string), typeof(UnparsedData) });
		}

		[PatchPostfix]
		private static void Nachher(UnparsedData itemDiff, Item __result)
		{
			try
			{
				if (!Falter.Faltbar(__result) || __result.GetItemComponent<FoldableComponent>() != null)
				{
					return;
				}
				FoldableComponent teil = Falter.Anhaengen(__result);
				string wert = itemDiff?.JToken?.SelectToken("Foldable.Folded")?.ToString();
				if (string.Equals(wert, "true", StringComparison.OrdinalIgnoreCase))
				{
					teil.Folded = true;
					Falter.GibtGefaltete = true;
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Fold (create item): " + ex);
			}
		}
	}

	internal class SpeichernPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemFactory), nameof(ItemFactory.GetDiff));
		}

		[PatchPostfix]
		private static void Nachher(Item item, ref UnparsedData __result)
		{
			try
			{
				if (!Falter.GibtGefaltete || !Falter.Gefaltet(item))
				{
					return;
				}
				JObject o = __result?.JToken?.TryCast<JObject>() ?? new JObject();
				if (o["Foldable"] == null)
				{
					o.Add("Foldable", JToken.Parse("{\"Folded\":true}"));
				}
				__result = new UnparsedData { JToken = o };
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Fold (save item): " + ex);
			}
		}
	}

	internal class GroessePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(CompoundItem), nameof(CompoundItem.CalculateCellSize));
		}

		[PatchPostfix]
		private static void Nachher(CompoundItem __instance, ref IntVec2 __result)
		{
			if (!Falter.GibtGefaltete)
			{
				return;
			}
			try
			{
				if (Falter.Gefaltet(__instance))
				{
					__result = Falter.Groesse(__instance, true);
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Fold (size): " + ex);
			}
		}
	}

	internal class PlatzPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Resize_Helper));
		}

		[PatchPrefix]
		private static bool Vorher(Item item, ItemAddress location, ItemManipulator.EResizeAction resizeAction,
			bool backwards, bool simulate, ref OperationResult<ResizeResult> __result)
		{
			if (resizeAction != ItemManipulator.EResizeAction.Fold && resizeAction != ItemManipulator.EResizeAction.Unfold)
			{
				return true;
			}
			try
			{
				if (Falter.Teil(item) == null)
				{
					return true;
				}
				bool falten = resizeAction == ItemManipulator.EResizeAction.Fold;
				if (falten && !simulate)
				{
					Falter.GibtGefaltete = true;
				}
				IntVec2 alt = Falter.Groesse(item, !falten);
				IntVec2 neu = Falter.Groesse(item, falten);
				OperationResult<IContainerResizeResult> platz =
					ItemManipulator.Resize(item, backwards ? neu : alt, backwards ? alt : neu, simulate);
				if (!platz.Succeeded)
				{
					__result = platz.Error;
					return false;
				}
				Il2CppListe.List<Item> geaendert = null;
				if (!simulate)
				{
					geaendert = new Il2CppListe.List<Item>();
					geaendert.Add(item);
				}
				__result = new ResizeResult(item, location, resizeAction, geaendert, platz.Value);
				return false;
			}
			catch (Exception ex)
			{
				// Never fall through to the game here: it would report success without changing the cells.
				Plugin.Log.LogError("Fold (cells): " + ex);
				Error fehler = new StringError("Cannot fold");
				__result = fehler;
				return false;
			}
		}
	}

	internal class DarfPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.CanFold));
		}

		[PatchPostfix]
		private static void Nachher(Item item, ref bool __result)
		{
			try
			{
				FoldableComponent teil = Falter.Teil(item);
				if (teil == null)
				{
					return;
				}
				if (teil.Folded)
				{
					__result = true;
					return;
				}
				SearchableItem behaelter = item.TryCast<SearchableItem>();
				__result = Falter.An.Value && behaelter != null && behaelter.IsSearched && behaelter.IsEmpty
					&& item.CurrentAddress?.TryCast<GridItemAddress>() != null;
			}
			catch (Exception ex)
			{
				__result = false;
				Plugin.Log.LogError("Fold (allowed): " + ex);
			}
		}
	}

	internal class VollPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Grid), nameof(Grid.CheckCompatibility));
		}

		[PatchPostfix]
		private static void Nachher(Grid __instance, ref bool __result)
		{
			if (!__result || !Falter.GibtGefaltete)
			{
				return;
			}
			try
			{
				if (Falter.Gefaltet(__instance.ParentItem))
				{
					__result = false;
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Fold (put in): " + ex);
			}
		}
	}
}
