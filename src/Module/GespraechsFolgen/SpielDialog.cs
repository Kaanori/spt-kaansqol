// ---------------------------------------------------------------
//  Bridge from the core to the real game types (EFT.Dialogs).
//
//  - SpielQuelle/SpielVorlage/SpielZeile: dialogue templates from DialogStorage
//  - SimKontext: an IDialogContext that redirects variables and random to
//    the shadow state and asks the real conversation for everything else
//    (quests, inventory, trader). That way the game's
//    trigger conditions (VariableValue, QuestStatus,
//    HasItemForHandover ...) can be evaluated unchanged.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;
using EFT;
using EFT.Dialogs;
using EFT.InventoryLogic;
using EFT.Quests;
using KaansQoL.GespraechsFolgen.Kern;

namespace KaansQoL.GespraechsFolgen
{
	// IL2CPP: the game's conditions need a real IL2CPP object with
	// IDialogContext (+ ISaveStateStorage) - hence an injected class.
	// ClassInjector registers the interfaces from the C# declaration.
	internal sealed class SimKontext : Il2CppSystem.Object, IDialogContext
	{
		private readonly IDialogContext _echt;
		public DialogStand Stand;

		public SimKontext(IntPtr pointer) : base(pointer) { }

		public SimKontext(IDialogContext echt, DialogStand stand)
			: base(ClassInjector.DerivedConstructorPointer<SimKontext>())
		{
			ClassInjector.DerivedConstructorBody(this);
			_echt = echt;
			Stand = stand;
			_zufallsgruppe = echt.SelectedRandomGroup;
		}

		public Profile Profile => _echt.Profile;
		public Il2CppSystem.Collections.Generic.Dictionary<MongoID, Profile.TraderInfo> TradersInfo => _echt.TradersInfo;
		public Il2CppSystem.Collections.Generic.IReadOnlyDictionary<MongoID, TaskConditionCounter> TaskConditionCounters => _echt.TaskConditionCounters;
		public Il2CppSystem.Collections.Generic.IEnumerable<QuestStatusData> QuestsData => _echt.QuestsData;
		public Il2CppSystem.Collections.Generic.IReadOnlyDictionary<ETraderServiceType, GlobalConfiguration.ServiceData> ServicesData => _echt.ServicesData;
		public QuestController QuestController => _echt.QuestController;
		public InventoryController InventoryController => _echt.InventoryController;
		public Profile.TraderInfo Trader => _echt.Trader;
		public ETraderServiceType SelectedServiceType => _echt.SelectedServiceType;
		public string SelectedSubServiceId => _echt.SelectedSubServiceId;
		public BaseTraderDialog CurrentDialog => _echt.CurrentDialog;
		// Own copy: the simulation must not change the real dialogue.
		private int _zufallsgruppe;
		public int SelectedRandomGroup { get => _zufallsgruppe; set => _zufallsgruppe = value; }

		// Simulation: no conversation window that would need to be locked
		public void add_OnBlockDialog(Il2CppSystem.Action<bool> value) { }
		public void remove_OnBlockDialog(Il2CppSystem.Action<bool> value) { }
		public void SelectSubService(DialogSelectSubServiceAction selectSubServiceAction) { }
		public void ClearTempData() { }

		public int GetVariableValue(MongoID variableId) => Stand.Lies(variableId.ToString());

		public void SetVariableValue(DialogSetVariableAction.SaveStateData saveData)
		{
			if (saveData != null)
				Stand.Setze(saveData.VariableId.ToString(), saveData.Value, Wandler.Ort(saveData.Storage));
		}

		public int GetRandomValue(RandomLineCondition condition) =>
			Stand.Zufallswert(condition?.VariableName?.ToString(), condition?.MaxValue ?? 0);
	}

	internal sealed class SpielZeile : IZeile
	{
		private readonly DialogLineTemplate _vorlage;
		private readonly SimKontext _kontext;

		public SpielZeile(DialogLineTemplate vorlage, IReadOnlyList<Aktion> aktionen, SimKontext kontext)
		{
			_vorlage = vorlage;
			_kontext = kontext;
			Aktionen = aktionen;
			Id = vorlage.Id.ToString();
			Seite = vorlage.DialogSide == EDialogSide.Npc ? Kern.Seite.Npc : Kern.Seite.Spieler;
		}

		public string Id { get; }
		public Seite Seite { get; }
		public IReadOnlyList<Aktion> Aktionen { get; }

		public bool Ausloeser(DialogStand stand)
		{
			var t = _vorlage.Trigger;
			if (t == null)
				return true;
			try
			{
				_kontext.Stand = stand;
				return t.Test(_kontext);
			}
			catch
			{
				return false;   // better one row too few than a crash
			}
		}
	}

	internal sealed class SpielVorlage : IDialogVorlage
	{
		private readonly TraderDialogTemplate _t;

