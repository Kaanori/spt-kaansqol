// ---------------------------------------------------------------
//  Every door breachable
//
//  The game can breach doors, but only rarely allows it.
//  Four hurdles are in the way, and each one alone is enough for
//  the menu entry to stay grey or the kick to hit nothing:
//
//   1. Two switches per door, set by BSG in the editor:
//      CanBeBreached and CanInteractWithBreach. On most
//      doors at least one of them is false.
//   2. Door.IsBreachAngle - you have to stand roughly head-on.
//   3. Door.BreachSuccessRoll - the door must open AWAY FROM
//      you; from the wrong side it always fails.
//   4. While prone the entry stays grey.
//
//  WHERE THE LEVER IS: the menu entry "Breach" is ALWAYS
//  appended as soon as the door is shut or locked - only
//  its Disabled flag changes. So it is enough to clear this
//  flag instead of overriding the checks
//  one by one.
//
//  Whether the kick succeeds is decided later by a single field:
//  MovementContext.NextBreachResult. In BreachDoorState there is
//      if (MovementContext.NextBreachResult) -> door flies open
//      else                                  -> FailBreach
//  We set this field to true.
//
//  DELIBERATELY NOT PATCHING Door.BreachSuccessRoll: the same
//  method is also queried by BotDoorOpener. Intervening there would
//  open every door to every Scav. Bots have a MovementContext
//  too, though - that is why the patch only acts with IsYourPlayer.
//
//  BOTS: whether a bot breaches is rolled by BotDoorOpener.TryPassCurrentDoor
//  once per door (BREACH_CHANCE_100) into _doBreach. If that is false,
//  it opens the door normally. Exactly this decision is what we set.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using EFT;
using EFT.Interactive;
using EFT.UI;
using HarmonyLib;

namespace KaansQoL.TuerAbschliessen
{
	// 1) Unlock the menu entry.
	internal class EintretenFreischalten : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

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
				if (!Modul.An.Value || !Modul.JedeTuerEintretbar.Value)
				{
					return;
				}
				if (__result == null || __result.Actions == null || (object)door == null)
				{
					return;
				}

				// A door that was kicked open the other way round gets its
				// own opening direction back as soon as it is shut again.
				if (door.DoorState == EDoorState.Shut || door.DoorState == EDoorState.Locked)
				{
					Wegschwingen.Zuruecksetzen(door, false);
				}

				// Pull the two switches along right away: other places in the
				// game query them too.
				door.CanBeBreached = true;
				door.CanInteractWithBreach = true;

				for (int i = 0; i < __result.Actions.Count; i++)
				{
					InteractionAction eintrag = __result.Actions[i];
					if (eintrag == null || eintrag.Name != "Breach")
					{
						continue;
					}
					// A door that the game does not allow operating at all
					// stays blocked - a kick would only hang there.
					eintrag.Disabled = !door.Operatable;
					if (Modul.Protokoll.Value)
					{
						Modul.Log.LogInfo("Kick-in enabled on " + door.Id
							+ " (state " + door.DoorState + ")");
					}
					break;
				}

