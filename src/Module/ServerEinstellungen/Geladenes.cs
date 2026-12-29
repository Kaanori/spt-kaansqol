// ---------------------------------------------------------------
//  Balm duration and barter stacks without a restart
//
//  The game loads all item templates at its start and again after
//  every raid. So that a change in the F12 menu counts at once, the
//  values that are in force on the server ("live.*" in its answer)
//  are written into the templates the game holds right now.
//  Only values that differ are written.
// ---------------------------------------------------------------
using System;
using System.Text.Json.Nodes;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;

namespace KaansQoL.ServerEinstellungen
{
	internal static class Geladenes
	{
		private const string BalsamId = "5751a89d24597722aa0e8db0";

		internal static void Anpassen(JsonObject daten)
		{
			if (!Singleton<ItemFactory>.Instantiated)
			{
				return;   // Still loading: the data then comes from the server anyway.
			}
			var vorlagen = Singleton<ItemFactory>.Instance?.ItemTemplates;
			if (vorlagen == null)
			{
				return;
			}

			int wirkungen = 0, stapel = 0;
			ItemTemplate vorlage;
			if (daten["live.balm"] is JsonObject balsam && vorlagen.TryGetValue(new MongoID(BalsamId), out vorlage))
			{
				var effekte = vorlage?.TryCast<MedsTemplate>()?.DamageEffects;
				foreach (var paar in balsam)
				{
					if (effekte == null || paar.Value == null || !Enum.TryParse(paar.Key, true, out EDamageEffectType art)
						|| !effekte.ContainsKey(art))
					{
						continue;
					}
					var effekt = effekte[art];
					float dauer = (float)paar.Value.GetValue<double>();
					if (Math.Abs(effekt.Duration - dauer) > 0.01f)
					{
						effekt.Duration = dauer;
						wirkungen++;
					}
				}
			}

			if (daten["live.stackMax"] is JsonNode maxKnoten && daten["live.stackItems"] is JsonArray teile)
			{
				int max = (int)Math.Round(maxKnoten.GetValue<double>());
				foreach (JsonNode teil in teile)
				{
					if (max >= 1 && teil != null && vorlagen.TryGetValue(new MongoID(teil.GetValue<string>()), out vorlage)
						&& vorlage != null && vorlage.StackMaxSize != max)
					{
						vorlage.StackMaxSize = max;
						stapel++;
					}
				}
			}

			if (wirkungen + stapel > 0)
			{
				Plugin.Log.LogInfo("Server settings: applied without a restart - " + wirkungen + " balm effect(s), "
					+ stapel + " stackable item(s).");
			}
		}
	}
}
