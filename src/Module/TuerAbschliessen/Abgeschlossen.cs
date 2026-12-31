// ---------------------------------------------------------------
//  Locked - what we have locked stays closed
//
//  Remembers per raid every door that YOU have bolted via
//  "Abschliessen" (with or without a lock), and lets only
//  you open it again: by key, "Aufschliessen"
//  or kicking it in. Bots cannot get through.
//
//  WHY IT IS NEEDED: vanilla bots do not touch locked
//  doors (BotDoorOpener.InteractionWithDoor only knows Shut and
//  Open, WantPassTheDoor likewise), nor does SAIN
//  (DoorOpener.InteractWithDoor: only Shut/Open). ORBIT, however,
//  breaks open locked doors for PMCs, and does so bypassing
//  the game rules:
//    - WorldInteractiveObject.Unlock() directly (GhostUnlockDoor,
//      arrival at the destination, RushPlan)
//    - UnlockCoroutine() directly (MULTISTEP card reader)
//    - DoorState = Open plus CurrentAngle directly (SnapDoorOpen,
//      DoorWatch, stuck handling "closed previously-opened door")
//    - LockForInteraction + Interact(Open) (OperationPlan)
//  All these paths end up going through four places of the door:
//  the DoorState setter, SetDoorState, Unlock and KickOpen - and
//  the CurrentAngle setter, which rotates the door leaf. That is exactly
//  where the block sits. In addition we tell ORBIT "no" via its
//  own query MultiStepAccess.CanForceUnlock - that way
//  ORBIT does not even plan a path through our door.
//
//  WHO MAY: only your own player. If they start an interaction at one of our
//  doors (MovementContext.StartInteraction for
//  unlocking with a key, StartDoorBreak for kicking it in),
//  the door gets a permit for a few seconds. Bots
//  run through the same methods, but have IsYourPlayer=false.
//
//  AI NAVIGATION: Lock() writes via the DoorState setter, which
//  fires OnDoorStateChanged. NavMeshDoorLink hangs on that, and
//  DrakiaXYZ-Waypoints switches on the Carver_Closed there for locked
//  doors (DoorLinkStateChangePatch) - the NavMesh is then
//  closed at the door, bots plan around it.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Text;
using Comfort.Common;
using Cutscene;
using EFT;
using EFT.GameTriggers;
using EFT.GlobalEvents;
using EFT.Interactive;
using HarmonyLib;
using UnityEngine;

namespace KaansQoL.TuerAbschliessen
{
	internal static class Abgeschlossen
	{
		// How long a permit lasts. Kicking in and unlocking with a
		// key need less than three seconds to reach the final state.
		private const float FreigabeSekunden = 8f;

		// Only ORBIT breaks open locked doors. Without it nothing is rejected, so that other
		// door mods (master keys, opening doors by key) work on our doors too.
		internal static bool OrbitDa;

		private static readonly HashSet<WorldInteractiveObject> _unsere = new HashSet<WorldInteractiveObject>();

		private static readonly Dictionary<WorldInteractiveObject, float> _freigabeBis = new Dictionary<WorldInteractiveObject, float>();

		private static readonly Dictionary<WorldInteractiveObject, float> _letzteMeldung = new Dictionary<WorldInteractiveObject, float>();

		private static GameWorld _welt;

		private static HashSet<WorldInteractiveObject> _skriptTueren;

		private static HashSet<string> _skriptTuerIds;

		// New raid, new doors: forget everything.
		private static void WeltPruefen()
		{
			GameWorld welt = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
			// IL2CPP: do not compare wrappers with ReferenceEquals.
			if (welt?.Pointer == _welt?.Pointer)
			{
				return;
			}
			_welt = welt;
			_unsere.Clear();
			_freigabeBis.Clear();
			_letzteMeldung.Clear();
			_skriptTueren = null;
			_skriptTuerIds = null;
		}

		internal static void Merken(WorldInteractiveObject tuer)
		{
			WeltPruefen();
			_unsere.Add(tuer);
			_freigabeBis.Remove(tuer);
		}

		internal static bool IstUnsere(WorldInteractiveObject tuer)
		{
			return _unsere.Count != 0 && (object)tuer != null && _unsere.Contains(tuer);
		}

		internal static void Freigeben(WorldInteractiveObject tuer)
		{
			if (IstUnsere(tuer))
			{
				_freigabeBis[tuer] = Time.time + FreigabeSekunden;
			}
		}

		internal static void FreigabeBeenden(WorldInteractiveObject tuer)
		{
			if (_freigabeBis.Count != 0 && (object)tuer != null)
			{
				_freigabeBis.Remove(tuer);
			}
		}

