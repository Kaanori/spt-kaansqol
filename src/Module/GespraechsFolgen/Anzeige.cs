// ---------------------------------------------------------------
//  Hooks into the reply rows of the conversation window.
//
//  The game builds every reply via TraderDialogWindowOptionRow.Show
//  (called from TraderDialogWindow.AssembleRows). Show sets the text
//  anew each time - we append our lines in the postfix (Inline) or
//  only a marker [!]/[+] with details on hover (Tooltip).
//
//  Calculated once per displayed choice for ALL replies,
//  so that "Keine Aufgabenfolgen" (grey) only appears if another
//  reply of the same choice really has consequences. Otherwise it would
//  show under every trading or chit-chat reply.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.Dialogs;
using EFT.UI;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;
using KaansQoL.GespraechsFolgen.Kern;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KaansQoL.GespraechsFolgen
{
	internal static class Anzeige
	{
		internal class ZeilenPatch : ModulePatch
		{
			protected override MethodBase GetTargetMethod()
			{
				return AccessTools.Method(typeof(TraderDialogWindowOptionRow), nameof(TraderDialogWindowOptionRow.Show));
			}

			[PatchPostfix]
			private static void Postfix(TraderDialogWindowOptionRow __instance, BaseTraderDialogLine line)
			{
				try
				{
					Zeigen(__instance, line);
				}
				catch (Exception e)
				{
					if (!_fehlerGemeldet)
					{
						_fehlerGemeldet = true;
						Plugin.Log.LogWarning("Preview failed (shown once): " + e);
					}
				}
			}
		}

		private static bool _fehlerGemeldet;

		// Cache for the currently displayed choice
		private static BaseTraderDialog _dialog;
		private static int _stand = -1;
		private static readonly Dictionary<BaseTraderDialogLine, Vorschau> _vorschau = new Dictionary<BaseTraderDialogLine, Vorschau>();
		private static bool _irgendwas;

		private static void Zeigen(TraderDialogWindowOptionRow zeile, BaseTraderDialogLine line)
		{
			var hinweis = zeile.GetComponent<FolgenHinweis>();
			hinweis?.Setzen(null);

			if (!Modul.Eingeschaltet.Value || line == null || line.DialogSide != EDialogSide.Player || zeile._text == null)
				return;
			var dc = line.Context?.TryCast<BaseTraderDialogController>();
			if (dc == null || dc.CurrentDialog == null)
				return;

			var opt = Modul.Optionen();
			var vorschau = Holen(dc, line, opt);
			if (vorschau == null)
				return;

			var zeilen = Darstellung.Zeilen(vorschau, opt, Namen.Quest, Namen.Bedingung, grauWennLeer: _irgendwas);
			if (zeilen.Count == 0)
				return;

			if (Modul.Art.Value == Anzeigeart.Inline)
			{
				zeile._text.text += "\n<size=78%>" + string.Join("\n", zeilen) + "</size>";
				return;
			}

			// Tooltip: only a marker behind the reply
			var kennz = vorschau.HatFehlschlag ? Darstellung.Farbe(Darstellung.Rot, " [!]")
				: vorschau.HatPositives ? Darstellung.Farbe(Darstellung.Gruen, " [+]")
				: Darstellung.Farbe(Darstellung.Grau, " [-]");
			zeile._text.text += kennz;
			if (hinweis == null)
				hinweis = zeile.gameObject.AddComponent<FolgenHinweis>();
			hinweis.Setzen(string.Join("\n", zeilen));
		}

		private static Vorschau Holen(BaseTraderDialogController dc, BaseTraderDialogLine line, Anzeigeoptionen opt)
		{
			var dialog = dc.CurrentDialog;
			var stand = Daten.Stand * 1000 + Modul.EinstellungsStand;
			if (dialog != _dialog || stand != _stand)
			{
				_dialog = dialog;
				_stand = stand;
				_vorschau.Clear();
				_irgendwas = false;
				var antworten = dialog.Lines?.ToManagedList().Where(l => l != null && l.DialogSide == EDialogSide.Player).ToList()
				                ?? new List<BaseTraderDialogLine>();
				foreach (var a in antworten)
				{
					var v = Rechnen(dc, a, opt);
					_vorschau[a] = v;
					if (v != null && !v.Leer)
						_irgendwas = true;
				}
			}
			if (_vorschau.TryGetValue(line, out var gemerkt))
				return gemerkt;
			// Row does not belong to the current choice (should not happen)
			return Rechnen(dc, line, opt);
		}

		private static Vorschau Rechnen(BaseTraderDialogController dc, BaseTraderDialogLine line, Anzeigeoptionen opt)
		{
			var kontext = (IDialogContext)dc.Cast<IDialogContext>();
			var profil = kontext.Profile;
			if (profil == null || line.Template == null)
				return null;

			// Shadow state: reads the real state, writes only into itself
			var lokal = dc._localSaveStates;
			var global = dc._globalSaveStates;
			var stand = new DialogStand(
				id => Wandler.Mongo(id) is MongoID m && lokal.TryGetValue(m, out var v) ? v : (int?)null,
				id => Wandler.Mongo(id) is MongoID m && global.TryGetValue(m, out var v) ? v : (int?)null,
				id => Wandler.Mongo(id) is MongoID m ? profil.ProfileVariables.GetVariableValue(m) : 0)
			{
				Gruppen = Daten.Gruppen,
			};
			var sim = new SimKontext(kontext, stand);
			var quelle = new SpielQuelle(sim);
			// The chosen row with ITS actions (for embedded quest
			// conversations the game adds another dialogue switch).
			var gewaehlt = new SpielZeile(line.Template, Wandler.Aktionen(line.Actions), sim);

			var erg = DialogSimulator.Simuliere(quelle, dc.CurrentDialog.Id.ToString(), gewaehlt, stand);

			var qc = kontext.QuestController;
			var welt = new SpielWelt(profil, qc, Daten.Quests(qc), Daten.Gruppen);
			var folgen = FolgenRechner.Berechne(welt, erg.ProfilAenderungen, erg.QuestAktionen, opt.MaxTiefe);
			return Darstellung.Filtern(folgen, erg.Zufall, opt, welt.Versteckt, Namen.Vorhanden);
		}
	}

	// Tooltip on hover. Own small component instead of
	// HoverTooltipArea: that one fetches the tooltip already in Awake and
	// throws if ItemUiContext is missing at that moment.
	internal sealed class FolgenHinweis : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
	{
		// IL2CPP: ClassInjector registers the pointer interfaces from the C# declaration
		// (registered in Modul.Apply) - Unity then finds them as before.
		public FolgenHinweis(IntPtr pointer) : base(pointer) { }

		private string _text;
		private bool _offen;

		public void Setzen(string text)
		{
			_text = text;
			if (_offen)
				Schliessen();
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			if (string.IsNullOrEmpty(_text) || !Modul.Eingeschaltet.Value)
				return;
			try
			{
				var tooltip = ItemUiContext.Instance?.Tooltip;
				if (tooltip == null)
					return;
				tooltip.Show(_text, new Il2CppSystem.Nullable<Vector2>(), 0f, new Il2CppSystem.Nullable<float>());
				_offen = true;
			}
			catch
			{
				_offen = false;
			}
		}

		public void OnPointerExit(PointerEventData eventData) => Schliessen();

		public void OnPointerClick(PointerEventData eventData) => Schliessen();

		private void OnDisable() => Schliessen();

		private void Schliessen()
		{
			if (!_offen)
				return;
			_offen = false;
			try
			{
				ItemUiContext.Instance?.Tooltip?.Close();
			}
			catch
			{
				// whatever
			}
		}
	}
}
