// ---------------------------------------------------------------
//  Settings of the server part (config.json next to the DLL) and
//  one-time takeover from the old server mods.
//
//  The old mods each had a small JSON file:
//    user/mods/BalsamDauer/balsam.json       { minuten, effekte[] }
//    user/mods/AlleAusgaenge/ausgaenge.json  { chance, einstiegspunkte, zeitfenster }
//    user/mods/KeinAufgabenFehlschlag/config.json  { "Keine Fehlschlaege", "Keine Zeitlimits", ... }
//  If there is NO config.json yet at start, it is created and
//  filled with the values from these files (as far as they exist).
//  If the old mod folders have already been cleared away, it is enough to copy balsam.json or
//  ausgaenge.json into this mod's folder beforehand (the config.json of the
//  quest mod as kein-aufgaben-fehlschlag.json - otherwise it has the same name as ours).
//  If config.json already exists, but still without the noQuestFailures section (version 1.0.x),
//  only this section is brought over from the old quest mod.
//  The old files are only read, never changed or deleted.
//
//  This file does not depend on the SPT server - the offline test uses it directly.
// ---------------------------------------------------------------
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KaansQoL.Server;

public sealed class BalsamEinstellungen
{
	public bool Enabled { get; set; } = true;
	public double Minutes { get; set; } = 15;
	public List<string> Effects { get; set; } = new() { "Pain", "RadExposure" };
}

public sealed class AusgangsEinstellungen
{
	public bool Enabled { get; set; } = true;
	public bool Chance { get; set; } = true;
	public bool EntryPoints { get; set; } = true;
	public bool TimeWindows { get; set; } = true;
	/// <summary>Exit names (base.json "Name") that are NOT touched. E6 = Streets "Scav Checkpoint":
	/// BSG has set it to 0 %, it is 4 m next to the passage to Labs and pulls you out
	/// before you reach the passage door (Kaan, 08.11.2026).</summary>
	public List<string> Exceptions { get; set; } = new() { "E6" };
}

public sealed class FehlschlagEinstellungen
{
	public bool Enabled { get; set; } = true;
	public bool NoFailures { get; set; } = true;
	public bool NoTimeLimits { get; set; } = true;
	public bool IncludeDailies { get; set; } = true;
	public bool KeepStoryBranches { get; set; } = true;
	public bool LiftSingleRaid { get; set; } = false;
	public bool NoWaitTimes { get; set; } = false;
	public List<string> Exceptions { get; set; } = new();
	public bool VerboseLog { get; set; } = true;
}

/// <summary>Barter item stacks (TauschStapel.cs). Exceptions = template ids or internal names.</summary>
public sealed class StapelEinstellungen
{
	public bool Enabled { get; set; } = true;
	public int MaxStack { get; set; } = 10;
	public List<string> Exceptions { get; set; } = new();
}

public sealed class QolEinstellungen
{
	public BalsamEinstellungen BalsamDuration { get; set; } = new();
	public AusgangsEinstellungen AllExtracts { get; set; } = new();
	public FehlschlagEinstellungen NoQuestFailures { get; set; } = new();
	public StapelEinstellungen BarterStacks { get; set; } = new();
}

public static class Einstellungen
{
	public const string Dateiname = "config.json";

