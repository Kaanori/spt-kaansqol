// ---------------------------------------------------------------
//  SchlossBedienung - locking and unlocking via the
//  game's interaction path (since 1.1.1)
//
//  HOW THE GAME UNLOCKS (InteractionContextHelper.TryAddUnlock):
//      Player.StartInteraction(tuer, UnlockResult, ...)
//        -> MovementContext.StartInteraction: get
//           InteractionParameters (Door.GetInteractionParameters: on a
//           bolted door AnimationId = DoorKeyOpenInteraction,
//           grip for "Locked"), LockForInteraction
//        -> DoorInteractState: hand to the lock (LayHand), after 1 s
//           key into the hand (BaseUpdate -> SpawnInHands, during which
//           the key jingles: GUISounds sound "pickup" of the
//           key), then ExecuteInteraction -> Door.Interact
//        -> Door.Interact(Unlock) -> Unlock() -> UnlockCoroutine
//           -> LockHandle.OpenCoroutine(): THE lock sound. The
//              lock cylinder (the door's DoorHandle "LockHandle")
//              turns and plays DownSound (immediately) and UpSound
//              (after half the OpenAnimation), both via BetterAudio,
//              rolloff 14, volume 0.8, at the cylinder.
//      So the sound belongs to the DOOR (its LockHandle), not to the
//      key and not to the UnlockResult. From the key comes only
//      the jingling when taking it into the hand.
//
//  WHAT WE MAKE OF IT: locking and unlocking run
//  the same way via Player.StartInteraction - with our own result
//  types, so that we recognise them again along the way:
//   - AbschliessErgebnis (EInteractionType.Lock). Door.Interact
//     does not know Lock (the switch there only has Open, Close,
//     Unlock, Breach - the base class would have Lock). We add
//     exactly this case: turn the cylinder as when unlocking
//     (LockHandle.OpenCoroutine, same sound), then Lock().
//   - AufschliessErgebnis (an UnlockResult without a key, as
//     the game itself builds it in WorldInteractiveObject.Interact(Unlock)).
//     Door.Interact(Unlock) runs unchanged -> Unlock().
//  Plus the same hand animation: when a locking
//  interaction starts, Door.GetInteractionParameters returns the values
//  the game would return on the same door in state Locked
//  (key animation, lock grip). And with a key, it comes
//  into the hand after 1 s as when unlocking.
//
//  DOORS WITHOUT A CYLINDER (LockHandle missing or silent - practically
//  all doors without a lock): there the game also sounds like
//  nothing when unlocking. So that it still sounds like
//  unlocking, we play the sounds of a real cylinder from
//  the same map (the most frequent one), with the same values as
//  DoorHandle.OpenCoroutine and at the door handle.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Il2CppInterop.Runtime.Injection;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using EFT.Interactive;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace KaansQoL.TuerAbschliessen
{
	// Lock via the interaction path. Key may be null (door without
	// a lock, or "Schluessel noetig" off) - then the hand stays empty.
	internal sealed class AbschliessErgebnis : InteractionResult
	{
		public KeyComponent Key;

		public AbschliessErgebnis(IntPtr pointer)
			: base(pointer)
		{
		}

		public AbschliessErgebnis(KeyComponent key)
			: base(ClassInjector.DerivedConstructorPointer<AbschliessErgebnis>())
		{
			ClassInjector.DerivedConstructorBody(this);
			ClassInjector.InvokeBaseConstructor<InteractionResult>(this, EInteractionType.Lock);
			Key = key;
		}
	}

	// Unlock without a key. Must be an UnlockResult: Door.Interact
	// casts to it on Unlock (Succeed).
	internal sealed class AufschliessErgebnis : UnlockResult
	{
		public AufschliessErgebnis(IntPtr pointer)
			: base(pointer)
		{
		}

		public AufschliessErgebnis()
			: base(ClassInjector.DerivedConstructorPointer<AufschliessErgebnis>())
		{
			ClassInjector.DerivedConstructorBody(this);
			// (key, discardResult, succeed, keyChargeConsumed = the game's default)
			ClassInjector.InvokeBaseConstructor<UnlockResult>(this, null, null, true, true);
		}
	}

	internal static class SchlossBedienung
	{
		// The door for which a locking interaction is just starting.
		// Only set during the call of Player.StartInteraction.
		internal static Door Startet;

		internal static void Abschliessen(Player spieler, Door tuer, KeyComponent schluessel)
		{
			Startet = tuer;
			try
			{
				spieler.StartInteraction(tuer, new AbschliessErgebnis(schluessel), null);
			}
			finally
			{
				Startet = null;
			}
		}

		internal static void Aufschliessen(Player spieler, Door tuer)
		{
			// The permit for our block is given by the prefix on
			// MovementContext.StartInteraction (only IsYourPlayer).
			spieler.StartInteraction(tuer, new AufschliessErgebnis(), null);
		}

		// Started from Door.Interact as soon as the hand is at the lock
		// (same moment as Unlock()).
		internal static IEnumerator Abschliessvorgang(Door tuer)
		{
			if (HatSchlossKlang(tuer))
			{
				// Exactly what UnlockCoroutine does before the state change.
				yield return tuer.LockHandle.OpenCoroutine();
			}
			else
			{
				Ersatzklang(tuer);
			}

			// Opened by someone else in the meantime? Then do not
			// bolt any more. Interacting = still our interaction.
			EDoorState zustand = tuer.DoorState;
			if (zustand != EDoorState.Interacting && zustand != EDoorState.Shut)
			{
				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo("Locking aborted: " + tuer.Id + " is now " + zustand);
				}
				yield break;
			}

			tuer.Lock();

			if (tuer.DoorState == EDoorState.Locked)
			{
				Abgeschlossen.Merken(tuer);
			}

			if (Modul.Protokoll.Value)
			{
				Modul.Log.LogInfo("Locked: " + tuer.Id + " ("
					+ (string.IsNullOrEmpty(tuer.KeyId) ? "no lock" : "key " + tuer.KeyId)
					+ ", sound " + (HatSchlossKlang(tuer) ? "cylinder" : "substitute") + ")");
			}
		}

		// Does the door have a cylinder that sounds when unlocking?
		internal static bool HatSchlossKlang(WorldInteractiveObject tuer)
		{
			DoorHandle zylinder = tuer.LockHandle;
			return zylinder != null
				&& ((zylinder.DownSound != null && zylinder.DownSound.Length != 0)
					|| (zylinder.UpSound != null && zylinder.UpSound.Length != 0));
		}

		// -----------------------------------------------------------
		//  Replacement sound for doors without a (sounding) cylinder
		// -----------------------------------------------------------

		private static GameWorld _welt;

		private static DoorHandle _vorlage;

		private static bool _vorlageGesucht;

		internal static void Ersatzklang(Door tuer)
		{
			DoorHandle vorlage = Vorlage();
			if (vorlage == null || !MonoBehaviourSingleton<BetterAudio>.Instantiated)
			{
				return;
			}
			// The cylinder would sit at the handle; without a handle at the door's
			// sound position (where it also plays opening/closing).
			Vector3 ort = tuer._handle != null ? tuer._handle.transform.position : tuer.GetSoundPos();
			tuer.StartCoroutine(ErsatzklangSpielen(tuer, vorlage, ort));
		}

		// The same sounds, groups, rolloffs, volumes and the same
		// timing as DoorHandle.OpenCoroutine - only without rotation.
		private static IEnumerator ErsatzklangSpielen(Door tuer, DoorHandle vorlage, Vector3 ort)
		{
			Spielen(tuer, vorlage.DownSound, ort, BetterAudio.AudioSourceGroupType.Environment);
			AnimationCurve kurve = vorlage.OpenAnimation;
			if (vorlage.UpSound == null || vorlage.UpSound.Length == 0 || kurve == null || kurve.length == 0)
			{
				yield break;
			}
			yield return new WaitForSeconds(kurve[kurve.length - 1].time / 2f);
			if (tuer != null)
			{
				Spielen(tuer, vorlage.UpSound, ort, BetterAudio.AudioSourceGroupType.InteractiveObjects);
			}
		}

		private static void Spielen(Door tuer, AudioClip[] klaenge, Vector3 ort, BetterAudio.AudioSourceGroupType gruppe)
		{
			if (klaenge == null || klaenge.Length == 0)
			{
				return;
			}
			AudioClip klang = klaenge[UnityEngine.Random.Range(0, klaenge.Length)];
			if (klang == null)
			{
				return;
			}
			// 4.1 called PlayAtPoint(position, sound, distance, group, 14, 0.8f):
			// silent beyond 14 m, volume 0.8, without occlusion test.
			if (CameraManager.Instance.Distance(ort) > 14f)
			{
				return;
			}
			// 5.0-CHECK: PlayAtPoint now takes PlayOptions - whether the default values
			// sound the same as before can only be heard in game.
			PlayOptions optionen = PlayOptions.Default.Clone();
			optionen.volume = 0.8f;
			optionen.occlusionTest = EOcclusionTest.None;
			BetterSource quelle = MonoBehaviourSingleton<BetterAudio>.Instance.PlayAtPoint(ort, klang,
				gruppe, 14, ref optionen);
			if (quelle != null)
			{
				// The game attaches this for real cylinders via
				// OnPlaySound (WorldInteractiveObject.OnAwake).
				tuer.ProcessOcclusion(quelle, ort);
			}
		}

		// The most frequent sounding cylinder of the map - once per raid.
		private static DoorHandle Vorlage()
		{
			GameWorld welt = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
			if (welt?.Pointer != _welt?.Pointer)
			{
				_welt = welt;
				_vorlage = null;
				_vorlageGesucht = false;
			}
			if (_vorlageGesucht)
			{
				return _vorlage;
			}
			_vorlageGesucht = true;
			try
			{
				Dictionary<AudioClip, int> zaehler = new Dictionary<AudioClip, int>();
				Dictionary<AudioClip, DoorHandle> beispiel = new Dictionary<AudioClip, DoorHandle>();
				foreach (Door tuer in UnityEngine.Object.FindObjectsOfType<Door>(true))
				{
					if (tuer is KeycardDoor || !HatSchlossKlang(tuer))
					{
						continue;
					}
					DoorHandle zylinder = tuer.LockHandle;
					AudioClip[] erste = zylinder.DownSound != null && zylinder.DownSound.Length != 0 ? zylinder.DownSound : zylinder.UpSound;
					AudioClip schluessel = erste[0];
					if (schluessel == null)
					{
						continue;
					}
					zaehler.TryGetValue(schluessel, out int n);
					zaehler[schluessel] = n + 1;
					if (!beispiel.ContainsKey(schluessel))
					{
						beispiel[schluessel] = zylinder;
					}
				}
				int bester = 0;
				foreach (KeyValuePair<AudioClip, int> paar in zaehler)
				{
					if (paar.Value > bester)
					{
						bester = paar.Value;
						_vorlage = beispiel[paar.Key];
					}
				}
				if (Modul.Protokoll.Value)
				{
					Modul.Log.LogInfo(_vorlage == null
						? "Substitute sound: no lock cylinder with sound on this map."
						: "Substitute sound: cylinder from " + (_vorlage.transform.parent != null ? _vorlage.transform.parent.name : _vorlage.name)
							+ " (" + bester + " doors sound like this).");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: searching substitute sound - " + ex);
			}
			return _vorlage;
		}
	}

	// ---------------------------------------------------------------
	//  The patches for it
	// ---------------------------------------------------------------

	// 1) Door.Interact: add Lock (missing in Door, the base class
	//    would have it), and the replacement sound when unlocking without a cylinder.
	internal class BedienungAusfuehren : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Door), nameof(Door.Interact), new Type[] { typeof(InteractionResult) });
		}

		[PatchPrefix]
		internal static bool Vorher(Door __instance, InteractionResult interactionResult)
		{
			try
			{
				if (interactionResult is AbschliessErgebnis)
				{
					__instance.StartCoroutine(SchlossBedienung.Abschliessvorgang(__instance));
					return false;
				}
				if (interactionResult is AufschliessErgebnis && !SchlossBedienung.HatSchlossKlang(__instance))
				{
					SchlossBedienung.Ersatzklang(__instance);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Lock doors: Door.Interact - " + ex);
			}
			return true;
		}
	}

	// 2) Hand animation: when a locking interaction starts, the values
	//    that Door.GetInteractionParameters returns on the same door in state
	//    Locked (key animation, lock grip, snap).
	//    Position and view target are the same for Shut and Locked anyway.
	internal class SchlossAnimation : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(Door), nameof(Door.GetInteractionParameters));
		}

		[PatchPostfix]
		internal static void Nachher(Door __instance, Vector3 playerPosition, ref WorldInteractiveObject.InteractionParameters __result)
		{
			if (__instance != SchlossBedienung.Startet)
			{
				return;
			}
			__result.AnimationId = (int)__instance.DoorKeyOpenInteraction;
			__result.Grip = GriffFuerSchloss(__instance, playerPosition);
			__result.Snap = (__instance.Snap & EDoorState.Locked) != 0;
		}

		// WorldInteractiveObject.GetClosestGrip, only with state Locked
		// instead of the current one.
		private static GripPose GriffFuerSchloss(Door tuer, Vector3 position)
		{
			if (tuer.LockHandle != null)
			{
				tuer.LockHandle.DefPos();
			}
			GripPose[] griffe = tuer.Grips;
			if (griffe == null)
			{
				return null;
			}
			float naechster = float.MaxValue;
			GripPose ergebnis = null;
			for (int i = 0; i < griffe.Length; i++)
			{
				if (griffe[i] == null || (griffe[i].DoorState & EDoorState.Locked) == EDoorState.None)
				{
					continue;
				}
				float abstand = (griffe[i].transform.position - position).sqrMagnitude;
				if (!(abstand > naechster))
				{
					naechster = abstand;
					ergebnis = griffe[i];
				}
			}
			return ergebnis;
		}
	}

	// 3) Key in the hand. The game takes it into the hand in DoorInteractState
	//    .BaseUpdate after Key_Spawn_Timing (1 s) - but only for
	//    InteractionType Unlock, and then unchecked via
	//    ((UnlockResult)Result).Key.Item.
	//    - Locking with a key: the same step for us.
	//    - Unlocking without a key: Key is null, the game code would run
	//      into a NullReferenceException every frame. _spawned = true
	//      skips the step (ClearHands at the end checks for null).
	internal class SchluesselInDerHand : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(DoorInteractState), nameof(DoorInteractState.BaseUpdate));
		}

		[PatchPrefix]
		internal static void Vorher(DoorInteractState __instance)
		{
			if (__instance._spawned)
			{
				return;
			}
			InteractionResult ergebnis = __instance.MovementContext.InteractionInfo.Result;
			if (ergebnis is AufschliessErgebnis)
			{
				__instance._spawned = true;
				return;
			}
			if (ergebnis is AbschliessErgebnis abschliessen && abschliessen.Key != null
				&& Time.realtimeSinceStartup - __instance._enterTime > DoorInteractState.Key_Spawn_Timing)
			{
				__instance.MovementContext.SpawnKeyInHands(abschliessen.Key.Item, "Base HumanLDigit21");
				__instance._spawned = true;
			}
		}
	}
}
