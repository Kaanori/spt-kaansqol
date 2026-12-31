// ---------------------------------------------------------------
//  Empty backpack: a button next to the sort button
//
//  Moves everything that lies in the worn backpack into the stash.
//  Every item goes the same way as with Ctrl+click:
//  ItemManipulator.QuickFindAppropriatePlace looks for a stack or a
//  free place, TryRunNetworkTransaction carries it out and tells the
//  server. The only target is the stash itself.
//
//  What does not fit stays in the backpack. Only outside of raids.
//
//  The slot view of the equipment screen is reused by the game. So the
//  button remembers no backpack: it looks up the worn one on every click.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Il2CppListe = Il2CppSystem.Collections.Generic;

namespace KaansQoL.Sortierknopf
{
	/// <summary>Tooltip of the button.</summary>
	internal sealed class EntleerenHinweis : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		public EntleerenHinweis(IntPtr pointer) : base(pointer) { }

		private bool _offen;

		public void OnPointerEnter(PointerEventData eventData)
		{
			try
			{
				SimpleTooltip tooltip = ItemUiContext.Instance?.Tooltip;
				if (tooltip == null)
				{
					return;
				}
				tooltip.Show("Empty backpack into stash", new Il2CppSystem.Nullable<Vector2>(), 0f, new Il2CppSystem.Nullable<float>());
				_offen = true;
			}
			catch
			{
				_offen = false;
			}
		}

		public void OnPointerExit(PointerEventData eventData) => Schliessen();

		private void OnDisable() => Schliessen();

