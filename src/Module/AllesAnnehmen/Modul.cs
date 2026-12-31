// ---------------------------------------------------------------
//  Accept everything  -  SPT 4.1.6
//
//  A button in the messages window that collects ALL attachments from ALL
//  traders and puts them straight into the stash. No
//  transfer window, no dragging with the mouse, no clicking
//  through trader by trader.
//
//  How the game does it itself (looked up in the decompiled
//  Assembly-CSharp of SPT 4.1.6):
//    ChatScreen.TransferAll(dialog)
//      -> SocialNetwork.AllAttachmentsFromDialog(id, cb)   fetches the
//         messages of a dialogue with their attachments from the server
//      -> ChatScreen.ProcessRewards(...)                   sorts
//         quest items / normal items / profile bonuses
//      -> TransferItemsScreen.TransferAllItems()           pushes
//         each item into the stash with QuickFindAppropriatePlace +
//         TryRunNetworkTransaction
//  This mod does exactly the same, only across all dialogues
//  and without the windows in between.
// ---------------------------------------------------------------
using BepInEx.Unity.IL2CPP.Configuration;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using EFT.UI.Chat;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace KaansQoL.AllesAnnehmen
{
	internal sealed class AllesAnnehmenModule : QolModule
	{
		internal const string ReceiveAllChatsGuid = "com.maschine.ReceiveAllChats";

		// Patches the same method (ChatScreen.TransferAll) for the same purpose: both would collect at once.
		public override string[] KonfliktPlugins => new[] { ReceiveAllChatsGuid };

		public override string Id => "AllesAnnehmen";

		public override string Section => "04 Accept All";

		public override string Beschreibung =>
			"A button in the messenger window (and a hotkey) that takes ALL trader attachments from ALL traders straight into the stash.";

		public override string AlteGuid => "com.kaan.allesannehmen";

		public override string AlterName => "AllesAnnehmen";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("Bedienung", "Knopf anzeigen", "Show button"),
			new MigRow("Bedienung", "Knopfbeschriftung", "Button label"),
			new MigRow("Bedienung", "Tastenkuerzel", "Hotkey"),
			new MigRow("Bedienung", "Anhang-Knopf umbiegen", "Redirect attachment button"),
			new MigRow("Umfang", "Profilboni mit einloesen", "Also redeem profile bonuses"),
			new MigRow("Umfang", "Alles als gelesen markieren", "Mark everything as read")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;
			Modul.KnopfZeigen = Cfg.Bind(cfg, s, "Show button", true,
				"Puts a button at the top of the messenger window. Off: hotkey only.");
			Modul.KnopfText = Cfg.Bind(cfg, s, "Button label", "ACCEPT ALL", "What is written on the button.");
			Modul.Taste = Cfg.Bind(cfg, s, "Hotkey", new KeyboardShortcut(KeyCode.F9),
				"Only works while the messenger window is open. Also works if the button could not be placed.");
			Modul.AnhangKnopfUmbiegen = Cfg.Bind(cfg, s, "Redirect attachment button", true,
				"The paperclip button next to every trader (tooltip \"Accept All\") then clears ALL traders at once, "
				+ "instead of just that one and instead of opening the transfer window. Off: the button behaves "
				+ "like in the unmodified game.");
			Modul.ProfilBoniEinloesen = Cfg.Bind(cfg, s, "Also redeem profile bonuses", true,
				"Also accept rewards without an item (money, experience, trader reputation) immediately, "
				+ "instead of showing the reward window.");
			Modul.AlsGelesenMarkieren = Cfg.Bind(cfg, s, "Mark everything as read", true,
				"Clears the green unread counters at the end.");
		}

		public override void Apply()
		{
			// Register with IL2CPP before the first GetComponent<Tastenwaechter>.
			if (!ClassInjector.IsTypeRegisteredInIl2Cpp<Bedienteil.Tastenwaechter>())
			{
				ClassInjector.RegisterTypeInIl2Cpp<Bedienteil.Tastenwaechter>();
			}
			Aktivieren(new AnhangKnopfPatch());
			Aktivieren(new NachrichtenfensterPatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		// Former name in the source of the standalone mod.
		internal static ManualLogSource Protokoll => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;
		internal static ConfigEntry<bool> KnopfZeigen;
		internal static ConfigEntry<string> KnopfText;
		internal static ConfigEntry<KeyboardShortcut> Taste;
		internal static ConfigEntry<bool> ProfilBoniEinloesen;
		internal static ConfigEntry<bool> AlsGelesenMarkieren;
		internal static ConfigEntry<bool> AnhangKnopfUmbiegen;
	}

	/// <summary>
	/// Redirects the game's own attachment button. ChatScreen.TransferAll
	/// normally fetches only ONE dialogue and then opens the
	/// transfer window - we turn it into "all, straight into the stash".
	/// </summary>
	internal class AnhangKnopfPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ChatScreen), "TransferAll");
		}

		[PatchPrefix]
		private static bool Davor(ChatScreen __instance)
		{
			if (!Modul.AnhangKnopfUmbiegen.Value)
			{
				return true; // Original behaviour
			}

			try
			{
				Bedienteil.Ausloesen(__instance, null);
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogError("Attachment button: " + e);
				return true;
			}
			return false; // Do not run the original any more
		}
	}

	/// <summary>
	/// Hooks into the opening of the messages window. ChatScreen.Show
	/// exists several times (once inherited from EftScreen) - we take the
	/// version with five parameters, that is the real one.
	/// </summary>
	internal class NachrichtenfensterPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return ZielMethode();
		}

		private static MethodBase ZielMethode()
		{
			return AccessTools.GetDeclaredMethods(typeof(ChatScreen))
				.FirstOrDefault(m => m.Name == "Show" && m.GetParameters().Length == 5);
		}

		[PatchPostfix]
		private static void Danach(ChatScreen __instance)
		{
			try
			{
				Bedienteil.Anbauen(__instance);
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogError("Could not attach button/hotkey: " + e);
			}
		}
	}
}
