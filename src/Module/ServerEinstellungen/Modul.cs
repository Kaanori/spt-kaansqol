// ---------------------------------------------------------------
//  Server settings in the F12 menu  -  NEW in Kaan's QoL 2.6.0
//  (asked for by Melt on the Forge, issue 5)
//
//  The server part (All extracts, Balm duration, No quest failures,
//  Barter stacks) is set in user/mods/KaansQoL/config.json. Until
//  now that file was the only way. This module shows the switches
//  and numbers of that file in the F12 menu.
//
//  The server stays the owner of the values:
//    - After the game has started, the module asks the server once
//      and shows what is in config.json.
//    - When a value is changed in the F12 menu, it is sent to the
//      server, which writes config.json (Server/src/EinstellungsRouter.cs).
//
//  All extracts counts from the next raid, balm and stacks at once
//  (Geladenes.cs), quests after the next raid. No restart needed.
//
//  No patches. Lists (exceptions, effects) stay in config.json.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using BepInEx.Configuration;
using SPTushonka.Common.Http;
using UnityEngine;

namespace KaansQoL.ServerEinstellungen
{
	internal sealed class ServerEinstellungenModule : QolModule
	{
		private const string Pfad = "/kaansqol/settings";

		private const string Sofort = " Takes effect at once.";

		private const string NachRaid = " No restart needed, but it counts only AFTER your next raid.\nWARNING: if you change this and go straight into a raid, that raid still has the old quest rules.";

		public override string Id => "ServerEinstellungen";

		public override string Section => "25 Server Settings";

		public override string Beschreibung =>
			"Shows the settings of the server part (user/mods/KaansQoL/config.json) here and sends changes to the server. "
			+ "After the game has started, the values below are replaced by the ones from the server. "
			+ "Off = this section does nothing; the server keeps its settings.";

		/// <summary>One value of config.json and its entry in the F12 menu.</summary>
		private abstract class Feld
		{
			public string Name;

			/// <summary>What the server has, as far as we know (null = not asked yet).</summary>
			public string Bekannt;

			public abstract string Jetzt();

			public abstract void Uebernehmen(JsonNode wert);
		}

		private sealed class Schalter : Feld
		{
			public ConfigEntry<bool> Eintrag;

			public override string Jetzt() => Eintrag.Value ? "true" : "false";

			public override void Uebernehmen(JsonNode wert)
			{
				bool v = wert.GetValueKind() == JsonValueKind.True;
				if (Eintrag.Value != v)
				{
					Eintrag.Value = v;
				}
				Bekannt = Jetzt();
			}
		}

		private sealed class Ganzzahl : Feld
		{
			public ConfigEntry<int> Eintrag;

			public override string Jetzt() => Eintrag.Value.ToString(CultureInfo.InvariantCulture);

			public override void Uebernehmen(JsonNode wert)
			{
				int v = (int)Math.Round(wert.GetValue<double>());
				if (Eintrag.Value != v)
				{
					Eintrag.Value = v;
				}
				// Compare with what the entry really holds: its range may have clamped the value.
				Bekannt = Jetzt();
			}
		}

		/// <summary>One extract. It has no entry of its own: it is on unless its name is in the map's list.</summary>
		private sealed class AusgangFeld : Feld
		{
			public ConfigEntry<string> Karte;
			public string Ausgang;

			public override string Jetzt() => AusListe(Karte.Value).Contains(Ausgang) ? "false" : "true";

			public override void Uebernehmen(JsonNode wert)
			{
				AusgangSetzen(Karte, Ausgang, wert.GetValueKind() == JsonValueKind.True);
				Bekannt = Jetzt();
			}
		}

		private static List<string> AusListe(string roh)
		{
			List<string> l = new List<string>();
			foreach (string teil in (roh ?? "").Split(','))
			{
				string t = teil.Trim();
				if (t.Length > 0 && !l.Contains(t))
				{
					l.Add(t);
				}
			}
			return l;
		}

		private static void AusgangSetzen(ConfigEntry<string> karte, string ausgang, bool an)
		{
			List<string> l = AusListe(karte.Value);
			if (l.Contains(ausgang) != an)
			{
				return;
			}
			if (an)
			{
				l.Remove(ausgang);
			}
			else
			{
				l.Add(ausgang);
			}
			karte.Value = string.Join(", ", l);
		}

