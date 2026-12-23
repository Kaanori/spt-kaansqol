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
// ---------------------------------------------------------------
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace KaansQoL.Server;

internal static class AlleAusgaenge
{
	public static void Anwenden(ISptLogger<KaansQoLServer> logger, LocationTable karten, AusgangsEinstellungen einst)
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
				if (einst.Exceptions != null && einst.Exceptions.Any(x => string.Equals(x?.Trim(), a.Name, StringComparison.OrdinalIgnoreCase)))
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
			logger.Warning("[All Extracts] No extracts found - "
						   + "has the database changed?");
			return;
		}

		logger.Success($"[All Extracts] {ausgaenge} extracts on {karten_} maps: "
					   + $"chance {gesetztChance}, entry points {gesetztEinstieg}, "
					   + $"time windows {gesetztZeit} (trains excluded: {zuege}, unchanged by exception list: {ausgenommen}).");
	}
}