		// Closed means: bolted - or in the middle of an interaction that
		// was started from "bolted".
		private static bool IstZu(WorldInteractiveObject tuer)
		{
			EDoorState zustand = tuer.DoorState;
			return zustand == EDoorState.Locked
				|| (zustand == EDoorState.Interacting && tuer.FallbackState == EDoorState.Locked);
		}

		// true = reject this access.
		internal static bool Abweisen(WorldInteractiveObject tuer, string was)
		{
			if (!OrbitDa || !IstUnsere(tuer) || !Modul.BotsAussperren.Value || !IstZu(tuer))
			{
				return false;
			}
			if (_freigabeBis.TryGetValue(tuer, out float bis) && Time.time <= bis)
			{
				return false;
			}
			Melden(tuer, was);
			return true;
		}

		// After every state change: if the door is open again or
		// only shut, it no longer belongs to us.
		internal static void NachZustand(WorldInteractiveObject tuer)
		{
			if (!IstUnsere(tuer))
			{
				return;
			}
			EDoorState zustand = tuer.DoorState;
			if (zustand == EDoorState.Open || zustand == EDoorState.Shut)
			{
				_unsere.Remove(tuer);
				_freigabeBis.Remove(tuer);
				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo("Door " + tuer.Id + " is " + zustand + " again - no longer blocked.");
				}
			}
		}

		private static void Melden(WorldInteractiveObject tuer, string was)
		{
			if (!Modul.Protokoll.Value)
			{
				return;
			}
			// At most every two seconds per door - CurrentAngle would
			// otherwise be reported every frame.
			if (_letzteMeldung.TryGetValue(tuer, out float zuletzt) && Time.time - zuletzt < 2f)
			{
				return;
			}
			_letzteMeldung[tuer] = Time.time;
			Modul.Log.LogInfo("Rejected at " + tuer.Id + ": " + was + " - caller: " + Aufrufer());
		}

		// The first foreign callers - shows during testing WHO
		// tried it (ORBIT, SAIN, game).
		private static string Aufrufer()
		{
			try
			{
				System.Diagnostics.StackFrame[] rahmen = new System.Diagnostics.StackTrace(3, false).GetFrames();
				if (rahmen == null)
				{
					return "?";
				}
				StringBuilder sb = new StringBuilder();
				int n = 0;
				for (int i = 0; i < rahmen.Length && n < 4; i++)
				{
					System.Reflection.MethodBase m = rahmen[i].GetMethod();
					if (m == null || m.DeclaringType == null || m.DeclaringType.Namespace == "TuerAbschliessen")
					{
						continue;
					}
					if (n > 0)
					{
						sb.Append(" <- ");
					}
					sb.Append(m.DeclaringType.FullName).Append('.').Append(m.Name);
					n++;
				}
				return sb.ToString();
			}
			catch
			{
				return "?";
			}
		}

		// -----------------------------------------------------------
		//  Which doors WITHOUT a lock may be locked?
		//
		//  Only ordinary doors (Door, SlidingDoor). Not:
		//   - KeycardDoor (own menu method, card reader),
		//     DoorSwitch (opening triggers a switch)
		//   - Doors the game itself has bolted without a key
		//     (InitialDoorState Locked): power, quest and
		//     kick-only doors
		//   - Doors with TriggersMap (state triggers game events)
		//   - Doors that a script remote-controls or watches:
		//     Switch.Door (power/gates), HandlerInteractable (triggers,
		//     e.g. quests), InteractiveProxy (card reader proxy),
		//     cutscenes, Lighthouse Keeper, quest events
		//     (SpecificDoorStateChangeEventGenerator,
		//     DoorInteractingEventFilter)
		//   - Special contexts (specificInteractionContext, e.g. keepers)
		//   - broken, locked or disabled doors
		//  Exit doors (ExfiltrationDoor) and transits are not Door
		//  at all and never end up in this menu.
		// -----------------------------------------------------------
		internal static bool OhneSchlossAbschliessbar(Door tuer, out string grund)
		{
			Type typ = tuer.GetType();
			if (typ != typeof(Door) && typ != typeof(SlidingDoor))
			{
				grund = "type " + typ.Name;
				return false;
			}
			if (!tuer.Operatable || tuer.NoInteractionsAllowed || tuer.IsBroken
				|| !tuer.enabled || !tuer.gameObject.activeInHierarchy)
			{
				grund = "not operable";
				return false;
			}
			if (tuer.specificInteractionContext != ESpecificInteractionContext.None)
			{
				grund = "special context " + tuer.specificInteractionContext;
				return false;
			}
			if (tuer.InitialDoorState == EDoorState.Locked)
			{
				grund = "locked by the game without a key";
				return false;
			}
			if (tuer.TriggersMap != null && tuer.TriggersMap.Length > 0)
			{
				grund = "fires a trigger";
				return false;
			}
			SkriptTuerenSammeln();
			if (_skriptTueren.Contains(tuer) || (!string.IsNullOrEmpty(tuer.Id) && _skriptTuerIds.Contains(tuer.Id)))
			{
				grund = "controlled by a script";
				return false;
			}
			grund = null;
			return true;
		}

