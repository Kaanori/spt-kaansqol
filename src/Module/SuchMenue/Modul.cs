// ---------------------------------------------------------------
//  Context menu while searching  -  NEW in Kaan's QoL 2.4.0
//  (requested by Hidd on the Forge)
//
//  The game refuses the right-click menu as long as a container or
//  body is being searched ("Can't open context menu while searching").
//
//  WHERE THE LEVER IS: ItemUiContext.ShowContextMenu() checks for a
//  running search first and gives up. Only in that case the prefix
//  opens the menu itself, with the same two calls the game uses.
//  Without a running search the game's own method runs untouched.
//  Items that are not found yet still have no menu: ItemView.OnClick()
//  ignores clicks on them.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KaansQoL.SuchMenue
{
	internal sealed class SuchMenueModule : QolModule
	{
		public override string Id => "SuchMenue";

		public override string Section => "21 Context Menu While Searching";

		public override string Beschreibung =>
			"The right-click menu of items also opens while a container or body is still being searched. "
			+ "Only for items that are already found.";

		protected override void BindSettings(ConfigFile cfg)
		{
		}

		public override void Apply()
		{
			Aktivieren(new MenuePatch());
		}
	}

	internal class MenuePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.ShowContextMenu),
				new[] { typeof(ItemContext), typeof(Vector2) });
		}

		[PatchPrefix]
		private static bool Prefix(ItemUiContext __instance, ItemContext itemContext, Vector2 position)
		{
			try
			{
				if (itemContext?.Item == null || !SuchtGerade(__instance))
				{
					return true;
				}
				ContextInteractions<EItemInfoButton> aktionen = __instance.GetItemContextInteractions(itemContext);
				if (aktionen == null || __instance.ContextMenu == null)
				{
					return true;
				}
				__instance._currentContextInteractions = aktionen;
				__instance.ContextMenu.Show<EItemInfoButton>(position, aktionen, null, itemContext.Item);
				return false;
			}
			catch (Exception ex)
			{
				// Then the game decides as usual (and refuses the menu).
				Plugin.Log.LogError("Context Menu While Searching: " + ex);
				return true;
			}
		}

		private static bool SuchtGerade(ItemUiContext ui)
		{
			PlayerSearchController suche = ui._itemController?.SearchController?.TryCast<PlayerSearchController>();
			return suche?._searchOperationsList != null && suche._searchOperationsList.Count > 0;
		}
	}
}
