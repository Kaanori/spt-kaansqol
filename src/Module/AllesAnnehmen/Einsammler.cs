// ---------------------------------------------------------------
//  Collector: the actual work.
//
//  Procedure
//    1. Find all dialogues with attachments.
//    2. For each, fetch the attachments from the server
//       (SocialNetwork.AllAttachmentsFromDialog).
//    3. Redeem profile bonuses (money, experience, trader reputation).
//    4. Put all items into a temporary grid (TemporaryGrid)
//       and push them into the stash one by one. That is exactly how
//       the game does it in the transfer window; we only skip the
//       window.
//
//  Important: forcePutInStash: true. Without it the game would
//  stuff things into pockets and backpack too - but what is wanted is
//  explicitly the stash.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChatShared;
using EFT;
using Diz.LanguageExtensions;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Chat;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace KaansQoL.AllesAnnehmen
{
	internal static class Einsammler
	{
		private static bool _laeuft;

		internal static void Starten(ChatScreen fenster, SocialNetwork netz, ItemController verwalter, DefaultUIButton knopf)
		{
			if (_laeuft)
			{
				Melden("Still running ...");
				return;
			}

			// Deliberately without await: the caller is a click dispatcher.
			// Arbeiten() catches everything itself.
			var _ = Arbeiten(fenster, netz, verwalter, knopf);
		}

		private static async Task Arbeiten(ChatScreen fenster, SocialNetwork netz, ItemController verwalter, DefaultUIButton knopf)
		{
			_laeuft = true;
			if (knopf != null)
			{
				knopf.Interactable = false;
			}

			try
			{
				List<DialogueChatMessage> nachrichten = await NachrichtenHolen(netz);
				if (nachrichten.Count == 0)
				{
					// Even without attachments the mail should count as read.
					int nurGelesen = Modul.AlsGelesenMarkieren.Value
						? AlsGelesenMarkieren(fenster, netz)
						: 0;
					Melden(nurGelesen > 0
						? "No attachments, " + nurGelesen + " chats marked as read."
						: "No attachments.");
					return;
				}

				int boni = 0;
				if (Modul.ProfilBoniEinloesen.Value)
				{
					boni = await BoniEinloesen(netz, nachrichten);
				}

				Ergebnis erg = await GegenstaendeInsVersteck(nachrichten, verwalter);

				foreach (DialogueChatMessage n in nachrichten)
				{
					if (n != null && n.UpdateRewardStatus != null)
					{
						n.UpdateRewardStatus.Invoke();
					}
				}

				int gelesen = Modul.AlsGelesenMarkieren.Value
					? AlsGelesenMarkieren(fenster, netz)
					: 0;

				Melden(Bilanz(erg, boni, gelesen), erg.Abgebrochen);
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogError("Collecting failed: " + e);
				Melden("Failed - see the BepInEx log.", true);
			}
			finally
			{
				_laeuft = false;
				if (knopf != null)
				{
					knopf.Interactable = true;
				}
			}
		}

		// --- Step 1 + 2: collect messages with attachments --------------

		private static async Task<List<DialogueChatMessage>> NachrichtenHolen(SocialNetwork netz)
		{
			List<UpdatableChatDialogue> gespraeche = Gespraeche(netz);
			var gesammelt = new List<DialogueChatMessage>();
			var gesehen = new HashSet<string>();

			foreach (UpdatableChatDialogue g in gespraeche)
			{
				DialogueChatMessage[] teil = await AnhaengeHolen(netz, g._id);
				if (teil == null)
				{
					continue;
				}

				foreach (DialogueChatMessage n in teil)
				{
					if (n == null || !n.HasRewards)
					{
						continue;
					}
					// The server no longer hands out expired packages -
					// if it does, we would rather skip them.
					if (n.MaxStorageTime > 0L && n.ExpirationTime <= DateTimeExtensions.UtcNow)
					{
						continue;
					}
					if (!string.IsNullOrEmpty(n._id) && !gesehen.Add(n._id))
					{
						continue;
					}
					gesammelt.Add(n);
				}
			}

			return gesammelt;
		}

		/// <summary>Dialogues that contain something. If the filter
		/// finds nothing, we query all of them to be safe.</summary>
		private static List<UpdatableChatDialogue> Gespraeche(SocialNetwork netz)
		{
			var alle = netz.Dialogues.ToManagedList()
				.Where(d => d != null && !string.IsNullOrEmpty(d._id) && d.Type != EMessageType.GlobalChat)
				.ToList();

			var mitAnhang = alle.Where(HatAnhang).ToList();
			return mitAnhang.Count > 0 ? mitAnhang : alle;
		}

		private static bool HatAnhang(UpdatableChatDialogue d)
		{
			try
			{
				return d.HasMessagesWithRewards || d.AttachmentsNew > 0 || d.AnyRewardMessage;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>The game's server call works with a callback - here
		/// bent into an await.</summary>
		private static Task<DialogueChatMessage[]> AnhaengeHolen(SocialNetwork netz, string gespraechId)
		{
			var warte = new TaskCompletionSource<DialogueChatMessage[]>();
			try
			{
				netz.AllAttachmentsFromDialog(gespraechId, nachrichten => warte.TrySetResult(nachrichten));
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogWarning("Attachments from " + gespraechId + ": " + e.Message);
				warte.TrySetResult(null);
			}
			return warte.Task;
		}

		// --- Step 3: profile bonuses -------------------------------------

		private static async Task<int> BoniEinloesen(SocialNetwork netz, List<DialogueChatMessage> nachrichten)
		{
			List<ProfileChangeEvent> offen = nachrichten
				.Where(n => n.ProfileChangeEvents != null)
				.SelectMany(n => n.ProfileChangeEvents)
				.Where(e => e != null && !e.Redeemed)
				.ToList();

			if (offen.Count == 0)
			{
				return 0;
			}

			bool ok = await netz.RedeemProfileRewards(
				offen.ToIl2CppList().Cast<Il2CppSystem.Collections.Generic.IEnumerable<ProfileChangeEvent>>()).AsManaged();
			if (!ok)
			{
				Modul.Protokoll.LogWarning("The server rejected the profile bonuses.");
				return 0;
			}

			foreach (ProfileChangeEvent e in offen)
			{
				e.Redeem();
			}
			return offen.Count;
		}

		// --- Step 4: items into the stash --------------------------------

		private struct Ergebnis
		{
			internal int Verschoben;
			internal int Gesamt;
			internal bool Abgebrochen;
		}

		private static async Task<Ergebnis> GegenstaendeInsVersteck(
			List<DialogueChatMessage> nachrichten, ItemController verwalter)
		{
			var erg = default(Ergebnis);

			ItemUiContext oberflaeche = ItemUiContext.Instance;
			if (oberflaeche == null)
			{
				Modul.Protokoll.LogWarning("ItemUiContext missing - nothing moved.");
				erg.Abgebrochen = true;
				return erg;
			}

			// Message by message. The game's temporary grid is
			// fixed at 10x25 cells - if you pour ALL traders in
			// at once, it can overflow. Per message it
			// always fits.
			foreach (DialogueChatMessage nachricht in nachrichten)
			{
				if (nachricht.Items == null || nachricht.Items.Stash == null)
				{
					continue;
				}

				Item[] sachen = nachricht.Items.Stash.Grid.Items.ToManagedList().Where(i => i != null).ToArray();
				if (sachen.Length == 0)
				{
					continue;
				}

				erg.Gesamt += sachen.Length;
				Teilergebnis teil = await EineNachricht(sachen, verwalter, oberflaeche);
				erg.Verschoben += teil.Verschoben;
				if (!teil.Weiter)
				{
					// Stash full or server says no - everything further
					// would be wasted effort.
					erg.Abgebrochen = true;
					erg.Gesamt += nachrichten
						.SkipWhile(n => n != nachricht).Skip(1)
						.Where(n => n.Items != null && n.Items.Stash != null)
						.Sum(n => n.Items.Stash.Grid.Items.ToManagedList().Count(i => i != null));
					break;
				}
			}

			return erg;
		}

		private struct Teilergebnis
		{
			internal int Verschoben;
			internal bool Weiter;
		}

		/// <summary>Pushes the attachments of ONE message into the stash.
		/// Weiter == false means: do not continue.</summary>
		private static async Task<Teilergebnis> EineNachricht(
			Item[] sachen, ItemController verwalter, ItemUiContext oberflaeche)
		{
			int verschoben = 0;
			bool weiter = true;

			TemporaryGrid zwischen;
			try
			{
				zwischen = new TemporaryGrid(
					sachen.ToIl2CppList().Cast<Il2CppSystem.Collections.Generic.IEnumerable<Item>>(), 10, 25, true);
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogWarning(
					"Could not fill the temporary grid: " + e.Message);
				return new Teilergebnis { Verschoben = 0, Weiter = true };
			}

			try
			{
				var quelle = new DefaultItemContext<Item>(
					zwischen.Grid.ParentItem, EItemViewType.TransferTrader);

				for (Item stueck = zwischen.Grid.Items.ToManagedList().FirstOrDefault();
					stueck != null;
					stueck = zwischen.Grid.Items.ToManagedList().FirstOrDefault())
				{
					OperationResult plan = oberflaeche.QuickFindAppropriatePlace(
						quelle.CreateChild(stueck), verwalter,
						forcePutInStash: true, displayWarnings: false, simulate: true);

					bool schiefgegangen = plan.Failed || !verwalter.CanExecute(plan.Value);
					if (!schiefgegangen)
					{
						schiefgegangen = (await verwalter.TryRunNetworkTransaction(plan).AsManaged()).Failed;
					}

					if (schiefgegangen)
					{
						Modul.Protokoll.LogWarning(
							"Stopped at \"" + Name(stueck) + "\": "
							+ (plan.Failed ? plan.Error.ToString() : "Stash full or move rejected"));
						weiter = false;
						break;
					}

					verschoben++;
					await Task.Yield();
				}
			}
			finally
			{
				zwischen.Dispose();
			}

			return new Teilergebnis { Verschoben = verschoben, Weiter = weiter };
		}

		private static string Name(Item stueck)
		{
			try
			{
				return stueck.LocalizedName();
			}
			catch
			{
				return stueck != null ? stueck.Id : "?";
			}
		}

		// --- Follow-up ----------------------------------------------------

		/// <summary>Marks ALL dialogues as read - on the server
		/// and in the display. Returns how many there were.
		///
		/// Two pitfalls, both of which bite:
		///  * SocialNetwork.AddDialogueToReadQueue only accepts a dialogue
		///    if New > 0 AND AttachmentsNew != 0. A dialogue with an
		///    unread message but no attachment therefore falls through.
		///    So we write directly into the queue.
		///  * The server call alone does not change the numbers on the
		///    dialogues. Those are in dialogue.New / dialogue.AttachmentsNew
		///    and are only redrawn through the setters of the
		///    DialogueView.</summary>
		private static int AlsGelesenMarkieren(ChatScreen fenster, SocialNetwork netz)
		{
			int anzahl = 0;

			try
			{
				if (netz.ReadDialoguesQueue == null)
				{
					netz.ReadDialoguesQueue = new Il2CppSystem.Collections.Generic.List<UpdatableChatDialogue>();
				}

				foreach (UpdatableChatDialogue g in netz.Dialogues.ToManagedList())
				{
					if (g == null || string.IsNullOrEmpty(g._id) || g.Type == EMessageType.GlobalChat)
					{
						continue;
					}
					if (g.New <= 0 && g.AttachmentsNew <= 0)
					{
						continue; // was already read
					}
					if (!netz.ReadDialoguesQueue.Contains(g))
					{
						netz.ReadDialoguesQueue.Add(g);
						anzahl++;
					}
				}

				if (anzahl > 0)
				{
					// Server: client/mail/dialog/read - clears both the
					// unread and the attachment indicator there.
					netz.ReadDialogues();
				}
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogWarning("Mark as read: " + e.Message);
			}

			try
			{
				if (fenster != null)
				{
					foreach (DialogueView ansicht in fenster.GetComponentsInChildren<DialogueView>(true))
					{
						if (ansicht == null || ansicht._dialogue == null)
						{
							continue;
						}
						ansicht.NewMessagesCount = 0;
						ansicht.NewAttachmentsMessagesCount = 0;
					}
				}

				// Safety net: dialogues that currently have no
				// visible row (hidden in the scroller).
				foreach (UpdatableChatDialogue g in netz.Dialogues.ToManagedList())
				{
					if (g != null)
					{
						g.New = 0;
						g.AttachmentsNew = 0;
					}
				}

				// The number at the bottom right of the menu bar pulls its
				// total from the dialogues itself.
				MenuTaskBar leiste = UnityEngine.Object.FindObjectOfType<MenuTaskBar>();
				if (leiste != null)
				{
					leiste.SetNewMessagesCount();
				}
			}
			catch (Exception e)
			{
				Modul.Protokoll.LogWarning("Reset counters: " + e.Message);
			}

			Modul.Protokoll.LogInfo(anzahl + " chats marked as read.");
			return anzahl;
		}

		private static string Bilanz(Ergebnis erg, int boni, int gelesen)
		{
			string text = erg.Verschoben + " of " + erg.Gesamt + " items moved to stash";
			if (boni > 0)
			{
				text += ", " + boni + " rewards redeemed";
			}
			if (gelesen > 0)
			{
				text += ", " + gelesen + " chats read";
			}
			if (erg.Abgebrochen)
			{
				text += " - the rest no longer fits";
			}
			return text + ".";
		}

		private static void Melden(string text, bool warnung = false)
		{
			Modul.Protokoll.LogInfo(text);
			try
			{
				NotificationManager.DisplayMessageNotification(
					"Accept All: " + text,
					ENotificationDurationType.Long,
					warnung ? ENotificationIconType.Alert : ENotificationIconType.Mail,
					warnung ? (Color?)Color.yellow : null);
			}
			catch
			{
				// Without the notification it is not a problem either.
			}
		}
	}
}
