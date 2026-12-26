// ---------------------------------------------------------------
//  Auto run
//
//  Two quick taps on W - and the character keeps walking
//  forward as if W stayed held down. A press of one of the
//  cancel keys (out of the box W, A, S, D, space) ends it
//  immediately. Mouse and all other keys do not interfere.
//
//  WHERE THE LEVER IS: in EFT, keyboard and mouse do not go
//  directly to the character. The InputManager collects them every
//  frame into a float[] with seven axes (EAxis: MoveX, MoveY,
//  TurnX, TurnY, LookX, LookY, LeanX) and sends this array
//  through
//
//      GamePlayerOwner.TranslateAxes(ref float[] axes)
//        -> PlayerOwner.TranslateAxes
//          -> _moveInputTranslator.TranslateAxes
//            -> Player.Move(Vector2)
//
//  axes[1] is MoveY: +1 means "W pressed", -1 "S pressed".
//  We hook in with a prefix BEFORE this method and write
//  a 1 there. From then on the rest of the game is none the wiser -
//  stamina, footstep sounds, animation, inertia, everything runs
//  as with a real key press. Because only axes[1] is touched,
//  mouse, looking around, leaning and strafing stay untouched.
//
//  DELIBERATELY NOT PATCHING Player.Move(): that is the
//  more obvious spot, but it sits BEHIND the translator.
//  The speed level (mouse wheel), the pace step and the
//  forward check IsForwardInputDirection have by then already been
//  calculated there from the old direction - the result would be a
//  character that walks, but whose state machine does not
//  notice it.
//
//  THREE WAYS TO CANCEL, because an endless walk you cannot get
//  rid of is more dangerous than none:
//   1. Any key from the cancel list.
//   2. A starter key again.
//   3. Death, raid end or leaving the map.
//
//  Configurable under F12 -> Auto-Laufen, also the keys there
//  via "+ Taste hinzufuegen".
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace KaansQoL.AutoLaufen
{
	// How the starter keys should behave.
	// (Former names in the old cfg: Umschalten / Halten - the migration converts them.)
	public enum StartMode
	{
		// Press once = on, press again = off.
		Toggle,
		// Only runs while the key is held.
		Hold
	}

	internal sealed class AutoLaufenModule : QolModule
	{
		public override string Id => "AutoLaufen";

		public override string Section => "01 Auto Run";

		public override string Beschreibung =>
			"Double-tap W (or press a start key) and the character keeps walking forward until you press a stop key. "
			+ "Off: the module stays silent, no key does anything.";

		public override string AlteGuid => "com.kaan.autolaufen";

		public override string AlterName => "AutoLaufen";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("1. Allgemein", "Weiterlaufen mit offenem Inventar", "Keep running with inventory open"),
			new MigRow("2. Starten", "Startertasten", "Start keys"),
			new MigRow("2. Starten", "Doppeltipp verwenden", "Use double tap"),
			new MigRow("2. Starten", "Doppeltipptasten", "Double-tap keys"),
			new MigRow("2. Starten", "Doppeltipp-Zeitfenster", "Double-tap window (s)"),
			new MigRow("2. Starten", "Betriebsart der Startertasten", "Start key mode"),
			new MigRow("3. Stoppen", "Abbruchtasten", "Stop keys"),
			new MigRow("4. Verhalten", "Dauerhaft sprinten", "Sprint continuously"),
			new MigRow("5. Anzeige", "Hinweis einblenden", "Show hint"),
			new MigRow("6. Diagnose", "Protokoll", "Write log")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;

			Modul.ImInventarWeiterlaufen = Cfg.Bind(cfg, s, "Keep running with inventory open", true,
				"On: the auto run keeps going while the inventory is open.\n"
				+ "Only applies to the auto run - without it the inventory stops you as usual.\n"
				+ "You do not steer while it is open: the mouse belongs to the inventory.");

			Modul.Startertasten = Cfg.Bind(cfg, s, "Start keys", "Home",
				"Each of these keys switches the auto run on and off.\n"
				+ "Use \"+ Add key\" to record a new one - keyboard or mouse button. If you hold\n"
				+ "Ctrl, Alt or Shift while recording, it becomes a combination.\n"
				+ "Default: Home, which Tarkov does not use itself.",
				tastenZeichner: Modul.ListeZeichnen);

			Modul.DoppeltippAn = Cfg.Bind(cfg, s, "Use double tap", true,
				"On: two quick taps on a double-tap key start the auto run.\n"
				+ "Off: only the start keys start it.");

			Modul.Doppeltipptasten = Cfg.Bind(cfg, s, "Double-tap keys", "W",
				"These keys start the auto run when you tap them twice in quick succession.\n"
				+ "Default W - the key you walk forward with anyway.",
				tastenZeichner: Modul.ListeZeichnen);

			Modul.DoppeltippFenster = Cfg.Bind(cfg, s, "Double-tap window (s)", 0.35f,
				"How many seconds the two taps may be apart at most. Smaller = you have to\n"
				+ "tap faster, but it triggers by accident less often. Larger = the opposite.",
				new AcceptableValueRange<float>(0.1f, 1f));

			Modul.Betriebsart = Cfg.Bind(cfg, s, "Start key mode", StartMode.Toggle,
				"Toggle: press once = runs, press again = stop.\n"
				+ "Hold: runs only while the key is held. The double tap always works as a\n"
				+ "toggle, regardless of this setting.");

			Modul.Abbruchtasten = Cfg.Bind(cfg, s, "Stop keys", "W, A, S, D, Space",
				"These keys end the auto run immediately. EVERYTHING not in the list leaves it\n"
				+ "alone - mouse, looking around, reloading, leaning and switching weapons all\n"
				+ "keep working.\n"
				+ "Record with \"+ Add key\", remove with X.\n"
				+ "Empty list = only the start keys end the run.",
				tastenZeichner: Modul.ListeZeichnen);

			Modul.Sprinten = Cfg.Bind(cfg, s, "Sprint continuously", false,
				"On: the character sprints instead of walking. Careful, this drains stamina;\n"
				+ "when it is empty the game falls back to walking and the module turns the\n"
				+ "sprint on again as soon as possible - which stutters noticeably. Off by default.");

			Modul.HinweisZeigen = Cfg.Bind(cfg, s, "Show hint", true,
				"Shows \"Auto run\" at the top left while it is running. Without the hint it is\n"
				+ "easy to forget that it is still on.");

			Modul.Protokoll = Cfg.Bind(cfg, s, "Write log", false,
				"Writes every on and off with its trigger to the BepInEx console.\n"
				+ "Helpful if the run stops too early and you want to know which key was to blame.");
		}

		public override void Apply()
		{
			Aktivieren(new AchsenPatch());
			Aktivieren(new BildschirmPatch());
		}

		public override void Entfernt()
		{
			Modul.Laeuft = false;
		}

		public override void Tick()
		{
			Modul.Update();
		}

		public override void Gui()
		{
			Modul.OnGUI();
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> ImInventarWeiterlaufen;

		internal static ConfigEntry<string> Startertasten;

		internal static ConfigEntry<bool> DoppeltippAn;

		internal static ConfigEntry<string> Doppeltipptasten;

		internal static ConfigEntry<float> DoppeltippFenster;

		internal static ConfigEntry<StartMode> Betriebsart;

		internal static ConfigEntry<string> Abbruchtasten;

		internal static ConfigEntry<bool> Sprinten;

		internal static ConfigEntry<bool> HinweisZeigen;

		internal static ConfigEntry<bool> Protokoll;

		// Is the endless walk currently running? The Harmony patch reads the
		// field, this script writes it.
		internal static bool Laeuft;

		// The three translated lists, plus the text they were
		// built from. Retranslated only on a real change -
		// the F12 menu can rewrite the text at any time.
		private static readonly Dictionary<ConfigEntry<string>, string> _rohtexte =
			new Dictionary<ConfigEntry<string>, string>();

		private static readonly Dictionary<ConfigEntry<string>, List<Tastenkombi>> _listen =
			new Dictionary<ConfigEntry<string>, List<Tastenkombi>>();

		// Time and number of the last tap on a
		// double-tap key. The number must match, otherwise
		// "W then arrow up" would pass as a double tap.
		private static float _letzterTipp = -999f;

		private static int _letzterTippNr = -1;

		// Was the walk switched on in THIS frame? Then the
		// cancel check must not kill it straight away - the
		// second tap on W is itself a cancel key.
		private static bool _geradeEingeschaltet;

		// --- State of the key capture in the F12 menu ---

		// Which list is currently waiting for a key? null = none.
		private static ConfigEntry<string> _nimmtAuf;

		// After the click on "+" the left mouse button is still down.
		// Only when everything is released do we listen again -
		// otherwise Mouse0 would enter itself immediately.
		private static bool _warteAufLoslassen;

		// The list must not be changed from within drawing:
		// GUILayout draws every frame twice and complains
		// if buttons disappear in between. Requests are therefore
		// remembered and executed in the next Update.
		private static ConfigEntry<string> _wunschListe;

		private static int _wunschEntfernen = -1;

		private static bool _wunschAufnehmen;

		private static GUIStyle _stil;

		// ---------------------------------------------------------
		//  Lists
		// ---------------------------------------------------------

		// Translated list for a setting. Retranslates only
		// when the text has changed.
		internal static List<Tastenkombi> Liste(ConfigEntry<string> eintrag)
		{
			string roh = eintrag.Value ?? string.Empty;
			string alt;
			if (_rohtexte.TryGetValue(eintrag, out alt) && alt == roh)
			{
				return _listen[eintrag];
			}
			List<Tastenkombi> neu = Tastenliste.Lesen(roh, delegate(string name)
			{
				Log.LogWarning("Auto Run: \"" + name + "\" in \"" + eintrag.Definition.Key
					+ "\" is unknown to me - entry skipped.");
			});
			_rohtexte[eintrag] = roh;
			_listen[eintrag] = neu;
			return neu;
		}

		// ---------------------------------------------------------
		//  Display in the F12 menu
		// ---------------------------------------------------------

		// nimmtAuf tells the F12 menu that we are waiting for a key. Without it the
		// menu wipes the key press before AufnahmeSchritt can read it.
		internal static void ListeZeichnen(ConfigEntryBase roh, ref bool nimmtAuf)
		{
			ConfigEntry<string> eintrag = roh as ConfigEntry<string>;
			if (eintrag == null)
			{
				return;
			}
			try
			{
				List<Tastenkombi> liste = Liste(eintrag);

				GUILayout.BeginVertical();

				if (liste.Count == 0)
				{
					GUILayout.Label("(no key)");
				}
				for (int i = 0; i < liste.Count; i++)
				{
					GUILayout.BeginHorizontal();
					GUILayout.Label(liste[i].Anzeige(), GUILayout.MinWidth(170f));
					if (GUILayout.Button("X", GUILayout.Width(26f)))
					{
						_wunschListe = eintrag;
						_wunschEntfernen = i;
					}
					GUILayout.FlexibleSpace();
					GUILayout.EndHorizontal();
				}

				if (_nimmtAuf == eintrag)
				{
					GUILayout.Label("Press a key or mouse button now ...   "
						+ "(Esc cancels)");
				}
				else if (GUILayout.Button("+ Add key"))
				{
					_wunschListe = eintrag;
					_wunschAufnehmen = true;
				}

				GUILayout.EndVertical();

				nimmtAuf = _nimmtAuf == eintrag || (_wunschAufnehmen && _wunschListe == eintrag);
			}
			catch (Exception ex)
			{
				Log.LogError("Auto Run: error while drawing the list - " + ex);
			}
		}

		// Execute the requests remembered during drawing.
		private static void WuenscheAusfuehren()
		{
			if (_wunschListe == null)
			{
				return;
			}
			ConfigEntry<string> eintrag = _wunschListe;
			_wunschListe = null;

			if (_wunschAufnehmen)
			{
				_wunschAufnehmen = false;
				_nimmtAuf = eintrag;
				_warteAufLoslassen = true;
				return;
			}

			if (_wunschEntfernen >= 0)
			{
				int nummer = _wunschEntfernen;
				_wunschEntfernen = -1;
				List<Tastenkombi> liste = new List<Tastenkombi>(Liste(eintrag));
				if (nummer < liste.Count)
				{
					if (Protokoll.Value)
					{
						Log.LogInfo("Auto Run: " + liste[nummer] + " removed from \""
							+ eintrag.Definition.Key + "\".");
					}
					liste.RemoveAt(nummer);
					eintrag.Value = Tastenliste.Schreiben(liste);
				}
			}
		}

		// Wait for the next pressed key and enter it.
		private static void AufnahmeSchritt()
		{
			ConfigEntry<string> eintrag = _nimmtAuf;

			// First release everything. Otherwise the click on
			// "+ Taste hinzufuegen" would enter itself as Mouse0.
			if (_warteAufLoslassen)
			{
				if (!Input.anyKey)
				{
					_warteAufLoslassen = false;
				}
				return;
			}

			if (Input.GetKeyDown(KeyCode.Escape))
			{
				_nimmtAuf = null;
				return;
			}

			KeyCode[] alle = Tastenliste.Alle();
			for (int i = 0; i < alle.Length; i++)
			{
				KeyCode taste = alle[i];
				if (!Input.GetKeyDown(taste))
				{
					continue;
				}

				// A modifier key alone may also be assigned -
				// but then without further modifier keys in front.
				List<KeyCode> zusatz = new List<KeyCode>();
				if (!Tastenliste.IstZusatztaste(taste))
				{
					for (int z = 0; z < Tastenliste.Zusatztasten.Length; z++)
					{
						if (Input.GetKey(Tastenliste.Zusatztasten[z]))
						{
							zusatz.Add(Tastenliste.Zusatztasten[z]);
						}
					}
				}

				Tastenkombi neu = new Tastenkombi(taste, zusatz.ToArray());
				List<Tastenkombi> liste = new List<Tastenkombi>(Liste(eintrag));
				string text = neu.ToString();
				bool schonDrin = false;
				for (int p = 0; p < liste.Count; p++)
				{
					if (liste[p].ToString() == text)
					{
						schonDrin = true;
						break;
					}
				}
				if (!schonDrin)
				{
					liste.Add(neu);
					eintrag.Value = Tastenliste.Schreiben(liste);
					Log.LogInfo("Auto Run: " + text + " to \"" + eintrag.Definition.Key
						+ "\" added.");
				}
				_nimmtAuf = null;
				return;
			}
		}

		// ---------------------------------------------------------
		//  State
		// ---------------------------------------------------------

		// Your own character - or null if no raid is
		// currently running (hideout, main menu, loading screen).
		internal static Player Spielfigur()
		{
			if (!Singleton<GameWorld>.Instantiated)
			{
				return null;
			}
			GameWorld welt = Singleton<GameWorld>.Instance;
			if ((object)welt == null)
			{
				return null;
			}
			return welt.MainPlayer;
		}

		internal static void Anschalten(Player figur, string grund)
		{
			if (Laeuft)
			{
				return;
			}
			Laeuft = true;
			_geradeEingeschaltet = true;
			_letzterTipp = -999f;
			_letzterTippNr = -1;
			if (Protokoll.Value)
			{
				Log.LogInfo("Auto Run: on (" + grund + ").");
			}
		}

		internal static void Ausschalten(Player figur, string grund)
		{
			if (!Laeuft)
			{
				return;
			}
			Laeuft = false;
			// Clear the tap history. Otherwise the press that just
			// stopped would count right away as the first tap of a new
			// double tap - and the walk would start again immediately.
			_letzterTipp = -999f;
			_letzterTippNr = -1;
			// Do not leave sprint on, otherwise the character keeps running
			// for a moment after switching off.
			try
			{
				if (Sprinten.Value && (object)figur != null && figur.IsSprintEnabled)
				{
					figur.EnableSprint(enable: false);
				}
			}
			catch (Exception ex)
			{
				Log.LogWarning("Auto Run: could not turn off sprint - " + ex.Message);
			}
			if (Protokoll.Value)
			{
				Log.LogInfo("Auto Run: off (" + grund + ").");
			}
		}

		internal static void Update()
		{
			try
			{
				WuenscheAusfuehren();

				// Key capture takes priority over everything and also runs in the
				// main menu - that is where you set the keys.
				if (_nimmtAuf != null)
				{
					AufnahmeSchritt();
					return;
				}

				_geradeEingeschaltet = false;

				Player figur = Spielfigur();

				// No raid, dead or plugin off: reset state.
				// Otherwise you would start walking again right away in the next raid.
				if (!An.Value || (object)figur == null || figur.HealthController == null
					|| !figur.HealthController.IsAlive)
				{
					if (Laeuft)
					{
						Ausschalten(figur, "no living player in raid");
					}
					_letzterTipp = -999f;
					_letzterTippNr = -1;
					return;
				}

				// 1) Starter keys
				List<Tastenkombi> starter = Liste(Startertasten);
				if (Betriebsart.Value == StartMode.Hold)
				{
					bool gehalten = false;
					for (int i = 0; i < starter.Count; i++)
					{
						if (starter[i].Gehalten())
						{
							gehalten = true;
							break;
						}
					}
					if (gehalten && !Laeuft)
					{
						Anschalten(figur, "start key held");
					}
					else if (!gehalten && Laeuft)
					{
						Ausschalten(figur, "start key released");
					}
				}
				else
				{
					for (int i = 0; i < starter.Count; i++)
					{
						if (!starter[i].NeuGedrueckt())
						{
							continue;
						}
						if (Laeuft)
						{
							Ausschalten(figur, "start key " + starter[i]);
						}
						else
						{
							Anschalten(figur, "start key " + starter[i]);
						}
						break;
					}
				}

				// 2) Double tap
				if (DoppeltippAn.Value)
				{
					List<Tastenkombi> tipptasten = Liste(Doppeltipptasten);
					for (int i = 0; i < tipptasten.Count; i++)
					{
						if (!tipptasten[i].NeuGedrueckt())
						{
							continue;
						}
						float jetzt = Time.unscaledTime;
						if (!Laeuft && _letzterTippNr == i
							&& jetzt - _letzterTipp <= DoppeltippFenster.Value)
						{
							Anschalten(figur, "double tap " + tipptasten[i]);
						}
						else
						{
							// First tap - or the walk is running anyway.
							// Remember it so that a quick second one counts.
							_letzterTipp = jetzt;
							_letzterTippNr = i;
						}
						break;
					}
				}

				// 3) Cancel keys. Two cases are excluded:
				//    - The frame of switching on. The second tap on W
				//      is itself a cancel key and would kill the walk
				//      again immediately.
				//    - "Halten" mode. There the held
				//      key says "walk" anew every frame, a cancel
				//      would be undone in the next frame - a
				//      flicker. There, releasing ends the walk.
				if (Laeuft && !_geradeEingeschaltet
					&& Betriebsart.Value != StartMode.Hold)
				{
					List<Tastenkombi> stopp = Liste(Abbruchtasten);
					for (int i = 0; i < stopp.Count; i++)
					{
						if (stopp[i].NeuGedrueckt())
						{
							Ausschalten(figur, "stop key " + stopp[i]);
							break;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.LogError("Auto Run: error in Update - " + ex);
				Laeuft = false;
			}
		}

		internal static void OnGUI()
		{
			if (!Laeuft || !HinweisZeigen.Value)
			{
				return;
			}
			if (_stil == null)
			{
				_stil = new GUIStyle(GUI.skin.label)
				{
					fontSize = 18,
					fontStyle = FontStyle.Bold
				};
				_stil.normal.textColor = new Color(1f, 0.85f, 0.4f, 0.9f);
			}
			GUI.Label(new Rect(20f, 20f, 300f, 30f), "Auto run", _stil);
		}
	}

	// ---------------------------------------------------------------
	//  Intervention 1: a 1 into the forward axis.
	// ---------------------------------------------------------------
	internal class AchsenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(GamePlayerOwner), nameof(GamePlayerOwner.TranslateAxes));
		}

		// EAxis.MoveY - not hard-wired, but read from the game's
		// enum. If BSG reorders it one day,
		// the index moves along automatically.
		internal static readonly int MoveY = (int)EFT.InputSystem.EAxis.MoveY;

		[PatchPrefix]
		internal static void Vorher(GamePlayerOwner __instance, ref Il2CppStructArray<float> axes)
		{
			try
			{
				if (!Modul.An.Value || !Modul.Laeuft)
				{
					return;
				}
				if (axes == null || axes.Length <= MoveY)
				{
					return;
				}

				Player figur = __instance.Player;
				if ((object)figur == null)
				{
					return;
				}

				// Only your own character. GamePlayerOwner belongs only
				// to the player anyway, but this costs nothing.
				Player eigene = Modul.Spielfigur();
				if ((object)eigene != null && eigene != figur)
				{
					return;
				}

				if (figur.HealthController == null || !figur.HealthController.IsAlive)
				{
					Modul.Ausschalten(figur, "player no longer alive");
					return;
				}

				// Only the forward axis. axes[0] (strafing), axes[2..5]
				// (mouse, looking around) and axes[6] (leaning) stay untouched -
				// that is why the mouse never disturbs the endless walk.
				axes[MoveY] = 1f;

				if (Modul.Sprinten.Value && !figur.IsSprintEnabled
					&& figur.MovementContext != null && figur.MovementContext.CanSprint)
				{
					figur.EnableSprint(enable: true);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Auto Run: error in axis patch - " + ex);
				Modul.Laeuft = false;
			}
		}
	}

	// ---------------------------------------------------------------
	//  Intervention 2: the inventory no longer stops the endless walk.
	//
	//  WHY YOU STOP IN THE INVENTORY: the input travels through
	//  a tree of nodes (InputNodeAbstract.TranslateInput), which is
	//  processed from top to bottom - last opened
	//  screen first, the character at the very end. In
	//  InputNode.TranslateInput there is:
	//
	//      if (axes != null) TranslateAxes(ref axes);
	//
	//  and EFT.UI.Screens.UIScreen.TranslateAxes consists of a
	//  single line: axes = null. The array is passed on by
	//  ref, so the chain is dead from there - the player
	//  no longer gets any axes at all and stops.
	//
	//  The raid HUD (BattleUIScreen), the map and the action bar
	//  override TranslateAxes with an EMPTY body, so they let
	//  the axes through. Only those that stay with UIScreen - and
	//  the InventoryScreen does - block.
	//
	//  SPT 5.0 (IL2CPP): UIScreen.TranslateAxes must not be patched
	//  - the game uses the same machine code for many
	//  other methods (SPT0003). That is why the patch sits AFTER
	//  InputNode.TranslateInput and only acts on nodes whose
	//  TranslateAxes is the one of UIScreen.
	//
	//  OUR SOLUTION: instead of clearing the array, we slip in our
	//  OWN one, in which everything is 0 except forward.
	//  Result: the character keeps walking straight ahead, but does not turn
	//  and does not strafe - the mouse belongs to the inventory. The
	//  game's own array is not touched.
	// ---------------------------------------------------------------
	internal class BildschirmPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(EFT.InputSystem.InputNode), nameof(EFT.InputSystem.InputNode.TranslateInput));
		}

		private static Il2CppStructArray<float> _eigeneAchsen;

		// Remembered per game class: is its TranslateAxes the one of UIScreen?
		private static readonly Dictionary<IntPtr, bool> _sperrt = new Dictionary<IntPtr, bool>();

		// How many axes there are - read from the game's
		// enum, so that the number follows along on an update.
		private static readonly int Achsenzahl =
			Enum.GetValues(typeof(EFT.InputSystem.EAxis)).Length;

		private static bool NimmtAchsenWeg(EFT.InputSystem.InputNode knoten)
		{
			IntPtr klasse = IL2CPP.il2cpp_object_get_class(knoten.Pointer);
			bool sperrt;
			if (!_sperrt.TryGetValue(klasse, out sperrt))
			{
				// Also searches the base classes, the nearest version wins.
				IntPtr methode = IL2CPP.il2cpp_class_get_method_from_name(klasse, "TranslateAxes", 1);
				sperrt = methode != IntPtr.Zero
					&& IL2CPP.il2cpp_method_get_class(methode) == Il2CppClassPointerStore<EFT.UI.Screens.UIScreen>.NativeClassPtr;
				_sperrt[klasse] = sperrt;
			}
			return sperrt;
		}

		// 5.0-CHECK: only a raid shows that the walk continues with the inventory open
		// (formerly: prefix on UIScreen.TranslateAxes).
		[PatchPostfix]
		internal static void Nachher(EFT.InputSystem.InputNode __instance, ref Il2CppStructArray<float> axes)
		{
			try
			{
				if (!Modul.An.Value || !Modul.Laeuft
					|| !Modul.ImInventarWeiterlaufen.Value
					|| !NimmtAchsenWeg(__instance))
				{
					return;
				}

				// An already cleared array also becomes one
				// again. A nested sub-window may in fact
				// have set the axes to null before us - then
				// it would otherwise still be over.
				int laenge = ((axes != null) ? axes.Length : Achsenzahl);
				if (laenge <= AchsenPatch.MoveY)
				{
					return;
				}

				if (_eigeneAchsen == null || _eigeneAchsen.Length != laenge)
				{
					_eigeneAchsen = new Il2CppStructArray<float>(laenge);
				}
				for (int i = 0; i < laenge; i++)
				{
					_eigeneAchsen[i] = 0f;
				}
				_eigeneAchsen[AchsenPatch.MoveY] = 1f;
				axes = _eigeneAchsen;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Auto Run: error in screen patch - " + ex);
			}
		}
	}
}