		public SpielVorlage(TraderDialogTemplate t, SimKontext kontext)
		{
			_t = t;
			Id = t.Id.ToString();
			HauptVariable = t.MainVariable.ToString();
			var zeilen = new List<IZeile>();
			var linien = t.Lines;
			if (linien != null)
				foreach (var l in linien.Cast<Il2CppSystem.Collections.Generic.IEnumerable<DialogLineTemplate>>().ToManagedList())
					if (l != null)
						zeilen.Add(new SpielZeile(l, Wandler.AktionenGemerkt(l), kontext));
			Zeilen = zeilen;
		}

		public string Id { get; }
		public string HauptVariable { get; }
		public IReadOnlyList<IZeile> Zeilen { get; }

		public int StartWert(string startPunkt)
		{
			try
			{
				var id = Wandler.Mongo(startPunkt);
				return id != null ? _t.GetStartVariableValue(id) : 0;
			}
			catch
			{
				return 0;
			}
		}
	}

	internal sealed class SpielQuelle : IDialogQuelle
	{
		private readonly SimKontext _kontext;
		private readonly Dictionary<string, SpielVorlage> _gebaut = new Dictionary<string, SpielVorlage>();

		public SpielQuelle(SimKontext kontext)
		{
			_kontext = kontext;
		}

		public IDialogVorlage Vorlage(string dialogId)
		{
			if (dialogId == null)
				return null;
			if (_gebaut.TryGetValue(dialogId, out var v))
				return v;
			var id = Wandler.Mongo(dialogId);
			if (id == null || DialogStorage.Instance == null || !DialogStorage.Instance.TryGetTemplate(id, out var t) || t == null)
				return null;
			v = new SpielVorlage(t, _kontext);
			_gebaut[dialogId] = v;
			return v;
		}
	}

	internal static class Wandler
	{
		private static readonly Dictionary<string, MongoID> _ids = new Dictionary<string, MongoID>(StringComparer.Ordinal);

		// Template rows from DialogStorage live for the whole game ->
		// remember their converted actions.
		private static readonly Dictionary<DialogLineTemplate, IReadOnlyList<Aktion>> _aktionen =
			new Dictionary<DialogLineTemplate, IReadOnlyList<Aktion>>();

		public static MongoID Mongo(string s)
		{
			if (string.IsNullOrEmpty(s))
				return null;
			lock (_ids)
			{
				if (_ids.TryGetValue(s, out var m))
					return m;
				try
				{
					m = new MongoID(s);
				}
				catch
				{
					m = null;
				}
				_ids[s] = m;
				return m;
			}
		}

		public static Speicher Ort(DialogLineTemplate.ESaveStateType t)
		{
			switch (t)
			{
				case DialogLineTemplate.ESaveStateType.Profile: return Speicher.Profil;
				case DialogLineTemplate.ESaveStateType.Session: return Speicher.Sitzung;
				default: return Speicher.Dialog;
			}
		}

		public static IReadOnlyList<Aktion> AktionenGemerkt(DialogLineTemplate l)
		{
			if (_aktionen.TryGetValue(l, out var a))
				return a;
			a = Aktionen(l.Actions);
			_aktionen[l] = a;
			return a;
		}

		public static List<Aktion> Aktionen(Il2CppSystem.Collections.Generic.IReadOnlyList<DialogAction> liste)
		{
			var erg = new List<Aktion>();
			if (liste == null)
				return erg;
			foreach (var a in liste.Cast<Il2CppSystem.Collections.Generic.IEnumerable<DialogAction>>().ToManagedList())
			{
				if (a == null)
					continue;
				// IL2CPP: the list returns the base type - real class via TryCast
				DialogSetVariableAction s;
				DialogSwitchDialogAction w;
				DialogAcceptQuestAction q;
				DialogFinishQuestAction f;
				DialogHandoverItemAction h;
				if ((s = a.TryCast<DialogSetVariableAction>()) != null && s.Variable != null)
					erg.Add(new SetzeVariable { Id = s.Variable.VariableId.ToString(), Wert = s.Variable.Value, Ort = Ort(s.Variable.Storage) });
				else if ((w = a.TryCast<DialogSwitchDialogAction>()) != null)
					erg.Add(new WechsleDialog { DialogId = w.DialogId.ToString(), StartPunkt = Text(w.SplitterId) });
				else if (a.TryCast<DialogQuitAction>() != null
				         || a.TryCast<DialogTradingScreenAction>() != null
				         || a.TryCast<DialogQuestsScreenAction>() != null)
					erg.Add(new Beenden());
				else if ((q = a.TryCast<DialogAcceptQuestAction>()) != null)
					erg.Add(new NimmQuestAn { QuestId = q.QuestId });
				else if ((f = a.TryCast<DialogFinishQuestAction>()) != null)
					erg.Add(new SchliesseQuestAb { QuestId = f.QuestId });
				else if ((h = a.TryCast<DialogHandoverItemAction>()) != null)
					erg.Add(new GibAb { QuestId = h.QuestId, BedingungId = Text(h.ConditionId), Teilweise = h.PartialHandover });
			}
			return erg;
		}

		private static string Text(Il2CppSystem.Nullable<MongoID> id) =>
			id != null && id.HasValue ? id.Value.ToString() : null;
	}
}
