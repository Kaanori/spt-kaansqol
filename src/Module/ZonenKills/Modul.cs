// ZonenKills (08.11.2026)
//
// For kill quests with a zone ("ConditionInZone"), Tarkov only checks the zones
// of the VICTIM: on death, Player.cs calls StatisticsManager.OnEnemyKill(...,
// TriggerZones, ...) with the TriggerZones of the killed player. Whoever stands in
// the zone and shoots an enemy outside of it gets nothing.
//
// This prefix adds the zones of the shooter (BaseStatisticsManager.Player):
// a kill counts if the enemy OR you yourself are in the zone.
// The victim's list is not changed (a new list is built).
using System;
using System.Reflection;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using BepInEx.Configuration;
using EFT;
using HarmonyLib;

namespace KaansQoL.ZonenKills
{
	internal sealed class ZonenKillsModule : QolModule
	{
		public override string Id => "ZonenKills";

		public override string Section => "14 Zone Kills";

		public override string Beschreibung => "Kills count for zone quests while YOU stand in the zone.";

		public override string AlteGuid => "com.kaan.zonenkills";

		public override string AlterName => "ZonenKills";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("Allgemein", "Kills aus der Zone heraus zaehlen", "Enabled")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			Modul.An = Enabled;
		}

		public override void Apply()
		{
			Aktivieren(new KillPatch());
		}
	}

	internal static class Modul
	{
		internal static ConfigEntry<bool> An;

		internal static void Vorher(BaseStatisticsManager __instance, ref Il2CppSystem.Collections.Generic.List<string> zoneIds)
		{
			try
			{
				if (!An.Value)
				{
					return;
				}
				var eigene = __instance?.Player?.TriggerZones;
				if (eigene == null || eigene.Count == 0)
				{
					return;
				}
				// New game list: the victim's one stays unchanged.
				var alle = new Il2CppSystem.Collections.Generic.List<string>();
				if (zoneIds != null)
				{
					for (int i = 0; i < zoneIds.Count; i++)
					{
						alle.Add(zoneIds[i]);
					}
				}
				int vorher = alle.Count;
				for (int i = 0; i < eigene.Count; i++)
				{
					string z = eigene[i];
					if (!alle.Contains(z))
					{
						alle.Add(z);
					}
				}
				if (alle.Count != vorher)
				{
					Plugin.Log.LogInfo("[Zone Kills] Kill: added own zones [" + string.Join(", ", eigene.ToManagedList()) + "]");
				}
				zoneIds = alle;
			}
			catch (Exception e)
			{
				Plugin.Log.LogError("[Zone Kills] OnEnemyKill: " + e.Message);
			}
		}
	}

	internal class KillPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(BaseStatisticsManager), nameof(BaseStatisticsManager.OnEnemyKill));
		}

		[PatchPrefix]
		private static void Vorher(BaseStatisticsManager __instance, ref Il2CppSystem.Collections.Generic.List<string> zoneIds)
		{
			Modul.Vorher(__instance, ref zoneIds);
		}
	}
}