		// Which maps are folded out, and the click that waits for the next layout pass
		// (the number of drawn controls may only change there).
		private static readonly HashSet<string> _offen = new HashSet<string>();
		private static string _klick;

		private static void KarteZeichnen(ConfigEntryBase roh, string karte)
		{
			ConfigEntry<string> eintrag = roh as ConfigEntry<string>;
			if (eintrag == null)
			{
				return;
			}
			try
			{
				Event ereignis = Event.current;
				if (_klick == karte && ereignis != null && ereignis.type == EventType.Layout)
				{
					_klick = null;
					if (!_offen.Remove(karte))
					{
						_offen.Add(karte);
					}
				}
				bool offen = _offen.Contains(karte);
				List<string> aus = AusListe(eintrag.Value);
				int alle = 0, ab = 0;
				foreach (var (k, name, _) in Ausgaenge)
				{
					if (k == karte)
					{
						alle++;
						if (aus.Contains(name))
						{
							ab++;
						}
					}
				}

				GUILayout.BeginVertical();
				if (GUILayout.Button((offen ? "[-]  " : "[+]  ") + alle + " extracts, " + (ab == 0 ? "none switched off" : ab + " switched off")))
				{
					_klick = karte;
				}
				if (offen)
				{
					foreach (var (k, name, titel) in Ausgaenge)
					{
						if (k != karte)
						{
							continue;
						}
						bool an = !aus.Contains(name);
						GUILayout.BeginHorizontal();
						if (GUILayout.Button(an ? "ON" : "OFF", GUILayout.Width(52f)))
						{
							AusgangSetzen(eintrag, name, !an);
						}
						GUILayout.Label(titel);
						GUILayout.FlexibleSpace();
						GUILayout.EndHorizontal();
					}
				}
				GUILayout.EndVertical();
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Server settings: error while drawing the extracts of " + karte + " - " + ex);
			}
		}

		private readonly List<Feld> _felder = new List<Feld>();

