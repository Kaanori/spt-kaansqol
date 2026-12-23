// ---------------------------------------------------------------
//  Core model of the dialogue consequences.
//
//  Deliberately WITHOUT reference to game types (EFT, Unity): the same core
//  runs in the game and in the test program under Test/, which reads the story
//  files directly. That way the prediction can be checked offline.
// ---------------------------------------------------------------
using System.Collections.Generic;

namespace KaansQoL.GespraechsFolgen.Kern
{
	public enum Seite { Spieler, Npc }

	// Where a set variable ends up - like ESaveStateType in the game:
	// Dialog = only this conversation, Sitzung = until the game ends,
	// Profil = permanent (only THESE are seen by the quest conditions).
	public enum Speicher { Dialog, Sitzung, Profil }

	// Same numbers as EQuestStatus in the game and QuestStatusEnum in the server.
	public enum QStatus
	{
		Gesperrt = 0, Verfuegbar = 1, Gestartet = 2, Abgabebereit = 3, Erfolg = 4,
		Fehlschlag = 5, FehlschlagNeustart = 6, AlsFehlschlag = 7, Abgelaufen = 8, SpaeterVerfuegbar = 9
	}

	// ---- Actions of a conversation row (only those that count for consequences) ----
	public abstract class Aktion { }

	public sealed class SetzeVariable : Aktion
	{
		public string Id;
		public int Wert;
		public Speicher Ort;
	}

	public sealed class WechsleDialog : Aktion
	{
		public string DialogId;
		public string StartPunkt;   // can be null
	}

	// Conversation ends (quit, trade, quest list)
	public sealed class Beenden : Aktion { }

	public sealed class NimmQuestAn : Aktion { public string QuestId; }

	public sealed class SchliesseQuestAb : Aktion { public string QuestId; }

	public sealed class GibAb : Aktion
	{
		public string QuestId;
		public string BedingungId;
		public bool Teilweise;
	}

	// ---- Conversation data ----
	public interface IZeile
	{
		string Id { get; }
		Seite Seite { get; }
		IReadOnlyList<Aktion> Aktionen { get; }
		// Check the row's triggers against the simulated state.
		bool Ausloeser(DialogStand stand);
	}

	public interface IDialogVorlage
	{
		string Id { get; }
		string HauptVariable { get; }
		IReadOnlyList<IZeile> Zeilen { get; }
		int StartWert(string startPunkt);
	}

	public interface IDialogQuelle
	{
		// null if the dialog is unknown
		IDialogVorlage Vorlage(string dialogId);
	}

	// ---- Quests ----
	public sealed class Bedingung
	{
		public string Id;
		public string Typ;                       // conditionType
		public List<string> Ziele = new List<string>();
		public double Wert;
		public string Vergleich = ">=";
		public List<int> Status = new List<int>();
		public bool Notwendig = true;
	}

	public sealed class QuestInfo
	{
		public string Id;
		public string Haendler;
		public List<Bedingung> Start = new List<Bedingung>();
		public List<Bedingung> Ziel = new List<Bedingung>();
		public List<Bedingung> Fehlschlag = new List<Bedingung>();

		// From the VisitAPI flags (/visitapi/quest/flags)
		public bool AutoStart;
		public bool AutoAbschluss;
		public bool Kapitel;
		public bool Versteckt;
		public List<string> StartNach = new List<string>();   // "startAfter": starts as soon as ONE of them is done
		// "setVariables": status ("Started"/"Success"/"Fail") -> variable -> value
		public Dictionary<string, Dictionary<string, int>> SetztVariablen =
			new Dictionary<string, Dictionary<string, int>>();
	}

	public interface IWelt
	{
		IEnumerable<QuestInfo> Quests { get; }
		QStatus Status(string questId);
		bool BedingungErledigt(string questId, string bedingungId);
		int Variable(string id);                       // Profile variable, state NOW
		int Level { get; }
		double? HaendlerWert(string typ, string haendlerId);   // TraderLoyalty / TraderStanding
		VariablenGruppen Gruppen { get; }
	}
}