	private static readonly JsonSerializerOptions Optionen = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	/// <summary>
	/// Reads config.json from the mod folder. If it does not exist, it is created - with the values
	/// of the old mods, if their files are next to the mod folder (user/mods/BalsamDauer etc.).
	/// </summary>
	public static QolEinstellungen Laden(string modOrdner, Action<string> info, Action<string> warnung)
	{
		string datei = Path.Combine(modOrdner, Dateiname);
		if (File.Exists(datei))
		{
			try
			{
				string text = File.ReadAllText(datei);
				QolEinstellungen vorh = JsonSerializer.Deserialize<QolEinstellungen>(text, Optionen) ?? new QolEinstellungen();
				// Version 1.0.x did not know the noQuestFailures section yet: fetch it once from the old mod.
				var wurzel = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;
				bool Fehlt(string name) => wurzel != null && !wurzel.Any(k => string.Equals(k.Key, name, StringComparison.OrdinalIgnoreCase));
				if (Fehlt("noQuestFailures"))
				{
					string mods0 = Path.GetDirectoryName(modOrdner.TrimEnd(Path.DirectorySeparatorChar, '/')) ?? ".";
					int q0 = UebernehmeAlteAufgaben(mods0, modOrdner, vorh.NoQuestFailures, warnung);
					if (q0 > 0) info("Migrated " + q0 + " settings from KeinAufgabenFehlschlag (config.json)");
					Speichern(modOrdner, vorh, warnung);
				}
				else if (Fehlt("barterStacks"))
				{
					// New in 2.2.0: add the section once so that it can be edited.
					Speichern(modOrdner, vorh, warnung);
				}
				return vorh;
			}
			catch (Exception ex)
			{
				warnung("config.json could not be read (" + ex.Message + ") - using defaults.");
				return new QolEinstellungen();
			}
		}

		QolEinstellungen neu = new();
		string modsOrdner = Path.GetDirectoryName(modOrdner.TrimEnd(Path.DirectorySeparatorChar, '/')) ?? ".";

		// First the old mod folder, then - if it has already been cleared away - a file copied here.
		int n = 0;
		foreach (string pfad in new[] { Path.Combine(modsOrdner, "BalsamDauer", "balsam.json"), Path.Combine(modOrdner, "balsam.json") })
		{
			n = UebernehmeBalsam(pfad, neu.BalsamDuration, warnung);
			if (n > 0) break;
		}
		if (n > 0) info("Migrated " + n + " settings from BalsamDauer (balsam.json)");

		int a = 0;
		foreach (string pfad in new[] { Path.Combine(modsOrdner, "AlleAusgaenge", "ausgaenge.json"), Path.Combine(modOrdner, "ausgaenge.json") })
		{
			a = UebernehmeAusgaenge(pfad, neu.AllExtracts, warnung);
			if (a > 0) break;
		}
		if (a > 0) info("Migrated " + a + " settings from AlleAusgaenge (ausgaenge.json)");

		int q = UebernehmeAlteAufgaben(modsOrdner, modOrdner, neu.NoQuestFailures, warnung);
		if (q > 0) info("Migrated " + q + " settings from KeinAufgabenFehlschlag (config.json)");

		Speichern(modOrdner, neu, warnung);
		return neu;
	}

	/// <summary>First the old mod folder, then - if it has already been cleared away - a file copied here.</summary>
	private static int UebernehmeAlteAufgaben(string modsOrdner, string modOrdner, FehlschlagEinstellungen ziel, Action<string> warnung)
	{
		foreach (string pfad in new[] { Path.Combine(modsOrdner, "KeinAufgabenFehlschlag", "config.json"), Path.Combine(modOrdner, "kein-aufgaben-fehlschlag.json") })
		{
			int n = UebernehmeAufgaben(pfad, ziel, warnung);
			if (n > 0) return n;
		}
		return 0;
	}

	public static void Speichern(string modOrdner, QolEinstellungen e, Action<string> warnung)
	{
		try
		{
			string datei = Path.Combine(modOrdner, Dateiname);
			JsonNode? knoten = JsonSerializer.SerializeToNode(e, Optionen);
			if (knoten is JsonObject o)
			{
				var mitHinweis = new JsonObject
				{
					["_hint"] = "Kaan's QoL (server part). Takes effect on the next server start, no rebuild needed. The switches and numbers can also be changed in the game: F12 menu, section 25 Server Settings (the lists only here). "
						+ "balsamDuration: minutes = how long Golden Star Balm effects last, effects = which damage effects get that duration. "
						+ "allExtracts: makes every extract always reachable (chance 100 %, all entry points, time windows open; trains stay excluded; exceptions = extract names left as they are, default E6 = Streets Scav Checkpoint, which sits on the Labs transit). "
						+ "noQuestFailures: quests no longer fail by playing (kills, death, reputation, time limits); story branches (quest-vs-quest, dialogue choices) are kept on purpose. "
						+ "barterStacks: barter items stack up to maxStack; exceptions = item template ids that stay single. Split your stacks before you switch it off or lower maxStack. "
						+ "Set enabled to false to switch it off. exceptions = quest ids or internal names that are not touched; liftSingleRaid / noWaitTimes are extra and off by default."
				};
				foreach (var kv in o.ToList())
				{
					o.Remove(kv.Key);
					mitHinweis[kv.Key] = kv.Value;
				}
				knoten = mitHinweis;
			}
			File.WriteAllText(datei, knoten!.ToJsonString(Optionen) + "\n");
		}
		catch (Exception ex)
		{
			warnung("config.json could not be written (" + ex.Message + ").");
		}
	}

