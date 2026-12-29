// ---------------------------------------------------------------
//  All exits  (formerly its own server mod AlleAusgaenge)
//
//  At server start, makes every exit on every map always reachable:
//    * chance to 100 %        (many are at 50 or 66 out of the box)
//    * entry points merged (otherwise it matters which side you
//      spawned on - "Customs" or "Boiler Tanks" on Customs)
//    * time windows opened    (MinTime/MaxTime to 0)
//
//  WHY IN ADDITION TO SVM: SVM can almost do this, but not quite.
//    - ChanceExtracts skips exits with a chance of EXACTLY 0; these
//      are "Rock Passage" (Shoreline) and "E6" (Streets).
//    - ExtendedExtracts has hard-wired branches for seven
//      maps. sandbox_high - Ground Zero from level 20, and that is exactly
//      where SandboxAccessLevel is - is missing from it. Its five exits
//      therefore stay tied to the spawn side.
//    - SVM does not touch time windows at all.
//  This mod does not work with map names, but goes over
//  everything. No conflict with SVM: both set the same values
//  in the same direction, whoever runs last wins - the result
//  is identical.
//
//  TRAINS ARE EXCLUDED. Their time window belongs to the arrival of
//  the train; without a train an open exit is useless, it would only be
//  broken. Recognised by the name ("train" or "EXFIL_Train").
//
//  Configurable in config.json (allExtracts) - without a rebuild.
//  allExtracts.exceptions lists the extracts that are left alone;
//  the F12 menu has one switch per extract that edits this list.
//
//  Since 2.6.0 the switches can also be changed while the server
//  runs (F12 menu of the client, EinstellungsRouter.cs). For that
//  the game's own values are remembered once (Merken) and put back
//  before every new run (Umschalten). A raid takes a fresh copy of
//  the map data at its start, so a change counts from the next raid.
// ---------------------------------------------------------------
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace KaansQoL.Server;

internal static class AlleAusgaenge
{
	/// <summary>One exit with the values it had before this mod touched it.</summary>
	private sealed class Urwert
	{
		public Exit Ausgang = null!;
		public double? Chance, ChancePVE, MinTime, MaxTime, MinTimePVE, MaxTimePVE;
		public string? EntryPoints;
	}

	private static readonly object Sperre = new();
	private static List<Urwert>? _ur;

	/// <summary>Remember the untouched values of all exits. Only the first call does something.</summary>
	public static void Merken(LocationTable karten)
	{
		lock (Sperre)
		{
			if (_ur != null) return;
			var ur = new List<Urwert>();
			foreach (var (_, ort) in karten.GetDictionary())
			{
				var liste = ort?.Base?.Exits?.ToList();
				if (liste is null || liste.Count == 0) continue;
				// Keep the list, so that the objects remembered here are the ones the server uses.
				ort!.Base.Exits = liste;
				foreach (var a in liste)
				{
					ur.Add(new Urwert
					{
						Ausgang = a, Chance = a.Chance, ChancePVE = a.ChancePVE, EntryPoints = a.EntryPoints,
						MinTime = a.MinTime, MaxTime = a.MaxTime, MinTimePVE = a.MinTimePVE, MaxTimePVE = a.MaxTimePVE
					});
				}
			}
			_ur = ur;
		}
	}

