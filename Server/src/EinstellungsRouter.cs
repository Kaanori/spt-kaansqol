// ---------------------------------------------------------------
//  Server settings for the F12 menu  -  NEW in Kaan's QoL 2.6.0
//  (asked for by Melt on the Forge, issue 5)
//
//  The client part asks POST /kaansqol/settings.
//    - Empty body {}            -> answer: all values as they are now.
//    - {"allExtracts.chance":false, ...} -> take over these values,
//      write config.json, answer with all values.
//  The names are "section.key" exactly as in config.json.
//
//  What takes effect when:
//    * allExtracts  - at once on the server; the next raid uses it
//      (a raid copies the map data at its start).
//    * everything else - written to config.json, counts from the
//      next server start. These parts rework item and quest data
//      that the game has already loaded.
//
//  allExtracts.exit.<extract name> is the one list that is offered:
//  false puts the extract on allExtracts.exceptions, true takes it off.
//  The other lists stay in config.json.
// ---------------------------------------------------------------
using System.Globalization;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;

namespace KaansQoL.Server;

[Injectable]
public class EinstellungsRouter(JsonUtil jsonUtil, HttpResponseUtil antwort, LocationTable karten,
	ISptLogger<EinstellungsRouter> logger)
	: StaticRouter(jsonUtil, new List<RouteAction>
	{
		new RouteAction("/kaansqol/settings",
			(url, info, sessionId, output, abbruch) =>
				new ValueTask<object>(antwort.GetBody(Bearbeiten(info, karten, logger), BackendErrorCodes.None, null, true)),
			typeof(EmptyRequestData))
	})
{
	private static Dictionary<string, object> Bearbeiten(IRequestData info, LocationTable karten,
		ISptLogger<EinstellungsRouter> logger)
	{
		lock (Zustand.Sperre)
		{
			QolEinstellungen? e = Zustand.Einst;
			if (e == null)
			{
				// The server part could not read its settings at start.
				return new Dictionary<string, object> { ["ok"] = false };
			}

			bool geaendert = false, ausgaenge = false;
			var daten = (info as EmptyRequestData)?.ExtensionData;
			if (daten != null)
			{
				foreach (var kv in daten)
				{
					try
					{
						if (Setzen(e, kv.Key, kv.Value))
						{
							geaendert = true;
							if (kv.Key.StartsWith("allExtracts.", StringComparison.OrdinalIgnoreCase)) ausgaenge = true;
							logger.Info($"[Kaan's QoL] Setting from the F12 menu: {kv.Key} = {kv.Value}");
						}
					}
					catch (Exception ex)
					{
						logger.Warning($"[Kaan's QoL] Setting {kv.Key} not taken over: {ex.Message}");
					}
				}
			}

			if (geaendert)
			{
				Einstellungen.Speichern(Zustand.Ordner, e, s => logger.Warning("[Kaan's QoL] " + s));
			}
			if (ausgaenge)
			{
				AlleAusgaenge.Umschalten(s => logger.Success(s), s => logger.Warning(s), karten, e.AllExtracts);
			}
			return Werte(e);
		}
	}

	private static Dictionary<string, object> Werte(QolEinstellungen e)
	{
		var werte = new Dictionary<string, object>
		{
			["ok"] = true,
			["serverVersion"] = Zustand.Version,
			["allExtracts.enabled"] = e.AllExtracts.Enabled,
			["allExtracts.chance"] = e.AllExtracts.Chance,
			["allExtracts.entryPoints"] = e.AllExtracts.EntryPoints,
			["allExtracts.timeWindows"] = e.AllExtracts.TimeWindows,
			["balsamDuration.enabled"] = e.BalsamDuration.Enabled,
			["balsamDuration.minutes"] = e.BalsamDuration.Minutes,
			["noQuestFailures.enabled"] = e.NoQuestFailures.Enabled,
			["noQuestFailures.noFailures"] = e.NoQuestFailures.NoFailures,
			["noQuestFailures.noTimeLimits"] = e.NoQuestFailures.NoTimeLimits,
			["noQuestFailures.includeDailies"] = e.NoQuestFailures.IncludeDailies,
			["noQuestFailures.keepStoryBranches"] = e.NoQuestFailures.KeepStoryBranches,
			["noQuestFailures.liftSingleRaid"] = e.NoQuestFailures.LiftSingleRaid,
			["noQuestFailures.noWaitTimes"] = e.NoQuestFailures.NoWaitTimes,
			["barterStacks.enabled"] = e.BarterStacks.Enabled,
			["barterStacks.maxStack"] = e.BarterStacks.MaxStack,
		};
		// One switch per extract: on = opened by this mod, off = on the exception list.
		foreach (var name in AlleAusgaenge.Namen())
		{
			werte["allExtracts.exit." + name] = !AlleAusgaenge.Ausgenommen(e.AllExtracts, name);
		}
		return werte;
	}

	/// <summary>Takes over one value. Returns true if it is different from before. Unknown names are ignored.</summary>
	private static bool Setzen(QolEinstellungen e, string name, object? wert)
	{
		const string ausgang = "allextracts.exit.";
		if (name.StartsWith(ausgang, StringComparison.OrdinalIgnoreCase))
		{
			return AlleAusgaenge.AusgangSetzen(e.AllExtracts, name.Substring(ausgang.Length), Wahr(wert));
		}
		switch (name.ToLowerInvariant())
		{
			case "allextracts.enabled": return Neu(e.AllExtracts.Enabled, Wahr(wert), v => e.AllExtracts.Enabled = v);
			case "allextracts.chance": return Neu(e.AllExtracts.Chance, Wahr(wert), v => e.AllExtracts.Chance = v);
			case "allextracts.entrypoints": return Neu(e.AllExtracts.EntryPoints, Wahr(wert), v => e.AllExtracts.EntryPoints = v);
			case "allextracts.timewindows": return Neu(e.AllExtracts.TimeWindows, Wahr(wert), v => e.AllExtracts.TimeWindows = v);
			case "balsamduration.enabled": return Neu(e.BalsamDuration.Enabled, Wahr(wert), v => e.BalsamDuration.Enabled = v);
			case "balsamduration.minutes":
				return Neu(e.BalsamDuration.Minutes, Math.Clamp(Math.Round(Zahl(wert), 2), 0.0, 600.0), v => e.BalsamDuration.Minutes = v);
			case "noquestfailures.enabled": return Neu(e.NoQuestFailures.Enabled, Wahr(wert), v => e.NoQuestFailures.Enabled = v);
			case "noquestfailures.nofailures": return Neu(e.NoQuestFailures.NoFailures, Wahr(wert), v => e.NoQuestFailures.NoFailures = v);
			case "noquestfailures.notimelimits": return Neu(e.NoQuestFailures.NoTimeLimits, Wahr(wert), v => e.NoQuestFailures.NoTimeLimits = v);
			case "noquestfailures.includedailies": return Neu(e.NoQuestFailures.IncludeDailies, Wahr(wert), v => e.NoQuestFailures.IncludeDailies = v);
			case "noquestfailures.keepstorybranches": return Neu(e.NoQuestFailures.KeepStoryBranches, Wahr(wert), v => e.NoQuestFailures.KeepStoryBranches = v);
			case "noquestfailures.liftsingleraid": return Neu(e.NoQuestFailures.LiftSingleRaid, Wahr(wert), v => e.NoQuestFailures.LiftSingleRaid = v);
			case "noquestfailures.nowaittimes": return Neu(e.NoQuestFailures.NoWaitTimes, Wahr(wert), v => e.NoQuestFailures.NoWaitTimes = v);
			case "barterstacks.enabled": return Neu(e.BarterStacks.Enabled, Wahr(wert), v => e.BarterStacks.Enabled = v);
			case "barterstacks.maxstack":
				return Neu(e.BarterStacks.MaxStack, (int)Math.Clamp(Math.Round(Zahl(wert)), 1.0, 1000.0), v => e.BarterStacks.MaxStack = v);
			default: return false;
		}
	}

	private static bool Neu<T>(T alt, T neu, Action<T> setzen)
	{
		if (EqualityComparer<T>.Default.Equals(alt, neu)) return false;
		setzen(neu);
		return true;
	}

	private static bool Wahr(object? wert)
	{
		switch (wert)
		{
			case bool b: return b;
			case JsonElement j when j.ValueKind == JsonValueKind.True: return true;
			case JsonElement j when j.ValueKind == JsonValueKind.False: return false;
			default: throw new FormatException("expected true or false");
		}
	}

	private static double Zahl(object? wert)
	{
		switch (wert)
		{
			case JsonElement j when j.ValueKind == JsonValueKind.Number: return j.GetDouble();
			case IConvertible c when wert is not string: return c.ToDouble(CultureInfo.InvariantCulture);
			default: throw new FormatException("expected a number");
		}
	}
}