		private void Schliessen()
		{
			if (!_offen)
			{
				return;
			}
			_offen = false;
			try
			{
				ItemUiContext.Instance?.Tooltip?.Close();
			}
			catch
			{
				// The tooltip is already gone.
			}
		}
	}

	internal static class Entleeren
	{
		private const string KnopfName = "EntleerenKnopfKaan";

		private static InventoryController _steuerung;

		private static bool _laeuft;

		private static Sprite _bild;

		/// <summary>Called after every ContainedGridsView.Show, after the sort button.</summary>
		internal static void Anbringen(Transform eltern, CompoundItem item, ItemController controller)
		{
			try
			{
				if (eltern == null || item?.CurrentAddress?.Container?.ID != "Backpack")
				{
					return;
				}
				Transform vorhanden = eltern.Find(KnopfName);
				InventoryController steuerung = controller?.TryCast<InventoryController>();
				bool zeigen = Modul.An.Value && Modul.Leeren.Value && !InGameStatus.InRaid
					&& steuerung != null && steuerung.Inventory?.Stash != null
					&& Getragen(steuerung)?.Pointer == item.Pointer;
				if (!zeigen)
				{
					if (vorhanden != null)
					{
						vorhanden.gameObject.SetActive(false);
					}
					return;
				}
				_steuerung = steuerung;
				if (vorhanden == null)
				{
					vorhanden = Bauen(eltern);
					Modul.Log.LogInfo("Empty backpack: button placed on " + eltern.name);
				}
				Platzieren(vorhanden.Cast<RectTransform>(), eltern);
				vorhanden.gameObject.SetActive(true);
				vorhanden.SetAsLastSibling();
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Empty backpack, button: " + ex);
			}
		}

		private static Transform Bauen(Transform eltern)
		{
			GameObject go = new GameObject(KnopfName);
			try
			{
				RectTransform rt = go.AddComponent<RectTransform>();
				rt.SetParent(eltern, false);
				go.layer = eltern.gameObject.layer;
				go.AddComponent<LayoutElement>().ignoreLayout = true;

				Image flaeche = go.AddComponent<Image>();
				flaeche.color = new Color(0.10f, 0.11f, 0.11f, 0.95f);

				GameObject zeichen = new GameObject("Icon");
				RectTransform zr = zeichen.AddComponent<RectTransform>();
				zr.SetParent(rt, false);
				zr.anchorMin = new Vector2(0.12f, 0.12f);
				zr.anchorMax = new Vector2(0.88f, 0.88f);
				zr.offsetMin = Vector2.zero;
				zr.offsetMax = Vector2.zero;
				zeichen.layer = go.layer;
				Image bild = zeichen.AddComponent<Image>();
				bild.sprite = Bild();
				bild.preserveAspect = true;
				bild.raycastTarget = false;

				Button knopf = go.AddComponent<Button>();
				knopf.targetGraphic = bild;
				ColorBlock farben = knopf.colors;
				farben.normalColor = new Color(0.72f, 0.74f, 0.72f, 1f);
				farben.highlightedColor = Color.white;
				farben.selectedColor = farben.normalColor;
				farben.pressedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
				farben.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
				knopf.colors = farben;
				knopf.onClick.AddListener(new Action(() => Starten(knopf)));

				go.AddComponent<EntleerenHinweis>();
				return rt;
			}
			catch
			{
				UnityEngine.Object.Destroy(go);
				throw;
			}
		}

		/// <summary>Next to the sort button, towards the middle. Without one: in its place.</summary>
		private static void Platzieren(RectTransform rt, Transform eltern)
		{
			float x = Modul.Rechts.Value ? 1f : 0f;
			Vector2 mass = new Vector2(28f, 28f);
			Vector2 ort = new Vector2(Modul.VersatzX.Value, Modul.VersatzY.Value);
			float groesse = Modul.Groesse.Value;

			UnserKnopf sortieren = eltern.GetComponentInChildren<UnserKnopf>();
			RectTransform nachbar = sortieren == null ? null : sortieren.transform.TryCast<RectTransform>();
			if (nachbar != null)
			{
				x = nachbar.pivot.x;
				groesse = nachbar.localScale.x;
				Rect r = nachbar.rect;
				if (r.width > 1f && r.height > 1f)
				{
					mass = new Vector2(r.height, r.height);
				}
				float schritt = (Mathf.Max(r.width, 1f) + 4f) * groesse;
				ort = nachbar.anchoredPosition + new Vector2(x > 0.5f ? -schritt : schritt, 0f);
			}
			rt.anchorMin = new Vector2(x, 1f);
			rt.anchorMax = new Vector2(x, 1f);
			rt.pivot = new Vector2(x, 1f);
			rt.sizeDelta = mass;
			rt.anchoredPosition = ort;
			rt.localScale = Vector3.one * groesse;
			rt.localRotation = Quaternion.identity;
		}

		/// <summary>Icon: an open box with an arrow pointing out of it.</summary>
		private static Sprite Bild()
		{
			if (_bild != null)
			{
				return _bild;
			}
			const int n = 64;
			Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
			t.hideFlags = HideFlags.HideAndDontSave;
			t.filterMode = FilterMode.Bilinear;
			for (int y = 0; y < n; y++)
			{
				for (int x = 0; x < n; x++)
				{
					float mitte = Mathf.Abs(x + 0.5f - n / 2f);
					bool kiste = y >= 4 && y < 34 && mitte < 28f && (y < 11 || mitte >= 21f);
					bool schaft = y >= 18 && y < 44 && mitte < 4f;
					bool spitze = y >= 40 && y < 60 && mitte < (60 - y) * 0.85f;
					t.SetPixel(x, y, new Color(1f, 1f, 1f, kiste || schaft || spitze ? 1f : 0f));
				}
			}
			t.Apply();
			_bild = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
			_bild.hideFlags = HideFlags.HideAndDontSave;
			return _bild;
		}

		private static CompoundItem Getragen(InventoryController steuerung)
		{
			return steuerung?.Inventory?.Equipment?.GetSlot(EquipmentSlot.Backpack)?.ContainedItem?.TryCast<CompoundItem>();
		}

		private static List<Item> Inhalt(CompoundItem rucksack)
		{
			List<Item> liste = new List<Item>();
			if (rucksack?.Grids != null)
			{
				foreach (EFT.InventoryLogic.Grid g in rucksack.Grids)
				{
					if (g != null)
					{
						liste.AddRange(g.Items.ToManagedList().Where(i => i != null));
					}
				}
			}
			return liste;
		}

		private static bool LiegtNochDrin(Item item, CompoundItem rucksack)
		{
			return item.CurrentAddress?.Container?.ParentItem?.Pointer == rucksack.Pointer;
		}

		private static async void Starten(Button knopf)
		{
			if (_laeuft)
			{
				return;
			}
			_laeuft = true;
			try
			{
				InventoryController steuerung = _steuerung;
				CompoundItem rucksack = Getragen(steuerung);
				Stash lager = steuerung?.Inventory?.Stash;
				if (InGameStatus.InRaid || rucksack == null || lager == null)
				{
					return;
				}
				// Big things first, they need the big gaps.
				List<Item> sachen = Inhalt(rucksack).OrderByDescending(Flaeche).ToList();
				if (sachen.Count == 0)
				{
					NotificationManager.DisplayMessageNotification("The backpack is already empty.");
					return;
				}
				if (knopf != null)
				{
					knopf.interactable = false;
				}

				Il2CppListe.List<CompoundItem> ziele = new Il2CppListe.List<CompoundItem>();
				ziele.Add(lager);
				Il2CppListe.IEnumerable<CompoundItem> ziel = ziele.Cast<Il2CppListe.IEnumerable<CompoundItem>>();

				int blieb = 0;
				foreach (Item item in sachen)
				{
					if (InGameStatus.InRaid)
					{
						return;
					}
					try
					{
						if (!await Verschieben(item, rucksack, steuerung, ziel))
						{
							blieb++;
						}
					}
					catch (Exception ex)
					{
						blieb++;
						Modul.Log.LogWarning("Empty backpack: " + item.TemplateId + " - " + ex);
					}
					await Task.Yield();
				}

				Modul.Log.LogInfo("Empty backpack: " + (sachen.Count - blieb) + " of " + sachen.Count + " moved to the stash.");
				if (blieb > 0)
				{
					NotificationManager.DisplayWarningNotification(
						"Items left in the backpack: " + blieb + ". No room in the stash or not movable.");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Empty backpack: " + ex);
			}
			finally
			{
				_laeuft = false;
				if (knopf != null)
				{
					knopf.interactable = true;
				}
			}
		}

		/// <summary>True when the item is completely out of the backpack.</summary>
		private static async Task<bool> Verschieben(Item item, CompoundItem rucksack, InventoryController steuerung,
			Il2CppListe.IEnumerable<CompoundItem> ziel)
		{
			// A stack may be spread over several stacks in the stash, one step each.
			while (LiegtNochDrin(item, rucksack))
			{
				if (item.PinLockState == EItemPinLockState.Locked)
				{
					return false;
				}
				int vorher = item.StackObjectsCount;
				var plan = ItemManipulator.QuickFindAppropriatePlace(item, steuerung, ziel,
					ItemManipulator.EMoveItemOrder.MoveToAnotherSide, simulate: true);
				if (plan == null || plan.Failed || plan.Value == null)
				{
					return false;
				}
				IOperationResult vorgang = plan.Value.Cast<IOperationResult>();
				if (!steuerung.CanExecute(vorgang))
				{
					return false;
				}
				var r = await steuerung.TryRunNetworkTransaction(new OperationResult(vorgang)).AsManaged();
				if (r == null || r.Failed)
				{
					return false;
				}
				if (LiegtNochDrin(item, rucksack) && item.StackObjectsCount >= vorher)
				{
					return false;
				}
			}
			return true;
		}

		private static int Flaeche(Item item)
		{
			try
			{
				var g = item.CalculateCellSize();
				return g.X * g.Y;
			}
			catch
			{
				return 0;
			}
		}
	}
}
