// ---------------------------------------------------------------
//  No painkiller filter (No Painkiller Desaturation)
//
//  Takes the grey, desaturated colours away from painkillers. The
//  painkiller itself works unchanged.
//
//  WHERE THE EFFECT ARISES: EffectsController is attached to the camera
//  and only listens to which health effects start and end.
//  For IPainKiller, Init() creates its own accumulator:
//
//      new DesaturateMaskAccumulator(this, cc_Sharpen_0, typeof(IPainKiller))
//
//  While a painkiller is active, its UpdateAmount()
//  pushes MaskDesaturate towards 1 every frame (0.5 per second) and the
//  radius of the mask from 1 to 0.325 (0.2 per second). CC_Sharpen
//  or DesaturateEffect pass both on to the shader as
//  _desatMask/_radius. Nobody else writes MaskDesaturate, and
//  no other health effect runs through this accumulator.
//
//  WHAT HAPPENS HERE: a prefix before UpdateAmount() only redirects the
//  two target values to the idle state, that is, to what the
//  accumulator aims for without painkillers as well. The movement there
//  is done by the game itself, so switching on in the middle of a
//  raid fades out smoothly and nothing gets stuck.
//
//  WHY NOT FURTHER UP:
//  - Not starting the effect (ActiveHealthController): then there would
//    be no freedom from pain.
//  - Intercepting EffectsController.OnEffectStarted: then the
//    effect is also missing in the CC_RadialBlurAccumulator, and that is the one
//    that switches off the pain blur under painkillers.
//  - Intercepting DesaturateMaskAccumulator.AddEffect: does not work live,
//    a running effect would stay in.
//  - Touching CC_Sharpen/DesaturateEffect: that is also where the
//    weather and exhaustion desaturation sit.
//
//  NOT AFFECTED: HealthDesaturate (DesaturateAccumulator, slight
//  desaturation from exhaustion) is its own value in the same
//  shader and has nothing to do with painkillers.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace KaansQoL.KeinSchmerzmittelFilter
{
	internal sealed class KeinSchmerzmittelFilterModule : QolModule
	{
		public override string Id => "KeinSchmerzmittelFilter";

		public override string Section => "07 No Painkiller Filter";

		public override string Beschreibung =>
			"Removes the grey, desaturated colours of painkillers. The painkiller itself keeps working. "
			+ "Takes effect immediately, also during a raid.";

		public override string AlteGuid => "com.kaan.keinschmerzmittelfilter";

		// On switching off, the patch calculates the state back itself (see below).
		public override bool PatchBleibtBeiAus => true;

		public override string AlterName => "KeinSchmerzmittelFilter";

		// The old cfg only had "1. General / Enabled".
		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. General", "Enabled", "Enabled")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			Modul.Eingeschaltet = Enabled;
		}

		public override void Apply(){
			Aktivieren(new MaskenZielPatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> Eingeschaltet;
	}

	internal class MaskenZielPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(EffectsController.DesaturateMaskAccumulator), nameof(EffectsController.DesaturateMaskAccumulator.UpdateAmount));
		}

		private static bool _fehlerGemeldet;

		[PatchPrefix]
		private static void Vorher(EffectsController.DesaturateMaskAccumulator __instance)
		{
			try
			{
				if (Modul.Eingeschaltet.Value)
				{
					__instance.MaxEffectValue = 0f;
					__instance._desaturateRadius = __instance._maxDesaturateRadius;
					// The end of ONE of two painkillers sets this flag.
					// At mask 0, UpdateAmount would then switch the accumulator off
					// although one is still running, and switching off the mod would have
					// no effect until the next painkiller.
					if (__instance.ActiveEffects.Count > 0)
					{
						__instance._restoreDesaturateMask = false;
					}
				}
				else if (__instance.MaxEffectValue == 0f && __instance.ActiveEffects.Count > 0)
				{
					// Just switched off: the game recalculates its targets.
					// Without this mod this state does not exist, otherwise nothing
					// runs here.
					__instance.UpdateMaxEffectValue();
				}
			}
			catch (Exception fehler)
			{
				if (!_fehlerGemeldet)
				{
					_fehlerGemeldet = true;
					Modul.Log.LogError("Painkiller desaturation patch failed: " + fehler);
				}
			}
		}
	}
}
