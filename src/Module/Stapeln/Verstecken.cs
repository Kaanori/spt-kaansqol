// ---------------------------------------------------------------
//  Barter item stacks: hiding items for a quest  -  NEW in 2.5.2
//  (reported by Jimmybrite on the Forge, quest "Chumming")
//
//  When something is hidden at a quest spot, the game counts ONE
//  piece and then removes the item from the inventory. With a stack
//  that is the WHOLE stack: 3 gold chains gone, 1 counted.
//
//  Here one piece is taken from the stack and one is counted, the
//  rest stays in the inventory - as if the pieces were lying there
//  one by one.
//
//  The piece is taken directly, the way the game does it for stacked
//  meds. The usual way (TryRunNetworkTransaction) does not know
//  "part of a stack" and would throw an exception.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using Vorgang = EFT.InteractionContextHelper.__c__DisplayClass8_0;

namespace KaansQoL.Stapeln
{
	/// <summary>Runs when the hiding progress bar has ended (or was cancelled).</summary>
	internal class VersteckenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Vorgang), nameof(Vorgang._GetAvailableActions_b__2));
		}

		[PatchPrefix]
		private static bool Vorher(Vorgang __instance, bool successful)
		{
			bool entnommen = false;
			try
			{
				Item item = __instance.resultItem;
				if (!successful || !Stapel.Eigener(item))
				{
					return true;
				}
				GamePlayerOwner besitzer = __instance.owner;
				Player spieler = besitzer.Player;
				InventoryController inv = spieler.InventoryController;
				string art = item.StringTemplateId;
				string ort = __instance.itemTrigger.Id;

				OperationResult<SplitToNowhereResult> teil = ItemManipulator.SplitToNowhere(item, 1, inv, false);
				if (!teil.Succeeded)
				{
					// Nothing taken, nothing counted: the player can simply try again.
					Plugin.Log.LogError("Barter Item Stacks (hiding): " + teil.Error);
					besitzer.CloseObjectivesPanel();
					return false;
				}
				entnommen = true;

				spieler.PlantItemNetwork(art, ort, true);
				besitzer.CloseObjectivesPanel();
				IItemOwner eigner = inv.Cast<IItemOwner>();
				teil.Value.RaiseEvents(eigner, CommandStatus.Begin);
				teil.Value.RaiseEvents(eigner, CommandStatus.Succeed);
				besitzer.ClearInteractionState();
				return false;
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Barter Item Stacks (hiding): " + ex);
				// Once a piece is taken, the game must not remove the rest of the stack.
				return !entnommen;
			}
		}
	}
}
