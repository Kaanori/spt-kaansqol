// ---------------------------------------------------------------
//  Lock door
//
//  Adds the entry "Abschliessen" to the door menu. With it
//  a door that you have unlocked with the key and
//  then closed again can be bolted once more.
//
//  WHY THIS WORKS AT ALL: the game can already do it. In
//  EFT.Interactive.WorldInteractiveObject there is a finished,
//  public method Lock():
//
//      _interaction.ResultState = EDoorState.Locked;
//      DoorState = EDoorState.Locked;
//      CurrentAngle = GetAngle(DoorState);
//
//  EInteractionType.Lock exists too. BSG just never
//  wired up the menu entry: EFT.InteractionContextHelper
//  .GetAvailableActions(GamePlayerOwner, Door) knows exactly
//  OpenDoor, CloseDoor, Breach and the three grey tactical
//  entries. Nothing is rebuilt here - we hook in with
//  a postfix behind this method and put one entry
//  on top.
//
//  Door.Interact(..., EInteractionType.Lock) ALONE RUNS INTO NOTHING.
//  The base class handles Lock, but Door overrides
//  Interact and its switch only knows Open, Close, Unlock and
//  Breach. That is why up to 1.1.0 it was door.Lock() directly - silent, no hand.
//  SINCE 1.1.1 locking and unlocking go through the game's interaction
//  path (Player.StartInteraction), with key animation and
//  the same lock sound as unlocking; the missing
//  Lock case in Door.Interact is added by SchlossBedienung.cs.
//
//  BOTS NOTICE IT: Lock() writes via the DoorState
//  setter, and that fires OnDoorStateChanged as well as
//  DoorStateChanged(). The AI navigation hangs on that.
//
//  KEYCARD DOORS (KeycardDoor) are deliberately left out - they
//  have their own menu method and a different lock.
//
//  SINCE 1.1.0 - DOORS WITHOUT A LOCK (setting, default off):
//  Doors without a KeyId can be locked too. Which ones exactly
//  is decided by Abgeschlossen.OhneSchlossAbschliessbar. The game
//  itself then only offers "Breach" on such a door:
//  InteractionContextHelper.TryAddUnlock aborts immediately on an empty
//  KeyId, an "Unlock" never appears. That is why we add
//  "Aufschliessen" to doors that WE have bolted - it calls
//  the game's Unlock() method (state back to Shut,
//  also via the DoorState setter).
//
//  SINCE 1.1.0 - BOTS: the plugin remembers every door you have locked
//  until the end of the raid; no bot gets it open (see
//  Abgeschlossen.cs).
//
//  Configurable under F12 -> Tuer abschliessen.
// ---------------------------------------------------------------
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace KaansQoL.TuerAbschliessen
{
	internal sealed class TuerAbschliessenModule : QolModule
	{
		public override string Id => "TuerAbschliessen";

		public override string Section => "09 Lock Doors";

		public override string Beschreibung =>
			"Adds \"Lock\" to the door menu, makes every door kickable, and keeps bots out of doors you locked. "
			+ "Switching this off during a raid leaves doors you already locked locked.";

		public override string AlteGuid => "com.kaan.tuerabschliessen";

		public override string AlterName => "TuerAbschliessen";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("1. Allgemein", "Schluessel noetig", "Key required"),
			new MigRow("1. Allgemein", "Jede Tuer eintretbar", "Every door can be kicked in"),
			new MigRow("1. Allgemein", "Eintreten gelingt immer", "Kicking in always succeeds"),
			new MigRow("1. Allgemein", "Bots duerfen eintreten", "Bots may kick in doors"),
			new MigRow("1. Allgemein", "Auch Tueren ohne Schloss abschliessen", "Lock doors without a lock too"),
			new MigRow("1. Allgemein", "Bots respektieren abgeschlossene Tueren", "Bots respect locked doors"),
			new MigRow("2. Anzeige", "Beschriftung", "Label lock"),
			new MigRow("2. Anzeige", "Beschriftung Aufschliessen", "Label unlock"),
			new MigRow("3. Diagnose", "Protokoll", "Write log")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;

			Modul.SchluesselNoetig = Cfg.Bind(cfg, s, "Key required", true,
				"On: only with the matching key in your inventory. "
				+ "Off: every door with a lock can be locked.");

			Modul.JedeTuerEintretbar = Cfg.Bind(cfg, s, "Every door can be kicked in", true,
				"On: \"Kick in\" can be chosen on every closed door - even those the game never meant it for,\n"
				+ "and no matter from which angle you stand in front of it.");

			Modul.EintretenGelingtImmer = Cfg.Bind(cfg, s, "Kicking in always succeeds", true,
				"On: no more missteps. By default the kick always fails when the door opens towards you -\n"
				+ "then you kick the lock instead of the door open.");

			Modul.TuerSchwingtWeg = Cfg.Bind(cfg, s, "Kicked doors swing away from you", true,
				"On: a door you kick in from the side it normally opens towards swings away from you\n"
				+ "instead of through you. It gets its normal direction back once it is shut again.\n"
				+ "Only has an effect together with \"Kicking in always succeeds\".\n"
				+ "Note: the door then opens in a direction the map was not built for, so in some places\n"
				+ "it can visibly stick into a wall or a door frame.");

			Modul.BotsTretenEin = Cfg.Bind(cfg, s, "Bots may kick in doors", false,
				"Off: bots only open doors normally and no longer kick any in.\n"
				+ "On: bots roll the dice as in the unmodified game (BREACH_CHANCE_100 of their difficulty).");

			Modul.AuchOhneSchloss = Cfg.Bind(cfg, s, "Lock doors without a lock too", false,
				"On: ordinary doors without a keyhole can be locked as well.\n"
				+ "Keycard doors, power/switch doors, quest and trigger doors and doors the game locked itself stay excluded.\n"
				+ "Such a door opens again via \"Unlock\" or by kicking it in.");

			Modul.BotsAussperren = Cfg.Bind(cfg, s, "Bots respect locked doors", true,
				"On: a door YOU locked cannot be opened by any bot - neither unlock nor open nor kick in, "
				+ "not even via ORBIT.\n"
				+ "Only matters with the mod ORBIT: other bots do not touch locked doors anyway.\n"
				+ "Applies until the end of the raid or until you open it again yourself.");

			Modul.Beschriftung = Cfg.Bind(cfg, s, "Label lock", "Lock",
				"Text of the menu entry. The game sends menu texts through its translation table; "
				+ "if the text is not in there it is shown unchanged - which is exactly what is wanted here.");

			Modul.BeschriftungAuf = Cfg.Bind(cfg, s, "Label unlock", "Unlock",
				"Text of the menu entry on a door without a lock that you locked.");

			Modul.Protokoll = Cfg.Bind(cfg, s, "Write log", false,
				"Writes every locking action to the BepInEx console - and every rejected attempt "
				+ "of a bot including the caller.");
		}

		public override void Apply()
		{
			Aktivieren(new TuermenuePatch());
			Aktivieren(new FreigabeBedienen());
			Aktivieren(new FreigabeEintreten());
			Aktivieren(new FreigabeNachFehltritt());
			// Always: it also notices when one of our doors is open again. It only rejects with ORBIT.
			Aktivieren(new SperreZustand());
			Aktivieren(new EintretenFreischalten());
			Aktivieren(new EintretenGelingt());
			Aktivieren(new BotsTretenNichtEin());
			Aktivieren(new BedienungAusfuehren());
			Aktivieren(new SchlossAnimation());
			Aktivieren(new SchluesselInDerHand());
			Abgeschlossen.OrbitDa = IL2CPPChainloader.Instance.Plugins.ContainsKey(OrbitSperre.OrbitGuid);
			if (Abgeschlossen.OrbitDa)
			{
				Aktivieren(new SperreSetDoorState());
				Aktivieren(new SperreUnlock());
				Aktivieren(new SperreEintreten());
				Aktivieren(new SperreWinkel());
				Aktivieren(new SperreWinkelSchiebetuer());
				OrbitSperre.Anwenden(Aktivieren);
			}
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> SchluesselNoetig;

		internal static ConfigEntry<string> Beschriftung;

		internal static ConfigEntry<bool> Protokoll;

		internal static ConfigEntry<bool> JedeTuerEintretbar;

		internal static ConfigEntry<bool> EintretenGelingtImmer;

		internal static ConfigEntry<bool> TuerSchwingtWeg;
		internal static ConfigEntry<bool> BotsTretenEin;

		internal static ConfigEntry<bool> AuchOhneSchloss;

		internal static ConfigEntry<bool> BotsAussperren;

		internal static ConfigEntry<string> BeschriftungAuf;
	}

	// Hooks in after the door menu is built.
	internal class TuermenuePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

		// GetAvailableActions exists several times - for crates, car trunks,
		// keycard doors and so on. Instead of writing out the name as a
		// string and hoping for the right overload, we let
		// the compiler pick it: if the game no longer has this method with
		// exactly this signature, the build already fails -
		// and not only the plugin in a running raid.
		internal static MethodBase Ziel()
		{
			Func<GamePlayerOwner, Door, AvailableInteractionState> zeiger =
				InteractionContextHelper.GetAvailableActions;
			return zeiger.Method;
		}

		[PatchPostfix]
		internal static void Nachher(GamePlayerOwner owner, Door door, AvailableInteractionState __result)
		{
			try
			{
				if (!Modul.An.Value)
				{
					return;
				}
				if (__result == null || __result.Actions == null)
				{
					return;
				}
				if ((object)door == null || (object)owner == null || (object)owner.Player == null)
				{
					return;
				}

				bool hatSchloss = !string.IsNullOrEmpty(door.KeyId);

				// Only a closed door can be locked. Open
				// means: close it first.
				if (door.DoorState == EDoorState.Shut)
				{
					if (hatSchloss)
					{
						// Is the matching key in your pocket? GetKey
						// sits in PlayerOwner and does exactly the check that
						// the game also uses for unlocking.
						if (Modul.SchluesselNoetig.Value && owner.GetKey(door) == null)
						{
							return;
						}
					}
					else
					{
						// Without a KeyId the door has no lock at all - only with
						// the extra setting, and only suitable doors.
						if (!Modul.AuchOhneSchloss.Value)
						{
							return;
						}
						if (!Abgeschlossen.OhneSchlossAbschliessbar(door, out string grund))
						{
							if (Modul.Protokoll.Value && door.Id != _letzteAbgelehnte)
							{
								_letzteAbgelehnte = door.Id;
								Modul.Log.LogInfo("Cannot be locked without a lock: " + door.Id + " (" + grund + ")");
							}
							return;
						}
					}

					Door tuer = door;
					GamePlayerOwner besitzer = owner;
					EintragAnhaengen(__result, Modul.Beschriftung.Value, !door.Operatable, delegate
					{
						Abschliessen(besitzer, tuer);
					});
					return;
				}

				// Bolted - and by US? Then it must also open
				// again. The game only offers "Unlock" with a matching
				// key (TryAddUnlock); never without a KeyId.
				if (door.DoorState == EDoorState.Locked && Abgeschlossen.IstUnsere(door))
				{
					if (hatSchloss)
					{
						// With a lock, the key applies as before. Only someone who
						// has "Schluessel noetig" off could lock without a key
						// - they would otherwise have no way back.
						if (Modul.SchluesselNoetig.Value || HatEintrag(__result, "Unlock"))
						{
							return;
						}
					}

					Door tuer = door;
					GamePlayerOwner besitzer = owner;
					EintragAnhaengen(__result, Modul.BeschriftungAuf.Value, !door.Operatable, delegate
					{
						Aufschliessen(besitzer, tuer);
					});
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: building menu - " + ex);
			}
		}

		private static void Abschliessen(GamePlayerOwner owner, Door door)
		{
			try
			{
				// As the game does before unlocking (TryAddUnlock).
				owner.Player.MovementContext.ResetCanUsePropState();

				// With a lock, the hand takes the key along if it
				// is in the pocket ("Schluessel noetig" off: possibly not).
				KeyComponent schluessel = string.IsNullOrEmpty(door.KeyId) ? null : owner.GetKey(door);

				// Via the game's interaction path: hand to the lock,
				// cylinder turns and sounds, then Lock() via the
				// DoorState setter (AI navigation notices it). The door is
				// only remembered once it is really shut
				// (SchlossBedienung.Abschliessvorgang).
				SchlossBedienung.Abschliessen(owner.Player, door, schluessel);

				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo("Locking started: " + door.Id + " ("
						+ (string.IsNullOrEmpty(door.KeyId) ? "no lock" : "key " + door.KeyId
							+ (schluessel == null ? ", not carried" : ""))
						+ ")");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: locking - " + ex);
			}
		}

		private static void Aufschliessen(GamePlayerOwner owner, Door door)
		{
			try
			{
				owner.Player.MovementContext.ResetCanUsePropState();

				// Via the game's interaction path like normal unlocking:
				// key animation, Door.Interact(Unlock) -> Unlock()
				// -> UnlockCoroutine (cylinder sounds, state Shut via
				// the DoorState setter, triggers). The permit for our
				// block is given by the prefix on MovementContext.StartInteraction.
				SchlossBedienung.Aufschliessen(owner.Player, door);

				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo("Unlocking started: " + door.Id
						+ " (sound " + (SchlossBedienung.HatSchlossKlang(door) ? "cylinder" : "substitute") + ")");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: unlocking - " + ex);
			}
		}

		private static string _letzteAbgelehnte;

		private static bool HatEintrag(AvailableInteractionState zustand, string name)
		{
			// Deliberately with an index instead of foreach - the list is still
			// touched elsewhere while the menu is being built.
			for (int i = 0; i < zustand.Actions.Count; i++)
			{
				InteractionAction eintrag = zustand.Actions[i];
				if (eintrag != null && eintrag.Name == name)
				{
					return true;
				}
			}
			return false;
		}

		private static void EintragAnhaengen(AvailableInteractionState zustand, string text, bool grau, Action aktion)
		{
			// No second entry if the method runs through several times.
			if (HatEintrag(zustand, text))
			{
				return;
			}
			zustand.Actions.Add(new InteractionAction
			{
				Name = text,
				Disabled = grau,
				Action = aktion
			});
			// The menu turns grey as long as an error text is
			// set. We have just appended a usable entry.
			zustand.Error = null;
		}
	}
}
