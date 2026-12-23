// ---------------------------------------------------------------
//  Dialogue consequences (Dialogue Consequences) - SPT 4.1.6
//
//  Shows in VisitAPI conversations below every reply what it does to the
//  quests - BEFORE you choose it:
//      red   = quest fails
//      green = quest is completed / starts / is unlocked
//      grey  = no quest consequences (only if another reply
//              of the same choice has consequences)
//
//  Trigger: in "Blue Fire", Mechanic asks about the fragment of object
//  1156. "No, the fragment stays with me" sets a profile variable,
//  and exactly that one carries the Fail condition of the quest "Hand the
//  fragment over to Mechanic". Nothing anywhere said so.
//
//  How it works:
//    1. Harmony postfix on TraderDialogWindowOptionRow.Show - that is how
//       the game builds every reply row (Anzeige.cs).
//    2. The conversation is played onwards in its head from this reply,
//       with the real dialogue templates from DialogStorage and a
//       shadow variable state (Kern/DialogSimulator.cs).
//    3. The profile variables and quest actions set in the process are
//       calculated against the conditions of all quests, one to two
//       levels deep (Kern/FolgenRechner.cs).
//  Nothing is changed and nothing is sent to the server apart from
//  three read-only requests at start (Daten.cs).
//
//  Soft dependency: without VisitAPI the module does nothing.
// ---------------------------------------------------------------
using System;
using BepInEx.Configuration;
using HarmonyLib;
using KaansQoL.GespraechsFolgen.Kern;
using UnityEngine;

namespace KaansQoL.GespraechsFolgen
{
	public enum Anzeigeart { Inline, Tooltip }

	internal sealed class GespraechsFolgenModule : QolModule
	{
		public const string VisitApiGuid = "com.sora.visitapi";

		public override string Id => "GespraechsFolgen";

		public override string Section => "15 Dialogue Consequences";

		public override string Beschreibung => "Show what each dialogue answer does to your quests, before you pick it.";

		public override string AlteGuid => "com.kaan.gespraechsfolgen";

		public override string AlterName => "Gespraechsfolgen";

		public override string[] BenoetigtPlugins => new[] { VisitApiGuid };

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. General", "Enabled", "Enabled"),
			new MigRow("1. General", "Display mode", "Display mode"),
			new MigRow("1. General", "Detail level", "Detail level"),
			new MigRow("2. Filter", "Show only fails", "Show only fails"),
			new MigRow("2. Filter", "Show unlocks", "Show unlocks")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.Eingeschaltet = Enabled;
			Modul.Art = Cfg.Bind(cfg, s, "Display mode", Anzeigeart.Inline,
				"Inline: small coloured lines under the answer. Tooltip: only a marker [!] / [+] after the answer, details on mouse-over.");
			Modul.Detail = Cfg.Bind(cfg, s, "Detail level", Detailstufe.Chain,
				"Direct: only quests the answer itself completes/fails/starts. Chain: also one step further (a quest that fails because another one completes). ChainAndObjectives: additionally single objectives and hidden helper quests.");
			Modul.NurFehlschlaege = Cfg.Bind(cfg, s, "Show only fails", false,
				"Only warn about quests that would fail.");
			Modul.Freischaltungen = Cfg.Bind(cfg, s, "Show unlocks", true,
				"Also show quests that an answer starts or unlocks.");

			cfg.SettingChanged += (_, __) => Modul.EinstellungsStand++;
		}

		public override void Apply(){
			// register injected types before they are used
			Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<SimKontext>();
			Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<FolgenHinweis>();
			Aktivieren(new Anzeige.ZeilenPatch());
		}

		// Fetch data only once there is a session with the server (after login).
		public override void Tick()
		{
			if (Daten.Geladen || Daten.Laedt || Time.realtimeSinceStartup < Modul.NaechsterVersuch)
				return;
			Modul.NaechsterVersuch = Time.realtimeSinceStartup + 3f;
			if (Daten.SitzungDa())
				Daten.Laden();
		}
	}

	internal static class Modul
	{
		internal static ConfigEntry<bool> Eingeschaltet;
		internal static ConfigEntry<Anzeigeart> Art;
		internal static ConfigEntry<Detailstufe> Detail;
		internal static ConfigEntry<bool> NurFehlschlaege;
		internal static ConfigEntry<bool> Freischaltungen;

		// Incremented on every settings change -> rebuild the cache
		internal static int EinstellungsStand;

		internal static float NaechsterVersuch;

		internal static Anzeigeoptionen Optionen()
		{
			return new Anzeigeoptionen
			{
				NurFehlschlaege = NurFehlschlaege.Value,
				Freischaltungen = Freischaltungen.Value,
				Detail = Detail.Value,
				Deutsch = Namen.Deutsch(),
			};
		}
	}
}