		/// <summary>Map, the extract's name on the server, the name the player sees in the game.</summary>
		private static readonly (string Karte, string Name, string Titel)[] Ausgaenge =
		{
			("Customs", "ex_customs_pmc_crossroads", "Crossroads"),
			("Customs", "ex_customs_pmc_trailerpark", "Trailer Park"),
			("Customs", "ex_customs_pmc_zb1011", "ZB-1011"),
			("Customs", "ex_customs_pmc_zb1013", "ZB-1013"),
			("Customs", "ex_customs_pmc_rail_milbase", "Railroad to Reserve"),
			("Customs", "ex_customs_pmc_gasstation", "Old Gas Station"),
			("Customs", "ex_customs_pmc_auto", "Dorms V-Ex"),
			("Customs", "ex_customs_pmc_flare", "Railroad Passage (Flare)"),
			("Customs", "ex_customs_coop_boiler", "Boiler Room Basement (Co-op)"),
			("Factory", "Cellars", "Cellars"),
			("Factory", "Gate 3", "Gate 3"),
			("Factory", "Gate 0", "Gate 0"),
			("Factory", "Gate m", "Med Tent Gate"),
			("Factory", "Gate_o", "Courtyard Gate"),
			("Ground Zero", "Unity_free_exit", "Emercom Checkpoint"),
			("Ground Zero", "Sandbox_VExit", "Police Cordon V-Ex"),
			("Ground Zero", "Sniper_exit", "Mira Ave (Flare)"),
			("Ground Zero", "Scav_coop_exit", "Scav Checkpoint (Co-op)"),
			("Ground Zero", "Nakatani_stairs_free_exit", "Nakatani Basement Stairs"),
			("Ground Zero", "start_exit1", "Exfil to Klimov Street"),
			("Icebreaker", "Heli", "Heli"),
			("Interchange", "ex_interchange_pmc_railway", "Railway Exfil"),
			("Interchange", "ex_interchange_pmc_emercom", "Emercom Checkpoint"),
			("Interchange", "ex_interchange_pmc_auto", "Power Station V-Ex"),
			("Interchange", "ex_interchange_pmc_saferoom", "Saferoom Exfil"),
			("Interchange", "ex_interchange_coop_basement", "Scav Camp (Co-Op)"),
			("Interchange", "ex_interchange_pmc_sniper", "Path to River (Flare)"),
			("Labs", "lab_Parking_Gate", "Parking Gate"),
			("Labs", "lab_Hangar_Gate", "Hangar Gate"),
			("Labs", "lab_Elevator_Med", "Medical Block Elevator"),
			("Labs", "lab_Under_Storage_Collector", "Sewage Conduit"),
			("Labs", "lab_Elevator_Main", "Main Elevator"),
			("Labs", "lab_Vent", "Ventilation Shaft"),
			("Labs", "lab_Elevator_Cargo", "Cargo Elevator"),
			("Labyrinth", "labir_exit", "The Way Up"),
			("Lighthouse", "EXFIL_Train", "Armored Train (also Reserve)"),
			("Lighthouse", "Alpinist_light", "Mountain Pass"),
			("Lighthouse", "tunnel_shared", "Side Tunnel (Co-Op)"),
			("Lighthouse", "Nothern_Checkpoint", "Northern Checkpoint"),
			("Lighthouse", "Coastal_South_Road", "Southern Road"),
			("Lighthouse", "Shorl_free", "Path to Shoreline"),
			("Lighthouse", "V-Ex_light", "Road to Military Base V-Ex"),
			("Reserve", "Alpinist", "Cliff Descent"),
			("Reserve", "EXFIL_ScavCooperation", "Scav Lands (Co-Op)"),
			("Reserve", "EXFIL_Bunker", "Bunker Hermetic Door"),
			("Reserve", "EXFIL_vent", "Sewer Manhole"),
			("Reserve", "EXFIL_Bunker_D2", "D-2"),
			("Shoreline", "Tunnel", "Tunnel"),
			("Shoreline", "Rock Passage", "Rock Passage"),
			("Shoreline", "Pier Boat", "Pier Boat"),
			("Shoreline", "CCP Temporary", "CCP Temporary"),
			("Shoreline", "Road to Customs", "Road to Customs"),
			("Shoreline", "Lighthouse_pass", "Path to Lighthouse"),
			("Shoreline", "Road_at_railbridge", "Railway Bridge to Tarkov"),
			("Shoreline", "Shorl_V-Ex", "Road to North V-Ex"),
			("Shoreline", "RedRebel_alp", "Climbers Trail"),
			("Shoreline", "Smugglers_Trail_coop", "Smugglers Path (Co-op)"),
			("Streets", "E1", "Stylobate Building Elevator"),
			("Streets", "E2", "Sewer River"),
			("Streets", "E3", "Damaged House"),
			("Streets", "E4", "Crash Site"),
			("Streets", "E5", "Collapsed Crane"),
			("Streets", "E6", "Scav Checkpoint"),
			("Streets", "E7", "Expo Checkpoint"),
			("Streets", "E7_car", "Primorsky Ave Taxi V-Ex"),
			("Streets", "E8", "Cardinal Apartment Complex"),
			("Streets", "E8_yard", "Courtyard"),
			("Streets", "E9_sniper", "Klimov Street (Flare)"),
			("Streets", "Exit_E10_coop", "Pinewood Basement (Co-Op)"),
			("Woods", "ZB-016", "ZB-016"),
			("Woods", "ZB-014", "ZB-014"),
			("Woods", "Outskirts", "Outskirts"),
			("Woods", "UN Roadblock", "UN Roadblock"),
			("Woods", "un-sec", "Northern UN Roadblock"),
			("Woods", "RUAF Gate", "RUAF Gate"),
			("Woods", "South V-Ex", "Bridge V-Ex"),
			("Woods", "Factory Gate", "Factory Gate (Co-Op)"),
			("Woods", "wood_sniper_exit", "Power Line Passage (Flare)"),
		};

		// Filled by the background task, read in Tick (main thread).
		private volatile string _antwort;
		private volatile bool _laeuft;
		private volatile bool _fehlschlag;

		private bool _geladen;
		private int _versuche;
		private float _naechste;
		private bool _gewarnt;

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;

			AusgaengeBinden(cfg);

			An(cfg, s, "balsamDuration.enabled", "Balm duration", true,
				"Golden Star Balm keeps its pain and radiation relief longer." + Sofort);
			Zahl(cfg, s, "balsamDuration.minutes", "Balm duration: minutes", 15, 1, 120,
				"How long the balm's effects last (the game: about 6 minutes)." + Sofort);

