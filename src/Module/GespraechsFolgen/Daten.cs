// ---------------------------------------------------------------
//  Fetches three tables from the server once per game start (after login).
//  All three requests are purely read-only:
//
//    /gespraechsfolgen/quests     - our server part: conditions of ALL
//                                   quests (including locked ones)
//    /visitapi/quest/flags        - VisitAPI: autoStart, autoFinish,
//                                   startAfter, setVariables, chapter ...
//    /visitapi/variable/groups    - VisitAPI: group variables (sums)
//
//  If our server part is missing, we take the quests the client
//  knows anyway (QuestController). Then only predictions for
//  quests that are not visible yet (unlocks) are missing.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Quests;
using KaansQoL.GespraechsFolgen.Kern;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Il2Cpp;

namespace KaansQoL.GespraechsFolgen
{
	internal static class Daten
	{
		private sealed class Kennzeichen
		{
			public bool AutoStart, AutoAbschluss, Kapitel, Versteckt;
			public List<string> StartNach = new List<string>();
			public Dictionary<string, Dictionary<string, int>> SetztVariablen = new Dictionary<string, Dictionary<string, int>>();
		}

		private static volatile bool _geladen;
		private static volatile bool _laedt;
		private static Dictionary<string, QuestInfo> _server;
		private static Dictionary<string, Kennzeichen> _kennzeichen;
		private static VariablenGruppen _gruppen = new VariablenGruppen();

		// Version of the loaded data -> cache in Anzeige.cs
		internal static int Stand;

		private static Dictionary<string, QuestInfo> _gemischt;
		private static int _gemischtStand = -1;
		private static int _gemischtClientAnzahl = -1;

		public static bool Geladen => _geladen;
		public static bool Laedt => _laedt;
		public static VariablenGruppen Gruppen => _gruppen;

		// Last built quest list (for name replacement)
		public static Dictionary<string, QuestInfo> Letzte => _gemischt;

		public static bool SitzungDa()
		{
			try
			{
				return Singleton<ClientApplication<IEftSession>>.Instance?.GetClientBackEndSession() != null;
			}
			catch
			{
				return false;
			}
		}

		public static void Laden()
		{
			if (_laedt)
				return;
			_laedt = true;
			Task.Run(() =>
			{
				try
				{
					var server = Abfrage("/gespraechsfolgen/quests", ServerLesen);
					var kennz = Abfrage("/visitapi/quest/flags", KennzeichenLesen);
					var gruppen = Abfrage("/visitapi/variable/groups", GruppenLesen);

					_server = server;
					_kennzeichen = kennz ?? new Dictionary<string, Kennzeichen>();
					if (gruppen != null)
						_gruppen = gruppen;
					Interlocked.Increment(ref Stand);
					_geladen = true;

					Plugin.Log.LogInfo($"Loaded: {server?.Count.ToString() ?? "no"} quest templates from the server part, "
					                   + $"{_kennzeichen.Count} VisitAPI quest flags, {_gruppen.Anzahl} variable groups.");
					if (server == null)
						Plugin.Log.LogWarning("Server part (user/mods/KaansQoL) not answering - using only the quests the client knows. "
						                      + "Unlocks of still locked quests can't be predicted.");
				}
				catch (Exception e)
				{
					Plugin.Log.LogWarning("Loading the quest data failed: " + e.Message);
				}
				finally
				{
					_laedt = false;
				}
			});
		}

		private static T Abfrage<T>(string pfad, Func<JsonNode, T> lesen) where T : class
		{
			for (var versuch = 1; versuch <= 3; versuch++)
			{
				try
				{
					var text = RequestHandler.PostJson(pfad, "{}");
					if (string.IsNullOrEmpty(text))
						return null;
					var wurzel = JsonNode.Parse(text, null, new JsonDocumentOptions
					{
						CommentHandling = JsonCommentHandling.Skip,
						AllowTrailingCommas = true,
					}) as JsonObject;
					var daten = wurzel?["data"];
					return daten == null ? null : lesen(daten);
				}
				catch (JsonException)
				{
					return null;   // Route unknown -> no JSON response
				}
				catch (Exception e)
				{
					if (versuch == 3)
					{
						Plugin.Log.LogWarning(pfad + ": " + e.Message);
						return null;
					}
					Thread.Sleep(3000);
				}
			}
			return null;
		}

