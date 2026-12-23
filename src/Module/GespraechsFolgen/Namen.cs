// ---------------------------------------------------------------
//  Names in the game language (ge, otherwise whatever is set; the game
//  falls back to en on its own).
//
//  VisitAPI sub-quests have an EMPTY name - the chapter window
//  shows the text of their objective instead ("Keep the fragment of
//  object 1156 for yourself"). We then take exactly that one too.
// ---------------------------------------------------------------
using System;
using EFT;
using KaansQoL.GespraechsFolgen.Kern;

namespace KaansQoL.GespraechsFolgen
{
	internal static class Namen
	{
		public static bool Deutsch()
		{
			try
			{
				var c = LocalizationManager.Instance?.Culture ?? "";
				return c.StartsWith("ge", StringComparison.OrdinalIgnoreCase) || c.StartsWith("de", StringComparison.OrdinalIgnoreCase);
			}
			catch
			{
				return false;
			}
		}

		public static string Text(string schluessel)
		{
			if (string.IsNullOrEmpty(schluessel))
				return null;
			try
			{
				var s = schluessel.Localized();
				return string.IsNullOrWhiteSpace(s) || s == schluessel ? null : s;
			}
			catch
			{
				return null;
			}
		}

		public static string Quest(string id)
		{
			var n = Text(id + " name");
			if (n != null)
				return n;
			var quests = Daten.Letzte;
			if (quests != null && quests.TryGetValue(id, out var q))
				foreach (var b in q.Ziel)
				{
					var t = Text(b.Id);
					if (t != null)
						return t;
				}
			return id;
		}

		// Quest() and Bedingung() return the bare id when the game has no text for it.
		public static bool Vorhanden(Folge f) => f.Art == FolgeArt.Ziel
			? Text(f.BedingungId) != null
			: f.QuestId != null && Quest(f.QuestId) != f.QuestId;

		public static string Bedingung(string id) => Text(id) ?? id;
	}
}