			An(cfg, s, "noQuestFailures.enabled", "No quest failures", true,
				"Quests no longer fail by playing. Off = quests as in the game." + NachRaid);
			An(cfg, s, "noQuestFailures.noFailures", "No quest failures: kills, death, reputation", true,
				"Removes the fail conditions that come from playing (kills, dying, reputation)." + NachRaid);
			An(cfg, s, "noQuestFailures.noTimeLimits", "No quest failures: no time limits", true,
				"Removes the time limits of quests." + NachRaid);
			An(cfg, s, "noQuestFailures.includeDailies", "No quest failures: daily quests too", true,
				"Also applies to daily and weekly quests." + NachRaid);
			An(cfg, s, "noQuestFailures.keepStoryBranches", "No quest failures: keep story branches", true,
				"Quests that rule each other out (story choices) still do so. Leave on, or story decisions lose their effect." + NachRaid);
			An(cfg, s, "noQuestFailures.liftSingleRaid", "No quest failures: lift the single-raid rule", false,
				"Extra: tasks that must be done in a single raid may be spread over several raids." + NachRaid);
			An(cfg, s, "noQuestFailures.noWaitTimes", "No quest failures: no waiting times", false,
				"Extra: quests that only become available after a waiting time are available at once." + NachRaid);

			An(cfg, s, "barterStacks.enabled", "Barter stacks", true,
				"Barter items stack (see 17 Barter Item Stacks)." + Sofort
				+ "\nWARNING: split your stacks into single items BEFORE you switch this off. Stacks that are too big can cause problems.");
			Zahl(cfg, s, "barterStacks.maxStack", "Barter stacks: pieces per stack", 10, 2, 100,
				"How many barter items fit in one stack." + Sofort
				+ "\nWARNING: split bigger stacks BEFORE you lower this. Stacks that are too big can cause problems.");
		}

		private bool _ausgaengeGebunden;

		/// <summary>
		///     Creates the section of the extracts. The F12 menu lists the sections in the order they are
		///     created, so Plugin.Einrichten calls this right after module 09; BindSettings is the fallback.
		/// </summary>
		internal void AusgaengeBinden(ConfigFile cfg)
		{
			if (_ausgaengeGebunden)
			{
				return;
			}
			_ausgaengeGebunden = true;
			// The extracts have a section of their own, apart from the other server settings.
			const string ex = "10 Map Extracts";
			An(cfg, ex, "allExtracts.enabled", "All extracts", true,
				"Every extract of every map is always available. Off = extracts as in the game. Counts from the next raid.");
			An(cfg, ex, "allExtracts.chance", "Chance 100 %", true,
				"Extracts that are only open by chance are always open. Counts from the next raid.");
			An(cfg, ex, "allExtracts.entryPoints", "All spawn sides", true,
				"Extracts no longer depend on the side of the map you started on. Counts from the next raid.");
			An(cfg, ex, "allExtracts.timeWindows", "No time windows", true,
				"Extracts that only open for a certain time are open all raid long. Trains are left alone. Counts from the next raid.");

			// One entry per map. Its value is the list of that map's extracts that are switched OFF;
			// the drawer shows it as a group that folds out, with one button per extract.
			string letzte = null;
			foreach (var (karte, _, _) in Ausgaenge)
			{
				if (karte == letzte)
				{
					continue;
				}
				letzte = karte;
				string k = karte;
				ConfigEntry<string> eintrag = Cfg.Bind(cfg, ex, k, k == "Streets" ? "E6" : "",
					"Click to fold out the extracts of this map. ON = All extracts opens this extract. "
					+ "OFF = it stays exactly as in the game, for example because a quest item lies inside it. "
					+ "Counts from the next raid, no restart needed.",
					zeichner: delegate(ConfigEntryBase roh) { KarteZeichnen(roh, k); });
				foreach (var (karte2, name, _) in Ausgaenge)
				{
					if (karte2 == k)
					{
						_felder.Add(new AusgangFeld { Name = "allExtracts.exit." + name, Karte = eintrag, Ausgang = name });
					}
				}
			}
		}

