// ---------------------------------------------------------------
//  Hack keycard door
//
//  Adds the entry "Hacken" to the menu of every locked
//  keycard door (Labs, Reserve, Interchange KIBA etc.). After a
//  short hacking time the door opens - without a keycard.
//
//  WHERE THE LEVER IS: the menu for keycard doors is built by
//  EFT.InteractionContextHelper.GetAvailableActions(
//      GamePlayerOwner, KeycardDoor, bool isProxy).
//  isProxy = true means: you are looking at the card reader. Then
//  the game lists your cards ("Try card ...") or
//  reports "No cards". If you look at the door itself, it only
//  says "Locked". In both cases we add "Hacken"
//  and clear the error text.
//
//  HOW IT IS OPENED: door.Unlock() - the same method that a
//  matching card triggers in the end. KeycardDoor overrides
//  UnlockCoroutine: reader grip, state Shut, green beep,
//  and for doors with _openOnUnlock it swings open right away.
//  Bots learn of it through the DoorState setter.
//
//  Configurable under F12 -> Kartentuer hacken.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT;
using EFT.Communications;
using EFT.Interactive;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace KaansQoL.KartentuerHacken
{
	internal sealed class KartentuerHackenModule : QolModule
	{
		public override string Id => "KartentuerHacken";

		public override string Section => "08 Hack Keycard Doors";

		public override string Beschreibung => "Shows \"Hack\" on every locked keycard door.";

		public override string AlteGuid => "com.kaan.kartentuerhacken";

		public override string AlterName => "KartentuerHacken";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("1. Allgemein", "Passende Karte automatisch waehlen", "Choose matching card automatically"),
			new MigRow("1. Allgemein", "Hackdauer (Sekunden)", "Hack duration (s)"),
			new MigRow("1. Allgemein", "Max. Abstand (Meter)", "Max distance (m)"),
			new MigRow("1. Allgemein", "Erfolgschance (%)", "Success chance (%)"),
			new MigRow("2. Anzeige", "Beschriftung", "Label"),
			new MigRow("3. Diagnose", "Protokoll", "Write log")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;
			Modul.KarteAutomatisch = Cfg.Bind(cfg, s, "Choose matching card automatically", true,
				"On: at the card reader only ONE entry \"Unlock\" with the matching card is shown instead of "
				+ "\"Try card X\" for every card (same key search as for normal doors). Wrong cards are no longer "
				+ "offered. Off: behaviour as in the unmodified game.");
			Modul.Hackdauer = Cfg.Bind(cfg, s, "Hack duration (s)", 5f,
				"How long the hacking takes. 0 = opens immediately.",
				new AcceptableValueRange<float>(0f, 60f));
			Modul.MaxAbstand = Cfg.Bind(cfg, s, "Max distance (m)", 3f,
				"If you move further than this from the starting point while hacking, it is aborted.",
				new AcceptableValueRange<float>(1f, 20f));
			Modul.Erfolgschance = Cfg.Bind(cfg, s, "Success chance (%)", 100,
				"Below 100 the hack can fail (red beep); then just try again.",
				new AcceptableValueRange<int>(1, 100));
			Modul.Beschriftung = Cfg.Bind(cfg, s, "Label", "Hack", "Text of the menu entry.");
			Modul.Protokoll = Cfg.Bind(cfg, s, "Write log", false, "Writes every hack attempt to the BepInEx console.");
		}

		public override void Apply(){
			Aktivieren(new KartentuerMenuePatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> KarteAutomatisch;

		internal static ConfigEntry<float> Hackdauer;

		internal static ConfigEntry<float> MaxAbstand;

		internal static ConfigEntry<int> Erfolgschance;

		internal static ConfigEntry<string> Beschriftung;

		internal static ConfigEntry<bool> Protokoll;

		// Doors currently being hacked - no second attempt
		// in parallel if the entry is clicked several times.
		internal static readonly HashSet<KeycardDoor> Laufend = new HashSet<KeycardDoor>();
	}

	internal class KartentuerMenuePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

		// Let the compiler pick the overload - if an SPT update changes
		// the signature, the build already fails.
		internal static MethodBase Ziel()
		{
			Func<GamePlayerOwner, KeycardDoor, bool, AvailableInteractionState> zeiger =
				InteractionContextHelper.GetAvailableActions;
			return zeiger.Method;
		}

		// First: the list is rebuilt below. Entries that other mods add must come after that,
		// otherwise they would be thrown away.
		[PatchPostfix]
		[HarmonyPriority(Priority.First)]
		internal static void Nachher(GamePlayerOwner owner, KeycardDoor door, bool isProxy, AvailableInteractionState __result)
		{
			try
			{
				if (!Modul.An.Value || __result == null || __result.Actions == null)
				{
					return;
				}
				if ((object)door == null || (object)owner == null || (object)owner.Player == null)
				{
					return;
				}
				if (door.DoorState != EDoorState.Locked)
				{
					return;
				}

				// Matching card automatically: at the card reader (isProxy) the game
				// lists every card you own as "Try card X" - including
				// the wrong ones. Normal doors, by contrast, pick the matching key
				// themselves (InteractionContextHelper.TryAddUnlock via
				// owner.GetKey). We use exactly this game function here; in the
				// locked state, up to this point only the game's card entries
				// are in the list.
				if (isProxy && Modul.KarteAutomatisch.Value)
				{
					var passend = new Il2CppSystem.Collections.Generic.List<InteractionAction>();
					var ergebnis = InteractionContextHelper.TryAddUnlock(owner, door, passend);
					__result.Actions.Clear();
					__result.Actions.AddRange(passend.Cast<Il2CppSystem.Collections.Generic.IEnumerable<InteractionAction>>());
					if (ergebnis.Failed && Modul.Protokoll.Value)
					{
						Modul.Log.LogInfo("Keycard door: no matching card for " + door.Id
							+ (string.IsNullOrEmpty(ergebnis.Error) ? "" : " (" + ergebnis.Error + ")"));
					}
				}

				string text = Modul.Beschriftung.Value;
				for (int i = 0; i < __result.Actions.Count; i++)
				{
					InteractionAction eintrag = __result.Actions[i];
					if (eintrag != null && eintrag.Name == text)
					{
						return;
					}
				}

				KeycardDoor tuer = door;
				GamePlayerOwner besitzer = owner;

				__result.Actions.Add(new InteractionAction
				{
					Name = text,
					Disabled = !door.Operatable || Modul.Laufend.Contains(door),
					Action = new Action(() => Starten(besitzer, tuer))
				});

				// As long as an error text ("No cards", "Locked")
				// is set, the game shows the menu greyed out.
				__result.Error = null;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Hack keycard door: building menu - " + ex);
			}
		}

		private static void Starten(GamePlayerOwner owner, KeycardDoor door)
		{
			try
			{
				// Otherwise the character stays stuck in the interaction state.
				owner.Player.MovementContext.ResetCanUsePropState();

				if (Modul.Laufend.Contains(door) || door.DoorState != EDoorState.Locked)
				{
					return;
				}
				Modul.Laufend.Add(door);
				KaansQoL.Plugin.Instance.Treiber.StartCoroutine(Hacken(owner.Player, door));
			}
			catch (Exception ex)
			{
				Modul.Laufend.Remove(door);
				Modul.Log.LogError("Hack keycard door: start - " + ex);
			}
		}

		private static IEnumerator Hacken(Player player, KeycardDoor door)
		{
			float dauer = Modul.Hackdauer.Value;
			if (dauer > 0f)
			{
				Meldung("Hacking card reader ... (" + dauer.ToString("0.#") + " s)");
			}

			Vector3 start = player.Position;
			float ende = Time.time + dauer;
			while (Time.time < ende)
			{
				if (!NochDa(player, door, start))
				{
					Modul.Laufend.Remove(door);
					Meldung("Hacking aborted - too far away.");
					yield break;
				}
				yield return null;
			}

			try
			{
				if (!NochDa(player, door, start) || door.DoorState != EDoorState.Locked)
				{
					yield break;
				}

				bool erfolg = UnityEngine.Random.Range(0, 100) < Modul.Erfolgschance.Value;
				if (erfolg)
				{
					door.Unlock();
					Meldung("Access granted.");
				}
				else
				{
					door.StartCoroutine(door.PlayResultSound(success: false));
					Meldung("Hack failed - try again.");
				}

				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo("Hack attempt on " + door.Id + " (card " + door.KeyId + "): "
						+ (erfolg ? "opened" : "failed"));
				}
			}
			finally
			{
				Modul.Laufend.Remove(door);
			}
		}

		private static bool NochDa(Player player, KeycardDoor door, Vector3 start)
		{
			if ((object)player == null || player == null || !player.HealthController.IsAlive)
			{
				return false;
			}
			if (door == null)
			{
				return false;
			}
			return Vector3.Distance(player.Position, start) <= Modul.MaxAbstand.Value;
		}

		private static void Meldung(string text)
		{
			try
			{
				NotificationManager.DisplayMessageNotification(text);
			}
			catch (Exception)
			{
				// It works without a message too.
			}
		}
	}
}
