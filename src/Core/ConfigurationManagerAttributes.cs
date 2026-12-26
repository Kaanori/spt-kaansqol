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
		public Action<ConfigEntryBase> CustomDrawer;

		// Custom drawer that records keys (e.g. key lists with "+ Add key").
		// While its window is open, the ConfigurationManager wipes all key presses
		// before Update can see them. Only a drawer of this kind can switch that
		// off, by setting isCurrentlyAcceptingInput. Never use both drawers at once.
		public delegate void CustomHotkeyDrawerFunc(ConfigEntryBase setting, ref bool isCurrentlyAcceptingInput);

		public CustomHotkeyDrawerFunc CustomHotkeyDrawer;

		// Higher = further up in the section (the manager sorts descending).
		public int? Order;

		public bool? IsAdvanced;
	}
}
