using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Audio.AmbientSubsystem;
using EFT.Weather;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KaansQoL.Windstille
{
	// The game hard-clamps the target volume of the wind loop to
	// at least 0.2 (WindAmbientBlender.method_7 ->
	// Mathf.Clamp(..., 0.2f, 1f)). So at wind strength 0 it keeps
	// rustling. This module pulls the volume back down after the
	// blender's tick - depending on the real wind value.
	internal sealed class WindstilleModule : QolModule
	{
		public override string Id => "Windstille";

		public override string Section => "06 Calm Wind";

		public override string Beschreibung => "Dampens the wind ambience loop.";

		public override string AlteGuid => "com.kaan.windstille";

		public override string AlterName => "Windstille";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("2. Werte", "Schwelle fuer Flaute", "Calm threshold"),
			new MigRow("2. Werte", "Lautstaerke bei Flaute", "Volume when calm"),
			new MigRow("2. Werte", "Lautstaerke bei Wind", "Volume when windy"),
			new MigRow("3. Anzeige", "Ins Protokoll schreiben", "Write log")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.Eingeschaltet = Enabled;
			Modul.Schwelle = Cfg.Bind(cfg, s, "Calm threshold", 0.15f,
				"Up to which wind strength it counts as calm. The game's wind value runs from 0 to 1.",
				new AcceptableValueRange<float>(0f, 1f));
			Modul.LautstaerkeFlaute = Cfg.Bind(cfg, s, "Volume when calm", 0f,
				"0 = completely silent. The game itself never goes below 0.2.",
				new AcceptableValueRange<float>(0f, 1f));
			Modul.LautstaerkeWind = Cfg.Bind(cfg, s, "Volume when windy", 1f,
				"Upper limit when the wind is actually blowing. 1 = unchanged.",
				new AcceptableValueRange<float>(0f, 1f));
			Modul.Protokoll = Cfg.Bind(cfg, s, "Write log", false,
				"Writes the calculated volume to the log. For troubleshooting only.");
		}

		public override void Apply()
		{
			Aktivieren(new Daempfer());
		}
	}

	internal static class Modul
	{
		internal static ConfigEntry<bool> Eingeschaltet;
		internal static ConfigEntry<float> Schwelle;
		internal static ConfigEntry<float> LautstaerkeFlaute;
		internal static ConfigEntry<float> LautstaerkeWind;
		internal static ConfigEntry<bool> Protokoll;
	}

	internal class Daempfer : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(WindAmbientBlender), nameof(WindAmbientBlender.ManualUpdate));
		}

		private static float _zuletzt = -1f;

		[PatchPostfix]
		private static void Nachher(WindAmbientBlender __instance)
		{
			if (!Modul.Eingeschaltet.Value || __instance == null)
			{
				return;
			}
			try
			{
				float staerke = 0f;
				IWeatherController w = WeatherController.Instance;
				if (w != null)
				{
					staerke = w.WeatherCurve?.Wind.magnitude ?? 0f;
				}

				float grenze;
				float schwelle = Modul.Schwelle.Value;
				if (staerke <= schwelle)
				{
					grenze = Modul.LautstaerkeFlaute.Value;
				}
				else
				{
					// from the threshold on, ramp gently up to the full volume
					// so that there is no audible jump
					float anteil = (schwelle >= 1f) ? 1f : ((staerke - schwelle) / (1f - schwelle));
					grenze = Mathf.Lerp(Modul.LautstaerkeFlaute.Value, Modul.LautstaerkeWind.Value,
						Mathf.Clamp01(anteil));
				}

				// Only cap, never raise and never multiply - otherwise
				// the value would spiral towards zero frame by frame.
				Deckeln(__instance._windSource, grenze);
				Deckeln(__instance._windMixSource, grenze);

				if (Modul.Protokoll.Value && Mathf.Abs(grenze - _zuletzt) > 0.01f)
				{
					_zuletzt = grenze;
					Debug.Log($"[Calm Wind] wind strength {staerke:0.00} -> upper limit {grenze:0.00}");
				}
			}
			catch
			{
			}
		}

		private static void Deckeln(AudioSource quelle, float grenze)
		{
			if (quelle != null && quelle.volume > grenze)
			{
				quelle.volume = grenze;
			}
		}
	}
}