	/// <summary>Is this extract on the list of the ones that are left alone?</summary>
	public static bool Ausgenommen(AusgangsEinstellungen einst, string? name)
	{
		string n = (name ?? "").Trim();
		return einst.Exceptions != null && einst.Exceptions.Any(x => string.Equals(x?.Trim(), n, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Switch one extract on (opened by this mod) or off (left as in the game). True if that changed something.</summary>
	public static bool AusgangSetzen(AusgangsEinstellungen einst, string name, bool an)
	{
		string n = (name ?? "").Trim();
		if (n.Length == 0) throw new ArgumentException("no extract name");
		lock (Sperre)
		{
			if (_ur != null && !_ur.Any(u => string.Equals((u.Ausgang.Name ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase)))
			{
				throw new ArgumentException("no extract with this name");
			}
		}
		bool war = !Ausgenommen(einst, n);
		if (war == an) return false;
		einst.Exceptions ??= new List<string>();
		if (an) einst.Exceptions.RemoveAll(x => string.Equals(x?.Trim(), n, StringComparison.OrdinalIgnoreCase));
		else einst.Exceptions.Add(n);
		return true;
	}

	/// <summary>The names of all extracts the server knows, each once.</summary>
	public static List<string> Namen()
	{
		lock (Sperre)
		{
			var s = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
			if (_ur != null) foreach (var u in _ur) { string n = (u.Ausgang.Name ?? "").Trim(); if (n.Length > 0) s.Add(n); }
			return s.ToList();
		}
	}

	/// <summary>Put the remembered values back, then apply the settings again (or leave it, if switched off).</summary>
	public static void Umschalten(Action<string> erfolg, Action<string> warnung, LocationTable karten, AusgangsEinstellungen einst)
	{
		lock (Sperre)
		{
			if (_ur == null)
			{
				warnung("[All Extracts] The original values are not known - the change takes effect on the next server start.");
				return;
			}
			foreach (var u in _ur)
			{
				var a = u.Ausgang;
				a.Chance = u.Chance; a.ChancePVE = u.ChancePVE; a.EntryPoints = u.EntryPoints;
				a.MinTime = u.MinTime; a.MaxTime = u.MaxTime; a.MinTimePVE = u.MinTimePVE; a.MaxTimePVE = u.MaxTimePVE;
			}
			if (einst.Enabled)
			{
				Anwenden(erfolg, warnung, karten, einst);
			}
			else
			{
				erfolg($"[All Extracts] Switched off - {_ur.Count} extracts are back at the game's own values.");
			}
		}
	}

	public static void Anwenden(Action<string> erfolg, Action<string> warnung, LocationTable karten, AusgangsEinstellungen einst)
	{
		bool chance = einst.Chance, einstiege = einst.EntryPoints, zeitfenster = einst.TimeWindows;

		int karten_ = 0, ausgaenge = 0;
		int ausgenommen = 0, gesetztChance = 0, gesetztEinstieg = 0, gesetztZeit = 0, zuege = 0;

		foreach (var (name, ort) in karten.GetDictionary())
		{
			var liste = ort?.Base?.Exits?.ToList();
			if (liste is null || liste.Count == 0) continue;
			karten_++;

			// Collect all entry points that occur on this map
			// at all - they form the common
			// set that every exit then gets.
			var alle = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var a in liste)
			{
				foreach (var teil in (a.EntryPoints ?? "").Split(',',
							 StringSplitOptions.RemoveEmptyEntries
							 | StringSplitOptions.TrimEntries))
				{
					alle.Add(teil);
				}
			}
			var vereint = string.Join(",", alle);

			foreach (var a in liste)
			{
				ausgaenge++;
				if (Ausgenommen(einst, a.Name))
				{
					ausgenommen++;
					continue;
				}
				var istZug = (a.Name ?? "").Contains("train",
								 StringComparison.OrdinalIgnoreCase);
				if (istZug) zuege++;

				if (chance && a.Chance is not 100.0)
				{
					a.Chance = 100.0;
					a.ChancePVE = 100.0;
					gesetztChance++;
				}

				if (einstiege && vereint.Length > 0
					&& !string.Equals(a.EntryPoints, vereint,
						   StringComparison.OrdinalIgnoreCase))
				{
					a.EntryPoints = vereint;
					gesetztEinstieg++;
				}

				// Open the time window only for non-trains.
				if (zeitfenster && !istZug
					&& ((a.MinTime ?? 0) != 0 || (a.MaxTime ?? 0) != 0))
				{
					a.MinTime = 0; a.MaxTime = 0;
					a.MinTimePVE = 0; a.MaxTimePVE = 0;
					gesetztZeit++;
				}
			}

			ort!.Base.Exits = liste;
		}

		if (ausgaenge == 0)
		{
			warnung("[All Extracts] No extracts found - "
					+ "has the database changed?");
			return;
		}

		erfolg($"[All Extracts] {ausgaenge} extracts on {karten_} maps: "
					   + $"chance {gesetztChance}, entry points {gesetztEinstieg}, "
					   + $"time windows {gesetztZeit} (trains excluded: {zuege}, unchanged by exception list: {ausgenommen}).");
	}
}
