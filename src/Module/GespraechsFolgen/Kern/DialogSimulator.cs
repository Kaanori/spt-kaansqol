// ---------------------------------------------------------------
//  Plays a conversation onwards "in its head" from the chosen reply.
//
//  Replica of EFT (Assembly-CSharp, namespace EFT.Dialogs):
//    BaseTraderDialogController.SetDialogProgress  - execute the row's
//        actions, remember SwitchDialog, Quit ends
//    BaseTraderDialogController.method_0           - build new dialog,
//        the starting point sets the main variable
//    BaseTraderDialogController.SetCurrentDialog   - different dialog =>
//        clear dialog variables (ClearTempData)
//    DynamicTraderDialog constructor               - filter rows: all
//        with a true trigger, but only the FIRST NPC row
//    ClientDialogController.ExecuteLine            - if there is an NPC row
//        among them, the trader immediately speaks the first row next
//
//  The simulation runs until a real choice comes again (at least
//  two replies) or the conversation ends. If there is only ONE reply,
//  it follows it - the consequences of this forced reply belong to the
//  previous choice.
// ---------------------------------------------------------------
using System.Collections.Generic;

namespace KaansQoL.GespraechsFolgen.Kern
{
	public sealed class SimErgebnis
	{
		public readonly List<Aktion> QuestAktionen = new List<Aktion>();
		public Dictionary<string, int> ProfilAenderungen = new Dictionary<string, int>();
		public bool Zufall;
		public int Schritte;
		public int Pflichtantworten;
		public bool Abgebrochen;   // Step limit reached (loop in the conversation?)
	}

	public static class DialogSimulator
	{
		public const int MaxSchritte = 60;

		public static SimErgebnis Simuliere(IDialogQuelle quelle, string dialogId, IZeile gewaehlt,
			DialogStand stand, bool pflichtantwortenFolgen = true)
		{
			var erg = new SimErgebnis();
			var aktuell = dialogId;
			var zeile = gewaehlt;

			while (zeile != null)
			{
				if (erg.Schritte >= MaxSchritte)
				{
					erg.Abgebrochen = true;
					break;
				}
				erg.Schritte++;

				var ziel = aktuell;
				string startPunkt = null;
				var ende = false;
				foreach (var a in zeile.Aktionen)
				{
					switch (a)
					{
						case WechsleDialog w:
							ziel = w.DialogId;
							startPunkt = w.StartPunkt;
							break;
						case SetzeVariable s:
							stand.Setze(s.Id, s.Wert, s.Ort);
							break;
						case Beenden _:
							ende = true;
							break;
						default:
							erg.QuestAktionen.Add(a);
							break;
					}
				}

				zeile = null;
				if (ende)
					break;

				var vorlage = quelle.Vorlage(ziel);
				if (vorlage == null)
					break;
				if (startPunkt != null)
					stand.Setze(vorlage.HauptVariable, vorlage.StartWert(startPunkt), Speicher.Dialog);

				var zeilen = Aufbauen(vorlage, stand);
				// Order as in the game: first build rows, then (on a
				// different dialog) clear the dialog variables.
				if (ziel != aktuell)
					stand.DialogLeeren();
				aktuell = ziel;

				if (zeilen.Count == 0)
					break;   // Game would build a "Back" replacement row

				var npc = false;
				foreach (var z in zeilen)
					if (z.Seite == Seite.Npc)
						npc = true;

				if (npc)
				{
					zeile = zeilen[0];   // like LastNpcLine = Lines.FirstOrDefault()
					continue;
				}
				if (pflichtantwortenFolgen && zeilen.Count == 1)
				{
					erg.Pflichtantworten++;
					zeile = zeilen[0];
				}
			}

			erg.Zufall = stand.Zufall;
			foreach (var kv in stand.ProfilAenderungen)
				erg.ProfilAenderungen[kv.Key] = kv.Value;
			return erg;
		}

		// Replica of the row filter in the DynamicTraderDialog constructor.
		public static List<IZeile> Aufbauen(IDialogVorlage vorlage, DialogStand stand)
		{
			var liste = new List<IZeile>();
			var npc = false;
			foreach (var z in vorlage.Zeilen)
			{
				if (z.Seite == Seite.Npc && npc)
					continue;
				if (!z.Ausloeser(stand))
					continue;
				if (z.Seite == Seite.Npc)
					npc = true;
				liste.Add(z);
			}
			return liste;
		}
	}
}
