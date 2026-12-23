// ---------------------------------------------------------------
//  Secure container without weight
//
//  The carry weight in the game runs through exactly ONE place:
//      Inventory.TotalWeight = () => Equipment.GetEquipmentWeight()
//  There the sum is taken over all equipment slots. A postfix
//  then subtracts the contents of the secure container
//  again - the container itself keeps weighing.
//
//  Why "TotalWeight - Weight" and not an own sum over the
//  contents: that way exactly the amount the game previously
//  added up is subtracted. If the game does not count the contents at all,
//  the difference is zero and nothing happens - a double
//  accounting is thus ruled out.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT.InventoryLogic;
using EFT.UI.Builds;
using HarmonyLib;

namespace KaansQoL.BehaelterOhneGewicht
{
	internal sealed class BehaelterOhneGewichtModule : QolModule
	{
		public override string Id => "BehaelterOhneGewicht";

		public override string Section => "05 Weightless Secure Container";

		public override string Beschreibung =>
			"The contents of the secure container no longer count towards your carry weight. The container itself still weighs something.";

		public override string AlteGuid => "com.kaan.behaelterohnegewicht";

		public override string AlterName => "BehaelterOhneGewicht";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("9. Debug", "Abzug ins Protokoll schreiben", "Log the deduction")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			Modul.An = Enabled;
			Modul.Protokoll = Cfg.Bind(cfg, Section, "Log the deduction", false,
				"Writes to the log once per change how much was deducted.");
		}

		public override void Apply()
		{
			Aktivieren(new GewichtInventarPatch());
			Aktivieren(new GewichtVorlagePatch());
			Aktivieren(new GewichtElitePatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> Protokoll;
	}

	internal static class Abzug
	{
		private static float _zuletzt = -1f;

		/// <summary>
		/// What the game has charged for the contents of the
		/// secure container.
		/// </summary>
		public static float Inhalt(InventoryEquipment ausruestung)
		{
			try
			{
				if (ausruestung == null)
				{
					return 0f;
				}
				Slot fach = ausruestung.GetSlot(EquipmentSlot.SecuredContainer);
				Item behaelter = fach?.ContainedItem;
				if (behaelter == null)
				{
					return 0f;
				}
				float gesamt = behaelter.TotalWeight;
				float eigen = behaelter.Weight;
				float inhalt = gesamt - eigen;
				if (inhalt <= 0f || float.IsNaN(inhalt) || float.IsInfinity(inhalt))
				{
					return 0f;
				}
				if (Modul.Protokoll.Value && Math.Abs(inhalt - _zuletzt) > 0.01f)
				{
					_zuletzt = inhalt;
					Modul.Log.LogInfo($"Deduction: {inhalt:0.00} kg contents "
						+ $"(container total {gesamt:0.00}, own {eigen:0.00})");
				}
				return inhalt;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Deduction: " + ex.Message);
				return 0f;
			}
		}
	}

	// SPT 5.0 (IL2CPP): InventoryEquipment.GetEquipmentWeight is copied into all
	// callers (SPT0001) and never runs itself. That is why the patches
	// sit on the copies: on the inventory weight (raid display and
	// stamina) ...
	internal class GewichtInventarPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			// The calculating part of Inventory.TotalWeight (lambda in the constructor).
			return AccessTools.Method(typeof(Inventory), "__ctor_b__24_0");
		}

		// 5.0-CHECK: only the game shows that the displayed weight no longer
		// contains the container contents.
		[PatchPostfix]
		private static void Danach(Inventory __instance, ref float __result)
		{
			if (!Modul.An.Value)
			{
				return;
			}
			__result = Math.Max(0f, __result - Abzug.Inhalt(__instance.Equipment));
		}
	}

	// ... and on the weight of the equipment templates. The third copy
	// (HideoutMannequinEquipmentScreen.UpdateWeightValue, mannequin)
	// writes the weight directly into the display and stays unchanged.
	internal class GewichtVorlagePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.PropertySetter(typeof(EquipmentBuild), nameof(EquipmentBuild.Equipment));
		}

		[PatchPostfix]
		private static void Danach(EquipmentBuild __instance)
		{
			if (!Modul.An.Value)
			{
				return;
			}
			__instance._EquipmentWeight_k__BackingField =
				Math.Max(0f, __instance._EquipmentWeight_k__BackingField - Abzug.Inhalt(__instance.Equipment));
		}
	}

	// The second value is used for the stamina bonus of the Strength
	// skill. If it stayed unchanged, the weight would be subtracted in one
	// place and not in the other.
	internal class GewichtElitePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(InventoryEquipment), "GetEquipmentWeightEliteSkill");
		}

		[PatchPostfix]
		private static void Danach(InventoryEquipment __instance, ref float __result)
		{
			if (!Modul.An.Value)
			{
				return;
			}
			__result = Math.Max(0f, __result - Abzug.Inhalt(__instance));
		}
	}
}