		// Once per raid, only when it is needed.
		private static void SkriptTuerenSammeln()
		{
			WeltPruefen();
			if (_skriptTueren != null)
			{
				return;
			}
			HashSet<WorldInteractiveObject> tueren = new HashSet<WorldInteractiveObject>();
			HashSet<string> ids = new HashSet<string>();
			try
			{
				foreach (Switch schalter in UnityEngine.Object.FindObjectsOfType<Switch>(true))
				{
					Dazu(tueren, schalter.Door);
				}
				foreach (HandlerInteractable h in UnityEngine.Object.FindObjectsOfType<HandlerInteractable>(true))
				{
					Dazu(tueren, h._interactable);
					if (!string.IsNullOrEmpty(h._interactableId))
					{
						ids.Add(h._interactableId);
					}
				}
				foreach (InteractiveProxy p in UnityEngine.Object.FindObjectsOfType<InteractiveProxy>(true))
				{
					Dazu(tueren, p.Link);
				}
				foreach (InteractiveObjectCutsceneTrigger c in UnityEngine.Object.FindObjectsOfType<InteractiveObjectCutsceneTrigger>(true))
				{
					Dazu(tueren, c.interactiveObject);
				}
				foreach (LighthouseKeeperZone z in UnityEngine.Object.FindObjectsOfType<LighthouseKeeperZone>(true))
				{
					Dazu(tueren, z._keeperEntranceDoor);
				}
				foreach (SpecificDoorStateChangeEventGenerator g in UnityEngine.Object.FindObjectsOfType<SpecificDoorStateChangeEventGenerator>(true))
				{
					Dazu(tueren, g._targetDoor);
				}
				foreach (DoorInteractingEventFilter f in UnityEngine.Object.FindObjectsOfType<DoorInteractingEventFilter>(true))
				{
					Dazu(tueren, f._doorForTracking);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: searching script doors - " + ex);
			}
			_skriptTueren = tueren;
			_skriptTuerIds = ids;
			if (Modul.Protokoll.Value)
			{
				Modul.Log.LogInfo("Script doors in this raid: " + tueren.Count + " (+ " + ids.Count + " trigger IDs) - cannot be locked without a lock.");
			}
		}

		private static void Dazu(HashSet<WorldInteractiveObject> tueren, WorldInteractiveObject tuer)
		{
			if (tuer != null)
			{
				tueren.Add(tuer);
			}
		}
	}

	// ---------------------------------------------------------------
	//  The block itself
	// ---------------------------------------------------------------

