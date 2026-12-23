// ---------------------------------------------------------------
//  Identifying marker for the ConfigurationManager (the F12 menu).
//
//  It reads this class via reflection and maps the fields
//  by their NAME - so the class must be named exactly like this
//  and so must the fields. A hard reference to the
//  ConfigurationManager would be the opposite of good: if it were missing,
//  the plugin would not even load. This way it stays optional.
//  (AutoLaufen and Zielhilfe used to have their own version each;
//  here all fields are in one class.)
// ---------------------------------------------------------------
using System;
using BepInEx.Configuration;

namespace KaansQoL
{
	internal sealed class ConfigurationManagerAttributes
	{
		// Custom drawer (e.g. key lists with "+ Taste hinzufuegen").
		public Action<ConfigEntryBase> CustomDrawer;

		// Higher = further up in the section (the manager sorts descending).
		public int? Order;

		public bool? IsAdvanced;
	}
}
