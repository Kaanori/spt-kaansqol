// ---------------------------------------------------------------
//  Control part: the button in the messages window and the keyboard shortcut.
//
//  The button is a COPY of the game's own send button
//  (ChatScreen._sendButton). That way it looks like everything else in
//  the game - same font, same colours, same click sound - without
//  us having to build a look of our own.
//
//  The click dispatcher of a freshly copied DefaultUIButton is
//  empty: OnClick is a readonly field, Unity does not copy it.
//  So we do not inherit any send function.
// ---------------------------------------------------------------
using System;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Chat;
using UnityEngine;
using UnityEngine.UI;

namespace KaansQoL.AllesAnnehmen
{
	internal static class Bedienteil
	{
		private const string KnopfName = "AlleAnnehmenKnopf";

		/// <summary>Once per messages window: place the button and
		/// attach the key watcher.</summary>
		internal static void Anbauen(ChatScreen fenster)
		{
			if (fenster == null)
			{
				return;
			}

			// The watcher for the keyboard shortcut is attached to the window itself -
			// so it only runs while the window exists.
			if (fenster.gameObject.GetComponent<Tastenwaechter>() == null)
			{
				fenster.gameObject.AddComponent<Tastenwaechter>().Fenster = fenster;
			}

			if (!Modul.KnopfZeigen.Value)
			{
				return;
			}

			// Show() runs again on every opening - but build the button only
			// once.
			if (fenster.transform.Find(KnopfName) != null || Suche(fenster) != null)
			{
				return;
			}

			DefaultUIButton vorlage = fenster._sendButton;
			if (vorlage == null)
			{
				Modul.Protokoll.LogWarning(
					"No send button found to copy - keyboard shortcut only.");
				return;
			}

			Transform eltern = fenster._friendsButton != null
				? fenster._friendsButton.transform.parent
				: fenster.transform;

			DefaultUIButton knopf = UnityEngine.Object.Instantiate(vorlage, eltern, false);
			knopf.name = KnopfName;
			knopf.transform.localScale = Vector3.one;
			knopf.SetRawText(Modul.KnopfText.Value, 18);
			// SetEnabledTooltip creates a HoverTooltipArea itself -
			// SetTooltips would only write the fields.
			knopf.SetEnabledTooltip(
				"Take all attachments from all traders into the stash", true);

			// If the header bar arranges its children itself, we let it
			// do that. Otherwise we place the button by hand next to "FREUNDE".
			LayoutElement platz = knopf.GetComponent<LayoutElement>();
			bool wirdAngeordnet = eltern.GetComponent<LayoutGroup>() != null;

			if (wirdAngeordnet)
			{
				if (fenster._friendsButton != null)
				{
					knopf.transform.SetSiblingIndex(fenster._friendsButton.transform.GetSiblingIndex());
				}
				if (platz != null)
				{
					// Without a height, a layout group squashes the button to
					// 0 pixels - it then takes up space, but is
					// invisible. Exactly that happened on the first attempt.
					platz.ignoreLayout = false;
					platz.minWidth = 190f;
					platz.preferredWidth = 190f;
					platz.flexibleWidth = 0f;
					platz.minHeight = 26f;
					platz.preferredHeight = 26f;
					platz.flexibleHeight = 0f;
				}
			}
			else
			{
				if (platz != null)
				{
					platz.ignoreLayout = true;
				}
				VonHandSetzen(fenster, knopf);
			}

			knopf.OnClick.AddListener(new Action(() => Ausloesen(fenster, knopf)));
			knopf.gameObject.SetActive(true);

			Modul.Protokoll.LogInfo(
				"Button placed on: " + Pfad(knopf.transform) + (wirdAngeordnet ? " (Layout)" : " (manual)"));

			// Only after one frame is it known how big the layout group
			// made the button. If it is flat, we place it by hand.
			fenster.StartCoroutine(Nachmessen(fenster, knopf));
		}

