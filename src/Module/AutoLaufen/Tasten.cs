// ---------------------------------------------------------------
//  Key lists
//
//  Three lists control the plugin: starter keys, double-tap keys
//  and cancel keys. All three are stored as text in the
//  settings file ("W, A, S, D, Space") and are translated here into
//  real keys.
//
//  WHY NOT BepInEx' KeyboardShortcut: first, it stores
//  only ONE combination, but we need lists. Second,
//  its ModifierKeyTest() requires that apart from the combination
//  NO other key is pressed - anyone holding Shift while typing, or
//  the strafe key, triggers nothing with it. While walking that is
//  exactly the normal case.
//
//  So here only what the combination really requires
//  is checked: modifier keys held, main key newly pressed.
//  Everything else may happen at the same time.
// ---------------------------------------------------------------
using BepInEx.Unity.IL2CPP.Configuration;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace KaansQoL.AutoLaufen
{
	// A key, optionally with modifier keys ("LeftControl+W").
	internal struct Tastenkombi
	{
		internal KeyCode Haupt;

		internal KeyCode[] Zusatz;

		internal Tastenkombi(KeyCode haupt, KeyCode[] zusatz)
		{
			Haupt = haupt;
			Zusatz = zusatz ?? new KeyCode[0];
		}

		// All modifier keys held and the main key NEWLY pressed.
		internal bool NeuGedrueckt()
		{
			if (Haupt == KeyCode.None)
			{
				return false;
			}
			for (int i = 0; i < Zusatz.Length; i++)
			{
				if (!Input.GetKey(Zusatz[i]))
				{
					return false;
				}
			}
			return Input.GetKeyDown(Haupt);
		}

		// The same, but "is currently held".
		internal bool Gehalten()
		{
			if (Haupt == KeyCode.None)
			{
				return false;
			}
			for (int i = 0; i < Zusatz.Length; i++)
			{
				if (!Input.GetKey(Zusatz[i]))
				{
					return false;
				}
			}
			return Input.GetKey(Haupt);
		}

		public override string ToString()
		{
			if (Zusatz.Length == 0)
			{
				return Haupt.ToString();
			}
			StringBuilder bau = new StringBuilder();
			for (int i = 0; i < Zusatz.Length; i++)
			{
				bau.Append(Zusatz[i].ToString());
				bau.Append('+');
			}
			bau.Append(Haupt.ToString());
			return bau.ToString();
		}

		// Readable name for display in the F12 menu.
		internal string Anzeige()
		{
			string text = ToString();
			switch (Haupt)
			{
			case KeyCode.Mouse0:
				return text + "   (left mouse)";
			case KeyCode.Mouse1:
				return text + "   (right mouse)";
			case KeyCode.Mouse2:
				return text + "   (wheel click)";
			case KeyCode.Mouse3:
				return text + "   (mouse side button 1)";
			case KeyCode.Mouse4:
				return text + "   (mouse side button 2)";
			case KeyCode.Space:
				return text + "   (space bar)";
			default:
				return text;
			}
		}
	}

	internal static class Tastenliste
	{
		// Everything from Backspace to Mouse6. Above that begins the
		// joystick jumble (Joystick1Button0 and so on), which nobody
		// here wants to get assigned by accident.
		private const int HoechsterCode = 329;

		private static KeyCode[] _alleTasten;

		internal static readonly KeyCode[] Zusatztasten = new KeyCode[11]
		{
			KeyCode.LeftControl, KeyCode.RightControl,
			KeyCode.LeftShift, KeyCode.RightShift,
			KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.AltGr,
			KeyCode.LeftCommand, KeyCode.RightCommand,
			KeyCode.LeftWindows, KeyCode.RightWindows
		};

		// All keys that may be assigned - keyboard and mouse.
		internal static KeyCode[] Alle()
		{
			if (_alleTasten != null)
			{
				return _alleTasten;
			}
			List<KeyCode> sammlung = new List<KeyCode>();
			foreach (KeyCode wert in Enum.GetValues(typeof(KeyCode)))
			{
				int zahl = (int)wert;
				if (zahl > 0 && zahl <= HoechsterCode && !sammlung.Contains(wert))
				{
					sammlung.Add(wert);
				}
			}
			_alleTasten = sammlung.ToArray();
			return _alleTasten;
		}

		internal static bool IstZusatztaste(KeyCode taste)
		{
			for (int i = 0; i < Zusatztasten.Length; i++)
			{
				if (Zusatztasten[i] == taste)
				{
					return true;
				}
			}
			return false;
		}

		// "W, A, LeftControl+D" -> three entries.
		// Unknown names are skipped and reported.
		internal static List<Tastenkombi> Lesen(string text, Action<string> warnen)
		{
			List<Tastenkombi> ergebnis = new List<Tastenkombi>();
			if (string.IsNullOrEmpty(text))
			{
				return ergebnis;
			}
			string[] eintraege = text.Split(new char[3] { ',', ';', '\n' },
				StringSplitOptions.RemoveEmptyEntries);
			foreach (string eintrag in eintraege)
			{
				string[] teile = eintrag.Split(new char[1] { '+' },
					StringSplitOptions.RemoveEmptyEntries);
				List<KeyCode> zusatz = new List<KeyCode>();
				KeyCode haupt = KeyCode.None;
				bool heil = true;
				for (int i = 0; i < teile.Length; i++)
				{
					string name = teile[i].Trim();
					if (name.Length == 0)
					{
						continue;
					}
					KeyCode taste;
					if (!Enum.TryParse<KeyCode>(name, ignoreCase: true, result: out taste)
						|| !Enum.IsDefined(typeof(KeyCode), taste) || taste == KeyCode.None)
					{
						if (warnen != null)
						{
							warnen(name);
						}
						heil = false;
						break;
					}
					// The last part is the main key, everything before it
					// are modifier keys.
					if (i == teile.Length - 1)
					{
						haupt = taste;
					}
					else
					{
						zusatz.Add(taste);
					}
				}
				if (heil && haupt != KeyCode.None)
				{
					ergebnis.Add(new Tastenkombi(haupt, zusatz.ToArray()));
				}
			}
			return ergebnis;
		}

		// Back into text, as it is written in the settings file.
		internal static string Schreiben(List<Tastenkombi> liste)
		{
			StringBuilder bau = new StringBuilder();
			for (int i = 0; i < liste.Count; i++)
			{
				if (i > 0)
				{
					bau.Append(", ");
				}
				bau.Append(liste[i].ToString());
			}
			return bau.ToString();
		}
	}
}