		// ---- /gespraechsfolgen/quests ----
		private static Dictionary<string, QuestInfo> ServerLesen(JsonNode daten)
		{
			if (!(daten is JsonObject o))
				return null;
			var d = new Dictionary<string, QuestInfo>(StringComparer.Ordinal);
			foreach (var p in o)
			{
				var q = new QuestInfo { Id = p.Key, Haendler = Str(p.Value["t"]) };
				q.Start = Bedingungen(p.Value["s"]);
				q.Ziel = Bedingungen(p.Value["f"]);
				q.Fehlschlag = Bedingungen(p.Value["x"]);
				d[q.Id] = q;
			}
			return d;
		}

		private static List<Bedingung> Bedingungen(JsonNode t)
		{
			var l = new List<Bedingung>();
			if (!(t is JsonArray a))
				return l;
			foreach (var b in a.OfType<JsonObject>())
			{
				l.Add(new Bedingung
				{
					Id = Str(b["i"]),
					Typ = Str(b["c"]) ?? "",
					Notwendig = b["n"] == null || Zahl(b["n"]) != 0,
					Ziele = Texte(b["z"]) ?? new List<string>(),
					Wert = b["v"] == null ? 0 : Zahl(b["v"]),
					Vergleich = Str(b["m"]) ?? ">=",
					Status = (b["st"] as JsonArray)?.Select(x => Convert.ToInt32(Zahl(x))).ToList() ?? new List<int>(),
				});
			}
			return l;
		}

		// Values as with the former Newtonsoft conversions
		private static string Str(JsonNode t)
		{
			if (t == null)
				return null;
			return t.GetValueKind() == JsonValueKind.String ? t.GetValue<string>() : t.ToJsonString();
		}

		private static double Zahl(JsonNode t)
		{
			switch (t.GetValueKind())
			{
				case JsonValueKind.True: return 1;
				case JsonValueKind.False: return 0;
				case JsonValueKind.String:
					var s = t.GetValue<string>();
					return bool.TryParse(s, out var b) ? (b ? 1 : 0) : double.Parse(s, CultureInfo.InvariantCulture);
				default: return t.GetValue<double>();
			}
		}

		private static List<string> Texte(JsonNode t) =>
			(t as JsonArray)?.Select(Str).Where(x => !string.IsNullOrEmpty(x)).ToList();

		// ---- /visitapi/quest/flags ----
		private static Dictionary<string, Kennzeichen> KennzeichenLesen(JsonNode daten)
		{
			if (!(daten is JsonObject o))
				return null;
			var d = new Dictionary<string, Kennzeichen>(StringComparer.Ordinal);
			foreach (var p in o)
			{
				try
				{
					var v = p.Value;
					var k = new Kennzeichen
					{
						AutoStart = Wahr(v["autoStart"]),
						AutoAbschluss = Wahr(v["autoFinish"]),
						Kapitel = Wahr(v["chapter"]),
						Versteckt = Wahr(v["hidden"]),
					};
					var sa = v["startAfter"];
					if (sa is JsonArray)
						k.StartNach = Texte(sa);
					else if (sa != null && sa.GetValueKind() == JsonValueKind.String)
						k.StartNach = new List<string> { sa.GetValue<string>() };
					if (v["setVariables"] is JsonObject sv)
						foreach (var st in sv)
							if (st.Value is JsonObject vars)
								k.SetztVariablen[st.Key] = vars
									.Where(x => x.Value != null && x.Value.GetValueKind() == JsonValueKind.Number)
									.ToDictionary(x => x.Key, x => Convert.ToInt32(Zahl(x.Value)));
					d[p.Key] = k;
				}
				catch
				{
					// skip individual broken entries
				}
			}
			return d;
		}

		private static bool Wahr(JsonNode t) => t != null && t.GetValueKind() == JsonValueKind.True;

		// ---- /visitapi/variable/groups ----
		private static VariablenGruppen GruppenLesen(JsonNode daten)
		{
			if (!(daten is JsonArray a))
				return null;
			var g = new VariablenGruppen();
			foreach (var e in a.OfType<JsonObject>())
				g.Hinzufuegen(Str(e["id"]), Texte(e["variables"]));
			return g;
		}

