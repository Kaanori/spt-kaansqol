// ---------------------------------------------------------------
//  Dialogue consequences - server part  (formerly its own server mod GespraechsFolgen)
//
//  Route and response taken over 1:1. If the old standalone mod is still installed,
//  it answers itself - this router then just passes through what is already there.
//
//  A single, purely READ-ONLY endpoint:
//
//      /gespraechsfolgen/quests
//
//  Response (in the usual "data" envelope):
//      { "<questId>": { "t": "<haendlerId>",
//                       "s": [Bedingung...],   // AvailableForStart
//                       "f": [Bedingung...],   // AvailableForFinish
//                       "x": [Bedingung...] }, // Fail
//        ... }
//  Condition: { "i": id, "c": conditionType, "n": necessary (bool),
//               and only for evaluable types additionally
//               "z": [targets], "v": value, "m": comparison, "st": [status] }
//
//  Why a server part at all: the client only gets from SPT the
//  quests whose predecessors are already done. It does not know locked
//  quests at all - so it could never say "this reply unlocks
//  quest X". Here all templates are in memory.
//
//  Nothing is changed, nothing is saved. The response is built on the
//  first request (by then all other mods are certainly loaded,
//  including VisitAPI with its story quests) and reused afterwards.
// ---------------------------------------------------------------
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;

namespace KaansQoL.Server;

[Injectable]
public class AufgabenRouter(JsonUtil jsonUtil, HttpResponseUtil antwort, TemplateTable vorlagen)
	: StaticRouter(jsonUtil, new List<RouteAction>
	{
		new RouteAction("/gespraechsfolgen/quests",
			(url, info, sessionId, output, abbruch) =>
				AlteMods.Da("GespraechsFolgen", "GespraechsFolgenServer.dll")
					? new ValueTask<object>(output ?? "")
					: new ValueTask<object>(antwort.GetBody(Zusammenstellen(vorlagen), BackendErrorCodes.None, null, true)),
			typeof(EmptyRequestData))
	})
{
	// Types whose target/value the client really evaluates. All others
	// (find item, kill X ...) only come with id and type - for those the
	// client just checks whether the profile already lists them as done.
	private static readonly HashSet<string> Auswertbar = new(StringComparer.Ordinal)
	{
		"GlobalVariableValue", "Quest", "Level", "TraderLoyalty", "TraderStanding"
	};

	private static readonly object Sperre = new();
	private static Dictionary<string, object>? _fertig;

	private static Dictionary<string, object> Zusammenstellen(TemplateTable vorlagen)
	{
		lock (Sperre)
		{
			if (_fertig != null)
				return _fertig;

			var alle = new Dictionary<string, object>(StringComparer.Ordinal);
			foreach (var quest in vorlagen.Quests.Values)
			{
				if (quest?.Conditions == null)
					continue;
				alle[quest.Id.ToString()] = new Dictionary<string, object?>
				{
					["t"] = quest.TraderId.ToString(),
					["s"] = Liste(quest.Conditions.AvailableForStart),
					["f"] = Liste(quest.Conditions.AvailableForFinish),
					["x"] = Liste(quest.Conditions.Fail),
				};
			}
			return _fertig = alle;
		}
	}

	private static List<Dictionary<string, object?>> Liste(List<QuestCondition>? bedingungen)
	{
		var liste = new List<Dictionary<string, object?>>();
		if (bedingungen == null)
			return liste;

		foreach (var b in bedingungen)
		{
			if (b == null)
				continue;
			var typ = b.ConditionType ?? "";
			// "Necessary" as in the game (Condition.IsNecessary): either
			// explicitly marked or a top-level condition.
			var notwendig = b.IsNecessary == true || string.IsNullOrEmpty(b.ParentId);
			var eintrag = new Dictionary<string, object?>
			{
				["i"] = b.Id.ToString(),
				["c"] = typ,
				["n"] = notwendig,
			};
			if (Auswertbar.Contains(typ))
			{
				eintrag["z"] = Ziele(b.Target);
				eintrag["v"] = b.Value ?? 0;
				eintrag["m"] = b.CompareMethod ?? ">=";
				if (b.Status != null && b.Status.Count > 0)
					eintrag["st"] = b.Status.Select(s => (int)s).ToList();
			}
			liste.Add(eintrag);
		}
		return liste;
	}

	private static List<string> Ziele(SPTarkov.Server.Core.Utils.Json.ListOrT<string>? ziel)
	{
		if (ziel == null)
			return new List<string>();
		if (ziel.IsItem)
			return string.IsNullOrEmpty(ziel.Item) ? new List<string>() : new List<string> { ziel.Item! };
		return ziel.List?.Where(s => !string.IsNullOrEmpty(s)).ToList() ?? new List<string>();
	}
}
