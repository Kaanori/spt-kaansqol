// ---------------------------------------------------------------
//  One-time takeover of the settings from the old standalone mods.
//
//  This is how it works: before the binds, Vorhandene() remembers all entries that
//  Kaan's QoL cfg already contains. After the binds, Run() goes through
//  the move table for one module (old section/key -> new
//  entry); for every new entry that did NOT already exist in its own
//  cfg, the value is read from BepInEx/config/<alte GUID>.cfg and
//  written into it.
//
//  The old cfg files are only READ (own small parser,
//  no ConfigFile - so nothing can be written back by
//  accident) and NEVER deleted or changed.
//
//  This file only depends on BepInEx - it is also
//  used by the offline test.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;

namespace KaansQoL
{
	internal static class Migration
	{
		// Enums that were renamed: type name -> old value -> new value.
		private static readonly Dictionary<string, Dictionary<string, string>> Werte =
			new Dictionary<string, Dictionary<string, string>>
			{
				["StartMode"] = new Dictionary<string, string>
				{
					["Umschalten"] = "Toggle", ["Halten"] = "Hold"
				}
			};

		/// <summary>
		/// BepInEx keeps cfg entries that do not (yet) belong to any bind in the
		/// private property ConfigFile.OrphanedEntries.
		/// </summary>
		private static Dictionary<ConfigDefinition, string> Waisen(ConfigFile c)
		{
			PropertyInfo pi = typeof(ConfigFile).GetProperty("OrphanedEntries",
				BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			return pi?.GetValue(c, null) as Dictionary<ConfigDefinition, string>;
		}

		/// <summary>Call BEFORE the binds: everything the cfg already contains.</summary>
		public static HashSet<ConfigDefinition> Vorhandene(ConfigFile c)
		{
			Dictionary<ConfigDefinition, string> w = Waisen(c);
			return w == null ? new HashSet<ConfigDefinition>() : new HashSet<ConfigDefinition>(w.Keys);
		}

		/// <summary>Reads a BepInEx cfg as a table (section, key) -> raw text of the value.</summary>
		internal static Dictionary<ConfigDefinition, string> LiesDatei(string pfad)
		{
			Dictionary<ConfigDefinition, string> ergebnis = new Dictionary<ConfigDefinition, string>();
			string sektion = "";
			foreach (string roh in File.ReadAllLines(pfad))
			{
				string zeile = roh.Trim();
				if (zeile.Length == 0 || zeile.StartsWith("#"))
				{
					continue;
				}
				if (zeile.StartsWith("[") && zeile.EndsWith("]"))
				{
					sektion = zeile.Substring(1, zeile.Length - 2);
					continue;
				}
				int gleich = zeile.IndexOf('=');
				if (gleich <= 0)
				{
					continue;
				}
				string key = zeile.Substring(0, gleich).Trim();
				string wert = zeile.Substring(gleich + 1).Trim();
				ergebnis[new ConfigDefinition(sektion, key)] = wert;
			}
			return ergebnis;
		}

		private static string Umsetzen(Type typ, string alt)
		{
			string w = alt.Trim();
			if (Werte.TryGetValue(typ.Name, out var karte) && karte.TryGetValue(w, out var neu))
			{
				return neu;
			}
			return alt;
		}

		/// <summary>
		/// Call AFTER the binds. Returns how many of the module's settings were taken over from the
		/// old cfg. Never overwrites a value that already existed in its
		/// own cfg.
		/// </summary>
		public static int Run(ConfigFile c, QolModule m, HashSet<ConfigDefinition> vorher,
			string configOrdner, Action<string> warnung)
		{
			if (m.AlteGuid == null || m.Umzug.Length == 0)
			{
				return 0;
			}
			string pfad = Path.Combine(configOrdner, m.AlteGuid + ".cfg");
			if (!File.Exists(pfad))
			{
				return 0;
			}
			Dictionary<ConfigDefinition, string> alt;
			try
			{
				alt = LiesDatei(pfad);
			}
			catch (Exception ex)
			{
				warnung?.Invoke("Could not read " + pfad + " for migration: " + ex.Message);
				return 0;
			}

			int anzahl = 0;
			foreach (MigRow z in m.Umzug)
			{
				ConfigDefinition neu = new ConfigDefinition(m.Section, z.NeuKey);
				if (vorher.Contains(neu) || !c.ContainsKey(neu))
				{
					continue;
				}
				if (!alt.TryGetValue(new ConfigDefinition(z.AltSektion, z.AltKey), out var wert))
				{
					continue;
				}
				ConfigEntryBase e = c[neu];
				try
				{
					e.SetSerializedValue(Umsetzen(e.SettingType, wert));
					anzahl++;
				}
				catch
				{
					// Value not readable: the new entry keeps its default.
					warnung?.Invoke("Setting '" + z.AltKey + "' of " + m.AlterName
						+ " could not be read (value '" + wert + "') - default kept.");
				}
			}
			return anzahl;
		}
	}
}