		private static System.Collections.IEnumerator Nachmessen(ChatScreen fenster, DefaultUIButton knopf)
		{
			yield return null;
			yield return null;

			RectTransform rt = knopf == null ? null : knopf.transform.TryCast<RectTransform>();
			if (rt == null)
			{
				yield break;
			}

			Rect r = rt.rect;
			Modul.Protokoll.LogInfo(
				"Button size: " + r.width.ToString("0") + " x " + r.height.ToString("0"));

			if (r.width >= 20f && r.height >= 10f)
			{
				yield break;
			}

			Modul.Protokoll.LogWarning(
				"The layout group squashed the button - placing it manually.");
			LayoutElement platz = knopf.GetComponent<LayoutElement>();
			if (platz != null)
			{
				platz.ignoreLayout = true;
			}
			VonHandSetzen(fenster, knopf);
		}

		/// <summary>Without a layout group: calculate the button's position
		/// to the left of the friends button.</summary>
		private static void VonHandSetzen(ChatScreen fenster, DefaultUIButton knopf)
		{
			RectTransform ziel = knopf.transform.TryCast<RectTransform>();
			if (ziel == null)
			{
				return;
			}

			RectTransform vorbild = fenster._friendsButton != null
				? fenster._friendsButton.transform.TryCast<RectTransform>()
				: null;

			if (vorbild != null)
			{
				ziel.anchorMin = vorbild.anchorMin;
				ziel.anchorMax = vorbild.anchorMax;
				ziel.pivot = vorbild.pivot;
				float hoehe = vorbild.rect.height > 10f ? vorbild.rect.height : 26f;
				ziel.sizeDelta = new Vector2(190f, hoehe);
				ziel.anchoredPosition = vorbild.anchoredPosition - new Vector2(200f, 0f);
			}
			else
			{
				// Last fallback: top left in the window.
				ziel.anchorMin = new Vector2(0f, 1f);
				ziel.anchorMax = new Vector2(0f, 1f);
				ziel.pivot = new Vector2(0f, 1f);
				ziel.sizeDelta = new Vector2(190f, 26f);
				ziel.anchoredPosition = new Vector2(8f, -6f);
			}
		}

		private static DefaultUIButton Suche(ChatScreen fenster)
		{
			foreach (DefaultUIButton k in fenster.GetComponentsInChildren<DefaultUIButton>(true))
			{
				if (k != null && k.name == KnopfName)
				{
					return k;
				}
			}
			return null;
		}

		private static string Pfad(Transform t)
		{
			string p = t.name;
			while (t.parent != null)
			{
				t = t.parent;
				p = t.name + "/" + p;
			}
			return p;
		}

		/// <summary>Shared entry point for button and key.</summary>
		internal static void Ausloesen(ChatScreen fenster, DefaultUIButton knopf)
		{
			if (fenster == null)
			{
				return;
			}

			ItemController verwalter = fenster._itemController;
			if (fenster._social == null || verwalter == null)
			{
				Modul.Protokoll.LogWarning(
					"The message window has not finished loading yet.");
				return;
			}

			Einsammler.Starten(fenster, fenster._social, verwalter, knopf);
		}

		/// <summary>Listens for the keyboard shortcut while the
		/// messages window exists.</summary>
		internal class Tastenwaechter : MonoBehaviour
		{
			public Tastenwaechter(IntPtr pointer) : base(pointer) { }

			internal ChatScreen Fenster;

			private void Update()
			{
				if (Fenster == null || !Fenster.gameObject.activeInHierarchy || !Modul.An.Value)
				{
					return;
				}

				try
				{
					if (Modul.Taste.Value.IsDown())
					{
						Ausloesen(Fenster, null);
					}
				}
				catch (Exception e)
				{
					Modul.Protokoll.LogError("Hotkey: " + e);
				}
			}
		}
	}
}
