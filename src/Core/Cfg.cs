// ---------------------------------------------------------------
//  Small helper for creating the settings: assigns the order
//  in the F12 menu automatically by the order of the calls (the
//  ConfigurationManager otherwise sorts alphabetically). "Enabled" is
//  bound first and is therefore at the top of every section.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace KaansQoL
{
	internal static class Cfg
	{
		private static readonly Dictionary<string, int> _platz = new Dictionary<string, int>();

		internal static ConfigEntry<T> Bind<T>(ConfigFile cfg, string section, string key, T standard,
			string beschreibung, AcceptableValueBase bereich = null,
			Action<ConfigEntryBase> zeichner = null, bool erweitert = false,
			ConfigurationManagerAttributes.CustomHotkeyDrawerFunc tastenZeichner = null)
		{
			int platz;
			if (!_platz.TryGetValue(section, out platz))
			{
				platz = 1000;
			}
			_platz[section] = platz - 1;
			ConfigurationManagerAttributes attr = new ConfigurationManagerAttributes
			{
				Order = platz,
				CustomDrawer = zeichner,
				CustomHotkeyDrawer = tastenZeichner,
				IsAdvanced = erweitert ? (bool?)true : null
			};
			return cfg.Bind(section, key, standard, new ConfigDescription(beschreibung ?? "", bereich, attr));
		}
	}
}