		// ---- Merge: server templates + client quests + flags ----
		public static Dictionary<string, QuestInfo> Quests(QuestController qc)
		{
			var client = new List<Quest>();
			try
			{
				if (qc?.Quests != null)
					client.AddRange(qc.Quests);
			}
			catch
			{
				// Quest book currently being rebuilt - then just without it
			}

			if (_gemischt != null && _gemischtStand == Stand && _gemischtClientAnzahl == client.Count)
				return _gemischt;

			var d = new Dictionary<string, QuestInfo>(StringComparer.Ordinal);
			var server = _server;
			if (server != null)
				foreach (var kv in server)
					d[kv.Key] = kv.Value;
			foreach (var q in client)
			{
				try
				{
					if (q?.Template == null || d.ContainsKey(q.Id))
						continue;
					d[q.Id] = AusClient(q);
				}
				catch
				{
					// skip individual quest
				}
			}

			var kennz = _kennzeichen;
			if (kennz != null)
				foreach (var q in d.Values)
					if (kennz.TryGetValue(q.Id, out var k))
					{
						q.AutoStart = k.AutoStart;
						q.AutoAbschluss = k.AutoAbschluss;
						q.Kapitel = k.Kapitel;
						q.Versteckt = k.Versteckt;
						q.StartNach = k.StartNach;
						q.SetztVariablen = k.SetztVariablen;
					}

			_gemischt = d;
			_gemischtStand = Stand;
			_gemischtClientAnzahl = client.Count;
			return d;
		}

		// Fallback without server part: conditions from the client template
		private static QuestInfo AusClient(Quest q)
		{
			var qi = new QuestInfo { Id = q.Id, Haendler = q.Template.TraderId };
			var c = q.Template.Conditions;
			if (c != null)
			{
				qi.Start = Wandeln(c, EQuestStatus.AvailableForStart);
				qi.Ziel = Wandeln(c, EQuestStatus.AvailableForFinish);
				qi.Fehlschlag = Wandeln(c, EQuestStatus.Fail);
			}
			return qi;
		}

		private static List<Bedingung> Wandeln(ConditionsDict c, EQuestStatus status)
		{
			var l = new List<Bedingung>();
			if (!c.TryGetValue(status, out var liste) || liste == null)
				return l;
			foreach (var b in liste)
			{
				if (b == null)
					continue;
				var neu = new Bedingung
				{
					Id = b.id.ToString(),
					Notwendig = b.IsNecessary,
					Wert = b.value,
					Vergleich = Vergleich(b.compareMethod),
				};
				// IL2CPP: the list returns the base type - real class via TryCast
				ConditionGlobalVariableValue g;
				ConditionQuest cq;
				ConditionTraderLoyalty tl;
				ConditionTraderStanding ts;
				if ((g = b.TryCast<ConditionGlobalVariableValue>()) != null)
				{
						neu.Typ = "GlobalVariableValue";
						neu.Ziele.Add(g.target);
				}
				else if ((cq = b.TryCast<ConditionQuest>()) != null)
				{
						neu.Typ = "Quest";
						neu.Ziele.Add(cq.target);
						if (cq.statuses != null)
							neu.Status = cq.statuses.Select(s => (int)s).ToList();
				}
				else if (b.TryCast<ConditionLevel>() != null)
				{
						neu.Typ = "Level";
				}
				else if ((tl = b.TryCast<ConditionTraderLoyalty>()) != null)
				{
						neu.Typ = "TraderLoyalty";
						neu.Ziele.Add(tl.target);
				}
				else if ((ts = b.TryCast<ConditionTraderStanding>()) != null)
				{
						neu.Typ = "TraderStanding";
						neu.Ziele.Add(ts.target);
				}
				else
				{
					neu.Typ = b.GetIl2CppType().Name;
				}
				l.Add(neu);
			}
			return l;
		}

		private static string Vergleich(ECompareMethod m)
		{
			switch (m)
			{
				case ECompareMethod.Equal: return "==";
				case ECompareMethod.NotEqual: return "!=";
				case ECompareMethod.More: return ">";
				case ECompareMethod.Less: return "<";
				case ECompareMethod.LessOrEqual: return "<=";
				default: return ">=";
			}
		}
	}
}
