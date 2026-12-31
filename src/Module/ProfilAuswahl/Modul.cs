// ---------------------------------------------------------------
//  Skip profile selection  -  NEW in Kaan's QoL 2.6.2
//
//  SPT 5.0 shows "Select profile and mode" on every game start,
//  although only the PvE zone can be selected.
//
//  WHERE THE LEVER IS: on startup the game asks
//  TarkovApplication.ShowCharacterSelectionScreen() for the choice and
//  waits for the answer (a task). The prefix answers "PvE" right away,
//  so the screen never opens. If that fails, the PvE card is submitted
//  on the open screen instead. If the PvE profile cannot be selected
//  (for example a new account without a character), or the screen is
//  opened from the menu later, the game's own screen runs untouched.
// ---------------------------------------------------------------
using System;
using System.Reflection;
using BepInEx.Configuration;
using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using Auswahl = EFT.UI.CharacterSelectionScreen.CharacterSelectionResult;

namespace KaansQoL.ProfilAuswahl
{
	internal sealed class ProfilAuswahlModule : QolModule
	{
		public override string Id => "ProfilAuswahl";

		public override string Section => "26 Skip Profile Selection";

		public override string Beschreibung =>
			"Skips the screen \"Select profile and mode\" on game start and loads straight into the PvE zone. "
			+ "The screen still opens when you call it up from the menu. Counts from the next game start.";

		protected override void BindSettings(ConfigFile cfg)
		{
		}

		public override void Apply()
		{
			Aktivieren(new AbfragePatch());
			Aktivieren(new BildschirmPatch());
		}

		public override void Entfernt()
		{
			Ersatz.Vergessen();
		}

		public override void Tick()
		{
			Ersatz.Tick();
		}
	}

	/// <summary>Answers the game's question before the screen opens.</summary>
	internal class AbfragePatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(TarkovApplication), nameof(TarkovApplication.ShowCharacterSelectionScreen));
		}

		[PatchPrefix]
		private static bool Prefix(CharacterSelectionDataResponse data, bool startupFlow,
			ref Il2CppSystem.Threading.Tasks.Task<Auswahl> __result)
		{
			Ersatz.Vergessen();
			if (!startupFlow)
			{
				return true;
			}
			CharacterSelectionProfileData pve = null;
			try
			{
				if (data == null || !data.TryGetValue(EGameMode.Pve, out pve) || pve == null
					|| !pve.HasProfile || !pve.IsSelectable)
				{
					Plugin.Log.LogInfo("Skip Profile Selection: no selectable PvE profile, the screen stays.");
					return true;
				}
				var antwort = new Il2CppSystem.Threading.Tasks.Task<Auswahl>(new Auswahl(EGameMode.Pve, pve, false));
				// Read back: only hand over an answer that really arrived.
				Auswahl probe = antwort.IsCompleted ? antwort.Result : null;
				if (probe != null && !probe.Cancelled && probe.GameMode == EGameMode.Pve
					&& probe.ProfileData != null && probe.ProfileData.ProfileId == pve.ProfileId)
				{
					__result = antwort;
					Plugin.Log.LogInfo("Skip Profile Selection: PvE chosen, screen skipped.");
					return false;
				}
				Plugin.Log.LogWarning("Skip Profile Selection: direct answer not usable, choosing on the screen instead.");
			}
			catch (Exception ex)
			{
				Plugin.Log.LogWarning("Skip Profile Selection: direct answer failed, choosing on the screen instead: " + ex);
			}
			Ersatz.Vormerken(pve);
			return true;
		}
	}

	/// <summary>Only for the second way: remembers the open screen.</summary>
	internal class BildschirmPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(CharacterSelectionScreen), nameof(CharacterSelectionScreen.Show),
				new[] { typeof(CharacterSelectionScreen.CharacterSelectionScreenController) });
		}

		[PatchPostfix]
		private static void Danach(CharacterSelectionScreen.CharacterSelectionScreenController controller)
		{
			Ersatz.Offen(controller);
		}
	}

	/// <summary>Second way: submit the PvE card on the open screen, once.</summary>
	internal static class Ersatz
	{
		private static CharacterSelectionProfileData _profil;

		private static CharacterSelectionScreen.CharacterSelectionScreenController _steuerung;

		private static int _bilder;

		internal static void Vormerken(CharacterSelectionProfileData profil)
		{
			_profil = profil;
		}

		internal static void Offen(CharacterSelectionScreen.CharacterSelectionScreenController steuerung)
		{
			if (_profil != null)
			{
				_steuerung = steuerung;
				_bilder = 0;
			}
		}

		internal static void Vergessen()
		{
			_profil = null;
			_steuerung = null;
		}

		internal static void Tick()
		{
			// A few frames later, so that the screen has finished opening.
			if (_steuerung == null || _profil == null || ++_bilder < 5)
			{
				return;
			}
			var steuerung = _steuerung;
			var profil = _profil;
			Vergessen();
			try
			{
				steuerung.Submit(EGameMode.Pve, profil);
				Plugin.Log.LogInfo("Skip Profile Selection: PvE chosen on the screen.");
			}
			catch (Exception ex)
			{
				Plugin.Log.LogError("Skip Profile Selection: " + ex);
			}
		}
	}
}