				if (__result.Actions.Count > 0)
				{
					__result.Error = null;
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: kick-in menu - " + ex);
			}
		}
	}

	// 2) Let the kick succeed.
	internal class EintretenGelingt : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

		internal static MethodBase Ziel()
		{
			return AccessTools.Method(
				typeof(MovementContext),
				nameof(MovementContext.StartDoorBreak),
				new Type[] { typeof(WorldInteractiveObject), typeof(InteractionResult), typeof(Il2CppSystem.Action) });
		}

		// First: a mod that decides the kick itself (ThisIsSparta sets NextBreachResult in its
		// own postfix here) then has the last word, everywhere else the kick succeeds.
		[PatchPostfix]
		[HarmonyPriority(Priority.First)]
		internal static void Nachher(MovementContext __instance, WorldInteractiveObject __0)
		{
			try
			{
				if (!Modul.An.Value || !Modul.EintretenGelingtImmer.Value || __instance == null)
				{
					return;
				}
				// Only your own character - bots go through the same path.
				if (__instance._player == null || !__instance._player.IsYourPlayer)
				{
					return;
				}

				// First the result itself - in BreachDoorState the
				// decision between "door flies open" and "misstep" depends on it.
				__instance.NextBreachResult = true;
				// Then the animation: the original has already set it with the
				// rolled value, otherwise the character visibly kicks
				// past it while the door opens.
				__instance.PlayerAnimatorSetKickSucceed(true);

				// The door is still shut here, the kick lands a moment later.
				if (Modul.TuerSchwingtWeg.Value)
				{
					Wegschwingen.VorDemTritt(__0?.TryCast<Door>(), __instance._player.Position);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: kick-in result - " + ex);
			}
		}
	}

	// 2b) A kicked door swings away from you.
	//
	//  Every door has ONE opening direction (OpenAngle, measured from
	//  CloseAngle around the hinge). Kicked from the side it opens
	//  towards, it would fly through the player. The game never gets
	//  there - from that side the kick always fails - but with
	//  "Kicking in always succeeds" it does.
	//
	//  So before the kick lands we mirror OpenAngle at CloseAngle.
	//  Door.KickOpen, GetAngle(Open/Breaching) and the later closing
	//  all read OpenAngle, so the whole swing follows. The mirrored
	//  value stays while the door is open and is put back when it
	//  is shut again (see the menu patch above).
	internal static class Wegschwingen
	{
		// Door (Unity instance id) -> the angle the map gave it.
		private static readonly System.Collections.Generic.Dictionary<int, float> _eigenerWinkel =
			new System.Collections.Generic.Dictionary<int, float>();
		// Door -> Time.time of the kick that mirrored it.
		private static readonly System.Collections.Generic.Dictionary<int, float> _trittZeit =
			new System.Collections.Generic.Dictionary<int, float>();

		// The menu is refreshed while you still stand in front of the shut
		// door and the leg is on its way. During that time the mirrored
		// angle must stay. No kick animation is that long, and no door is
		// open and shut again that fast.
		private const float TrittDauer = 3f;

		internal static void VorDemTritt(Door tuer, UnityEngine.Vector3 spieler)
		{
			if ((object)tuer == null)
			{
				return;
			}
			// Always judge from the door's own direction.
			Zuruecksetzen(tuer, true);
			if (OeffnetVomSpielerWeg(tuer, spieler))
			{
				return;
			}
			float eigener = tuer.OpenAngle;
			_eigenerWinkel[tuer.GetInstanceID()] = eigener;
			_trittZeit[tuer.GetInstanceID()] = UnityEngine.Time.time;
			tuer.OpenAngle = 2f * tuer.CloseAngle - eigener;
			if (Modul.Protokoll.Value)
			{
				Modul.Log.LogInfo("Kick from the pull side on " + tuer.Id + ": opening angle "
					+ eigener + " -> " + tuer.OpenAngle);
			}
		}

		internal static void Zuruecksetzen(Door tuer, bool sofort)
		{
			if ((object)tuer == null || _eigenerWinkel.Count == 0)
			{
				return;
			}
			int nr = tuer.GetInstanceID();
			if (_eigenerWinkel.TryGetValue(nr, out float eigener))
			{
				if (!sofort && _trittZeit.TryGetValue(nr, out float wann)
					&& UnityEngine.Time.time - wann < TrittDauer)
				{
					return;
				}
				tuer.OpenAngle = eigener;
				_eigenerWinkel.Remove(nr);
				_trittZeit.Remove(nr);
			}
		}

		// Same geometry as Door.BreachSuccessRoll, without its
		// CanBeBreached/Operatable condition.
		private static bool OeffnetVomSpielerWeg(Door tuer, UnityEngine.Vector3 spieler)
		{
			UnityEngine.Vector3 zurTuer = tuer.transform.TransformPoint(tuer.viewTarget1) - spieler;
			UnityEngine.Vector3 vorn = WorldInteractiveObject.GetRotationAxis(tuer.DoorForward, tuer.transform);
			UnityEngine.Vector3 zu = tuer.GetDoorRotation(tuer.GetAngle(EDoorState.Shut)) * vorn;
			UnityEngine.Vector3 auf = tuer.GetDoorRotation(tuer.GetAngle(EDoorState.Open)) * vorn;
			UnityEngine.Vector3 summe = zu + auf;
			UnityEngine.Vector2 a = new UnityEngine.Vector2(zurTuer.x, zurTuer.z).normalized;
			UnityEngine.Vector2 b = new UnityEngine.Vector2(summe.x, summe.z).normalized;
			return UnityEngine.Vector2.Dot(a, b) > 0f;
		}
	}

	// 3) Bots do not breach: pre-empt their dice-roll decision.
	internal class BotsTretenNichtEin : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(BotDoorOpener), nameof(BotDoorOpener.TryPassCurrentDoor));
		}

		[PatchPrefix]
		internal static void Vorher(BotDoorOpener __instance)
		{
			if (Modul.BotsTretenEin.Value || __instance._breachRolledForCurrentDoor)
			{
				return;
			}
			__instance._doBreach = false;
			__instance._breachRolledForCurrentDoor = true;
		}
	}
}