		private void An(ConfigFile cfg, string s, string name, string titel, bool standard, string text)
		{
			_felder.Add(new Schalter { Name = name, Eintrag = Cfg.Bind(cfg, s, titel, standard, text) });
		}

		private void Zahl(ConfigFile cfg, string s, string name, string titel, int standard, int min, int max, string text)
		{
			_felder.Add(new Ganzzahl
			{
				Name = name,
				Eintrag = Cfg.Bind(cfg, s, titel, standard, text, new AcceptableValueRange<int>(min, max))
			});
		}

		public override void Apply()
		{
		}

		public override void Entfernt()
		{
			// Switched on again later: ask the server anew.
			_geladen = false;
			_versuche = 0;
			_gewarnt = false;
		}

		public override void Tick()
		{
			string antwort = _antwort;
			if (antwort != null)
			{
				_antwort = null;
				Auswerten(antwort);
			}
			if (_fehlschlag)
			{
				_fehlschlag = false;
				if (_geladen)
				{
					// A change did not arrive: ask again, so that the menu shows what the server really has.
					_geladen = false;
					_versuche = 0;
					Plugin.Log.LogWarning("Server settings: the server did not take the change. Reading its values again.");
				}
				else if (_versuche >= 12 && !_gewarnt)
				{
					_gewarnt = true;
					Plugin.Log.LogWarning("Server settings: the server part (user/mods/KaansQoL, 2.6.0 or newer) does not answer. "
						+ "The section '" + Section + "' has no effect until it does.");
				}
			}
			if (_laeuft || Time.unscaledTime < _naechste)
			{
				return;
			}

			if (!_geladen)
			{
				// Ask every 5 s at first, later once a minute.
				_versuche++;
				_naechste = Time.unscaledTime + (_versuche <= 12 ? 5f : 60f);
				Senden("{}");
				return;
			}

			_naechste = Time.unscaledTime + 0.5f;
			StringBuilder sb = null;
			foreach (Feld f in _felder)
			{
				string jetzt = f.Jetzt();
				if (jetzt == f.Bekannt)
				{
					continue;
				}
				if (sb == null)
				{
					sb = new StringBuilder("{");
				}
				else
				{
					sb.Append(',');
				}
				sb.Append('"').Append(f.Name).Append("\":").Append(jetzt);
				// Assume it arrives; the answer corrects this if the server decided otherwise.
				f.Bekannt = jetzt;
			}
			if (sb != null)
			{
				Senden(sb.Append('}').ToString());
			}
		}

		private void Senden(string json)
		{
			_laeuft = true;
			Task.Run(() =>
			{
				try
				{
					string text = RequestHandler.PostJson(Pfad, json);
					if (string.IsNullOrEmpty(text))
					{
						_fehlschlag = true;
					}
					else
					{
						_antwort = text;
					}
				}
				catch (Exception)
				{
					_fehlschlag = true;
				}
				finally
				{
					_laeuft = false;
				}
			});
		}

		private void Auswerten(string text)
		{
			JsonObject daten;
			try
			{
				JsonObject wurzel = JsonNode.Parse(text) as JsonObject;
				daten = wurzel?["data"] as JsonObject;
			}
			catch (JsonException)
			{
				daten = null;   // Route unknown (older server part) -> no JSON answer
			}
			JsonNode ok = daten?["ok"];
			if (ok == null || ok.GetValueKind() != JsonValueKind.True)
			{
				_fehlschlag = true;
				return;
			}

			foreach (Feld f in _felder)
			{
				JsonNode wert = daten[f.Name];
				if (wert == null)
				{
					continue;
				}
				try
				{
					f.Uebernehmen(wert);
				}
				catch (Exception ex)
				{
					Plugin.Log.LogWarning("Server settings: value '" + f.Name + "' not understood - " + ex.Message);
				}
			}
			try
			{
				Geladenes.Anpassen(daten);
			}
			catch (Exception ex)
			{
				Plugin.Log.LogWarning("Server settings: the loaded item data could not be adjusted, "
					+ "the change counts after your next raid - " + ex);
			}
			if (!_geladen)
			{
				_geladen = true;
				JsonNode version = daten["serverVersion"];
				Plugin.Log.LogInfo("Server settings: values taken from the server part"
					+ (version != null ? " " + version : "") + ".");
			}
		}
	}
}