	private static JsonObject? LiesObjekt(string pfad, Action<string> warnung)
	{
		if (!File.Exists(pfad)) return null;
		try
		{
			return JsonNode.Parse(File.ReadAllText(pfad), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;
		}
		catch (Exception ex)
		{
			warnung("Could not read " + pfad + " for migration: " + ex.Message);
			return null;
		}
	}

	/// <summary>balsam.json -> BalsamDuration. Returns the number of settings taken over.</summary>
	public static int UebernehmeBalsam(string pfad, BalsamEinstellungen ziel, Action<string> warnung)
	{
		JsonObject? o = LiesObjekt(pfad, warnung);
		if (o == null) return 0;
		int n = 0;
		if (o["minuten"] is JsonValue m && m.TryGetValue<double>(out double min))
		{
			ziel.Minutes = min;
			n++;
		}
		if (o["effekte"] is JsonArray arr)
		{
			var liste = arr.Select(x => x?.GetValue<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!).ToList();
			if (liste.Count > 0)
			{
				ziel.Effects = liste;
				n++;
			}
		}
		return n;
	}

	/// <summary>ausgaenge.json -> AllExtracts. Returns the number of settings taken over.</summary>
	public static int UebernehmeAusgaenge(string pfad, AusgangsEinstellungen ziel, Action<string> warnung)
	{
		JsonObject? o = LiesObjekt(pfad, warnung);
		if (o == null) return 0;
		int n = 0;
		bool Lies(string name, Action<bool> setze)
		{
			if (o[name] is JsonValue v && v.TryGetValue<bool>(out bool b))
			{
				setze(b);
				return true;
			}
			return false;
		}
		if (Lies("chance", b => ziel.Chance = b)) n++;
		if (Lies("einstiegspunkte", b => ziel.EntryPoints = b)) n++;
		if (Lies("zeitfenster", b => ziel.TimeWindows = b)) n++;
		return n;
	}

	/// <summary>config.json of the old quest mod (German keys) -> NoQuestFailures. Number of settings taken over.</summary>
	public static int UebernehmeAufgaben(string pfad, FehlschlagEinstellungen ziel, Action<string> warnung)
	{
		JsonObject? o = LiesObjekt(pfad, warnung);
		if (o == null) return 0;
		int n = 0;
		bool Lies(string name, Action<bool> setze)
		{
			if (o[name] is JsonValue v && v.TryGetValue<bool>(out bool b))
			{
				setze(b);
				return true;
			}
			return false;
		}
		if (Lies("Keine Fehlschlaege", b => ziel.NoFailures = b)) n++;
		if (Lies("Keine Zeitlimits", b => ziel.NoTimeLimits = b)) n++;
		if (Lies("Auch Taeglich/Woechentlich", b => ziel.IncludeDailies = b)) n++;
		if (Lies("Story-Verzweigungen behalten", b => ziel.KeepStoryBranches = b)) n++;
		if (Lies("Ein-Raid-Pflicht aufheben", b => ziel.LiftSingleRaid = b)) n++;
		if (Lies("Keine Wartezeiten", b => ziel.NoWaitTimes = b)) n++;
		if (Lies("Ausfuehrliches Protokoll", b => ziel.VerboseLog = b)) n++;
		if (o["Ausnahmen"] is JsonArray arr)
		{
			ziel.Exceptions = arr.Select(x => (x as JsonValue)?.TryGetValue<string>(out var t) == true ? t : null)
				.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToList();
			n++;
		}
		return n;
	}
}
