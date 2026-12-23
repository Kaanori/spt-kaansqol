// ---------------------------------------------------------------
//  Simulated variable state during a conversation.
//
//  Mimics BaseTraderDialogController.GetVariableValue/SetVariableValue
//  without touching the real state:
//      read:  dialog variables -> session -> profile
//      set: always dialog, from "Sitzung" also session, with "Profil"
//              additionally profile
//  Everything written ends up in own overlays; the real
//  values are only queried through the three read functions.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;

namespace KaansQoL.GespraechsFolgen.Kern
{
	public sealed class DialogStand
	{
		private readonly Func<string, int?> _echtDialog;
		private readonly Func<string, int?> _echtSitzung;
		private readonly Func<string, int> _echtProfil;

		private readonly Dictionary<string, int> _dialog = new Dictionary<string, int>();
		private readonly Dictionary<string, int> _sitzung = new Dictionary<string, int>();
		private readonly Dictionary<string, int> _profil = new Dictionary<string, int>();
		private bool _dialogGeleert;

		private readonly Dictionary<string, int> _zufall = new Dictionary<string, int>();
		private readonly Random _wuerfel = new Random();

		public VariablenGruppen Gruppen;

		// Has a random trigger been evaluated anywhere?
		public bool Zufall { get; private set; }

		// Only the profile changes count for quest conditions.
		public IReadOnlyDictionary<string, int> ProfilAenderungen => _profil;

		public DialogStand(Func<string, int?> echtDialog, Func<string, int?> echtSitzung, Func<string, int> echtProfil)
		{
			_echtDialog = echtDialog;
			_echtSitzung = echtSitzung;
			_echtProfil = echtProfil ?? (_ => 0);
		}

		public int Lies(string id)
		{
			if (id == null)
				return 0;
			if (_dialog.TryGetValue(id, out var w))
				return w;
			if (!_dialogGeleert && _echtDialog != null)
			{
				var e = _echtDialog(id);
				if (e.HasValue)
					return e.Value;
			}
			if (_sitzung.TryGetValue(id, out w))
				return w;
			if (_echtSitzung != null)
			{
				var e = _echtSitzung(id);
				if (e.HasValue)
					return e.Value;
			}
			return LiesProfil(id);
		}

		public int LiesProfil(string id)
		{
			return _profil.TryGetValue(id, out var w) ? w : _echtProfil(id);
		}

		public void Setze(string id, int wert, Speicher ort)
		{
			if (id == null)
				return;
			_dialog[id] = wert;
			if (ort == Speicher.Dialog)
				return;
			_sitzung[id] = wert;
			if (ort != Speicher.Profil)
				return;
			_profil[id] = wert;
			// VisitAPI recalculates group variables (sum of their members)
			// on every profile change - the same here.
			Gruppen?.Nachrechnen(id, LiesProfil, (g, s) => _profil[g] = s);
		}

		// Switch to a DIFFERENT dialog: the game then clears the
		// dialog variables (ClearTempData) - the real ones too.
		public void DialogLeeren()
		{
			_dialog.Clear();
			_dialogGeleert = true;
		}

		// Random trigger: one value per variable name, as in the game.
		public int Zufallswert(string name, uint max)
		{
			Zufall = true;
			var schluessel = name ?? "";
			if (!_zufall.TryGetValue(schluessel, out var w))
			{
				w = _wuerfel.Next(0, (int)Math.Min(int.MaxValue - 1, max) + 1);
				_zufall[schluessel] = w;
			}
			return w;
		}
	}

	// Group variables from /visitapi/variable/groups: value = sum of the members.
	public sealed class VariablenGruppen
	{
		private readonly Dictionary<string, List<string>> _mitglieder = new Dictionary<string, List<string>>();
		private readonly Dictionary<string, List<string>> _gruppenVon = new Dictionary<string, List<string>>();

		public int Anzahl => _mitglieder.Count;

		public void Hinzufuegen(string gruppe, List<string> mitglieder)
		{
			if (string.IsNullOrEmpty(gruppe) || mitglieder == null || mitglieder.Count == 0)
				return;
			_mitglieder[gruppe] = mitglieder;
			foreach (var m in mitglieder)
			{
				if (!_gruppenVon.TryGetValue(m, out var l))
					_gruppenVon[m] = l = new List<string>();
				if (!l.Contains(gruppe))
					l.Add(gruppe);
			}
		}

		public void Nachrechnen(string geaendert, Func<string, int> lies, Action<string, int> setze, int tiefe = 0)
		{
			// Protection against groups that contain each other
			if (tiefe > 8 || !_gruppenVon.TryGetValue(geaendert, out var gruppen))
				return;
			foreach (var g in gruppen)
			{
				var summe = 0;
				foreach (var m in _mitglieder[g])
					summe += lies(m);
				if (lies(g) != summe)
				{
					setze(g, summe);
					// Groups can themselves be members of a group
					Nachrechnen(g, lies, setze, tiefe + 1);
				}
			}
		}
	}
}
