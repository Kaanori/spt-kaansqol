// ---------------------------------------------------------------
//  Use loose loot  -  NEW in Kaan's QoL 2.5.0
//  (requested by MiLoZ on the Forge)
//
//  Food, drinks and meds lying around get a "Use" entry in the menu next
//  to "Take". You eat, drink or heal without putting them into your
//  inventory first - also when there is no space left.
//
//  WHERE THE LEVER IS: InteractionContextHelper.GetAvailableInteractionState
//  builds the menu for loose loot (GetAvailableActions(LootItem) is only a
//  shell the compiler has inlined - patching that one does nothing).
//  Using it is Player.SetInHands(...), the same call the game makes for
//  "Use" in the inventory. What is used up removes itself from the ground,
//  the rest stays there with what is left in it.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace KaansQoL.BodenBenutzen
{
	internal sealed class BodenBenutzenModule : QolModule
	{
		public override string Id => "BodenBenutzen";

		public override string Section => "24 Use Loose Loot";

		public override string Beschreibung =>
			"Food, drinks and meds lying around get a \"Use\" entry in the menu next to \"Take\". "
			+ "They are used on the spot, without going through your inventory. Only for items you have examined.";

		protected override void BindSettings(ConfigFile cfg)
		{
		}

		public override void Apply()
		{
			Aktivieren(new BodenMenuePatch());
		}
	}

	internal class BodenMenuePatch : ModulePatch
	{
		// The game translates the name itself.
		private const string Name = "Use";

		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(InteractionContextHelper), nameof(InteractionContextHelper.GetAvailableInteractionState));
		}

		[PatchPostfix]
		private static void Nachher(GamePlayerOwner owner, Item rootItem, ref AvailableInteractionState __result)
		{
			try
			{
				if (owner == null || rootItem == null || rootItem.QuestItem
					|| (rootItem.TryCast<FoodDrink>() == null && rootItem.TryCast<Meds>() == null))
				{
					return;
				}
				Player spieler = owner.Player;
				if (spieler == null || !spieler.InventoryController.Examined(rootItem)
					|| !spieler.HandsController.SupportPickup())
				{
					return;
				}

				AvailableInteractionState zustand = __result ?? new AvailableInteractionState();
				if (zustand.Actions == null)
				{
					// "No Space": the game has no entry at all then.
					zustand.Actions = new Il2CppSystem.Collections.Generic.List<InteractionAction>();
				}
				zustand.Actions.Add(new InteractionAction
				{
					Name = Name,
					TargetName = rootItem.ShortName,
					Action = new Action(() => Benutzen(spieler, rootItem))
				});
				// The menu stays grey as long as an error text is set.
				zustand.Error = null;
				__result = zustand;
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Use Loose Loot, menu: " + ex);
			}
		}

		private static void Benutzen(Player spieler, Item item)
		{
			try
			{
				// Things may have changed since the menu was built (e.g. a bot took it).
				if (spieler == null || item.CurrentAddress == null)
				{
					return;
				}
				// The game's own check: hands free, nothing in use, something to heal. Only asked now,
				// because the menu is not rebuilt as long as you keep looking at the item.
				var pruefung = spieler.HealthController?.HasPartsToApply(item);
				if (pruefung == null || !pruefung.Succeed)
				{
					if (!string.IsNullOrEmpty(pruefung?.Error))
					{
						NotificationManager.DisplayMessageNotification(pruefung.Error.Localized());
					}
					return;
				}
				int variante = ItemExtensions.GetRandomAnimationVariant(item);
				FoodDrink essen = item.TryCast<FoodDrink>();
				if (essen != null)
				{
					FoodDrinkComponent inhalt = essen.FoodDrinkComponent;
					spieler.SetInHands(essen, inhalt.HpPercent / inhalt.MaxResource, variante, null);
					return;
				}
				Meds mittel = item.TryCast<Meds>();
				if (mittel != null)
				{
					spieler.SetInHands(mittel, EBodyPart.Common, variante, null);
				}
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Use Loose Loot: " + ex);
			}
		}
	}
}