	// Permit for your own player: unlocking with a key and
	// every other normal interaction ...
	internal class FreigabeBedienen : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(MovementContext), nameof(MovementContext.StartInteraction));
		}

		[PatchPrefix]
		internal static void Vorher(MovementContext __instance, WorldInteractiveObject interactive)
		{
			if (__instance._player != null && __instance._player.IsYourPlayer)
			{
				Abgeschlossen.Freigeben(interactive);
			}
		}
	}

	// ... and kicking it in.
	internal class FreigabeEintreten : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(MovementContext), nameof(MovementContext.StartDoorBreak));
		}

		[PatchPrefix]
		internal static void Vorher(MovementContext __instance, WorldInteractiveObject interactive)
		{
			if (__instance._player != null && __instance._player.IsYourPlayer)
			{
				Abgeschlossen.Freigeben(interactive);
			}
		}
	}

	// Misstep: the door falls straight back to "bolted", the
	// permit is used up.
	internal class FreigabeNachFehltritt : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Door), nameof(Door.FailBreach));
		}

		[PatchPostfix]
		internal static void Nachher(Door __instance)
		{
			Abgeschlossen.FreigabeBeenden(__instance);
		}
	}

	// 1) Every state change goes through this setter - including
	//    LockForInteraction, UnlockCoroutine and ORBIT's
	//    "DoorState = Open".
	internal class SperreZustand : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.PropertySetter(typeof(Door), nameof(Door.DoorState));
		}

		[PatchPrefix]
		internal static bool Vorher(Door __instance, EDoorState value)
		{
			if (value == EDoorState.Locked)
			{
				return true;
			}
			return !Abgeschlossen.Abweisen(__instance, "DoorState = " + value);
		}

		[PatchPostfix]
		internal static void Nachher(Door __instance)
		{
			Abgeschlossen.NachZustand(__instance);
		}
	}

	// 2) Opening/closing with animation: SetDoorState starts the
	//    rotation of the door leaf before the state is set.
	internal class SperreSetDoorState : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(WorldInteractiveObject), nameof(WorldInteractiveObject.SetDoorState));
		}

		[PatchPrefix]
		internal static bool Vorher(WorldInteractiveObject __instance, EDoorState state)
		{
			if (state == EDoorState.Locked)
			{
				return true;
			}
			return !Abgeschlossen.Abweisen(__instance, "SetDoorState(" + state + ")");
		}
	}

	// 3) Unlocking.
	internal class SperreUnlock : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(WorldInteractiveObject), nameof(WorldInteractiveObject.Unlock));
		}

		[PatchPrefix]
		internal static bool Vorher(WorldInteractiveObject __instance)
		{
			return !Abgeschlossen.Abweisen(__instance, "Unlock()");
		}
	}

	// 4) Kicking in.
	internal class SperreEintreten : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			// KickOpen(bool) calls this overload - one place is enough.
			return AccessTools.Method(typeof(Door), nameof(Door.KickOpen),
				new Type[] { typeof(Vector3), typeof(bool) });
		}

		[PatchPrefix]
		internal static bool Vorher(Door __instance)
		{
			return !Abgeschlossen.Abweisen(__instance, "KickOpen");
		}
	}

	// 5) The door leaf itself: after "DoorState = Open" ORBIT
	//    also rotates it open directly. While the door is bolted,
	//    it stays in the frame.
	internal class SperreWinkel : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.PropertySetter(typeof(WorldInteractiveObject), nameof(WorldInteractiveObject.CurrentAngle));
		}

		[PatchPrefix]
		internal static void Vorher(WorldInteractiveObject __instance, ref float value)
		{
			WinkelHalten(__instance, ref value);
		}

		internal static void WinkelHalten(WorldInteractiveObject tuer, ref float value)
		{
			if (!Abgeschlossen.IstUnsere(tuer) || tuer.DoorState != EDoorState.Locked)
			{
				return;
			}
			float zu = tuer.GetAngle(EDoorState.Locked);
			if (Mathf.Approximately(value, zu))
			{
				return;
			}
			if (Abgeschlossen.Abweisen(tuer, "CurrentAngle = " + value.ToString("F0")))
			{
				value = zu;
			}
		}
	}

	// SlidingDoor overrides the setter without calling the base.
	internal class SperreWinkelSchiebetuer : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.PropertySetter(typeof(SlidingDoor), nameof(SlidingDoor.CurrentAngle));
		}

		[PatchPrefix]
		internal static void Vorher(SlidingDoor __instance, ref float value)
		{
			SperreWinkel.WinkelHalten(__instance, ref value);
		}
	}

	// 6) ORBIT specifically: its own question "may a PMC break open this
	//    door?" (MultiStepAccess.CanForceUnlock). With "no"
	//    ORBIT treats our door like a power-locked one: no
	//    path is planned through it, no destination assigned behind it.
	//    Only set if ORBIT is loaded (Modul.Awake).
	internal class OrbitSperre : ModulePatch
	{
		internal const string OrbitGuid = "com.chazut.orbit";

		// ORBIT does not exist for SPT 5.0 yet - it is only switched on
		// if it is loaded (Plugin.Load).
		private static MethodInfo Finden()
		{
			Type typ = AccessTools.TypeByName("Orbit.Systems.MultiStepAccess");
			MethodInfo ziel = typ == null ? null
				: AccessTools.Method(typ, "CanForceUnlock", new Type[] { typeof(Door) });
			return ziel == null || ziel.ReturnType != typeof(bool) ? null : ziel;
		}

		protected override MethodBase GetTargetMethod()
		{
			return Finden();
		}

		internal static void Anwenden(Action<ModulePatch> aktivieren)
		{
			if (Finden() == null)
			{
				Modul.Log.LogWarning("Lock doors: ORBIT loaded, but MultiStepAccess.CanForceUnlock(Door) not found - "
					+ "the block at the door still works, ORBIT just keeps planning paths through it.");
				return;
			}
			aktivieren(new OrbitSperre());
			Modul.Log.LogInfo("Lock doors: ORBIT detected - locked doors are off limits for ORBIT.");
		}

		[PatchPostfix]
		internal static void Nachher(Door door, ref bool __result)
		{
			if (__result && Modul.BotsAussperren.Value && Abgeschlossen.IstUnsere(door) && door.DoorState == EDoorState.Locked)
			{
				__result = false;
			}
		}
	}
}
