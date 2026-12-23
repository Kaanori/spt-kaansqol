// ---------------------------------------------------------------
//  View direction
//
//  With the look-around key held (out of the box the middle mouse button)
//  only the head turns. If you let go, the game brings the head
//  back to the front. This plugin turns it around: on release
//  the BODY turns into the direction you are currently
//  looking - the camera stays put.
//
//  WHERE THE LEVER IS: the head rotation is in Player._horizontal
//  (left/right) and Player._vertical (up/down). Releasing the
//  key triggers ECommand.ResetLookDirection, which only sets
//  _resetLook = true. In the next Player.Look() that is
//  evaluated and the head eases back to 0 via Lerp.
//
//  We hook in BEFORE Player.Look(): if _resetLook is pending, we pass
//  the head angle on to the body via Player.Rotate() and
//  set it to 0. Then there is nothing left to bring back.
//
//  SIGN: Look() calculates _horizontal -= MausX, Rotate() by contrast
//  yaw += MausX. That is why -_horizontal goes into the body.
//  Up/down run in the same direction, there the head angle actually
//  displayed (with the damping from Look()) is taken.
//
//  Configurable under F12 -> 02 Turn To Look Direction.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace KaansQoL.Blickrichtung
{
    internal sealed class BlickrichtungModule : QolModule
    {
        public override string Id => "Blickrichtung";

        public override string Section => "02 Turn To Look Direction";

        public override string Beschreibung =>
            "On releasing the look-around key (middle mouse) the body turns to the look direction instead of the head snapping back.";

        public override string AlteGuid => "kaan.blickrichtung";

        public override string AlterName => "Blickrichtung";

        public override MigRow[] Umzug => new[]
        {
            new MigRow("Allgemein", "Aktiv", "Enabled"),
            new MigRow("Allgemein", "Hoehe uebernehmen", "Adopt pitch")
        };

        protected override void BindSettings(ConfigFile cfg)
        {
            Modul.Aktiv = Enabled;
            Modul.HoeheUebernehmen = Cfg.Bind(cfg, Section, "Adopt pitch", true,
                "Also adopt looking up/down. Off = left/right only, the pitch snaps back.");
        }

        public override void Apply(){
            Aktivieren(new LookPatch());
        }
    }

    internal static class Modul
    {
        internal static ConfigEntry<bool> Aktiv;
        internal static ConfigEntry<bool> HoeheUebernehmen;
    }

    internal class LookPatch : ModulePatch
    {
    	protected override MethodBase GetTargetMethod()
    	{
    		return AccessTools.Method(typeof(Player), nameof(Player.Look));
    	}

        [PatchPrefix]
        private static void Prefix(Player __instance)
        {
            if (!Modul.Aktiv.Value || !__instance._resetLook || !__instance.IsYourPlayer)
                return;

            float gier = -__instance._horizontal;
            float nick = Modul.HoeheUebernehmen.Value ? __instance.HeadRotation.x : 0f;
            if (Mathf.Abs(gier) < 0.01f && Mathf.Abs(nick) < 0.01f)
                return;

            // ignoreClamp: otherwise the rotation speed per frame
            // (and the mouse sensitivity) limits the angle and the body
            // only turns part of the way.
            __instance.Rotate(new Vector2(gier, nick), ignoreClamp: true);

            __instance._horizontal = 0f;
            if (Modul.HoeheUebernehmen.Value)
                __instance._vertical = 0f;
        }
    }
}
