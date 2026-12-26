// ---------------------------------------------------------------
//  Highlight fitting items  -  NEW in Kaan's QoL 2.5.0
//  (requested by MiLoZ on the Forge)
//
//  Hold the mouse over a weapon, a helmet or armor, and every item on
//  the screen that fits it lights up: attachments, magazines, plates
//  and ammo. The game itself only shows this while you drag an item.
//
//  HOW: no patch at all. The game notes the item under the mouse in
//  ItemUiContext.CurrentItemContext. After a short delay we collect the
//  filters of all its slots (also those of the parts already attached,
//  the chambers and the magazine) and ask the game's own filter check
//  for every visible item. The check is spread over several frames, so
//  that a full stash does not stutter.
//
//  Items you have not examined or not found yet are never marked - that
//  would give away what they are.
//
//  Taking the colour back: only where it is still ours. As soon as you
//  drag something, the game paints its own colours and those stay.
// ---------------------------------------------------------------
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace KaansQoL.PasstMarkieren
{
	internal sealed class PasstMarkierenModule : QolModule
	{
		/// <summary>Time per frame for checking items.</summary>
		private const double BudgetMs = 2.0;

		private const int MaxTiefe = 8;

		private static readonly Color Farbe = new Color(0.15f, 0.85f, 0.35f, 0.3f);

		private static ConfigEntry<float> _verzoegerung;

		public override string Id => "PasstMarkieren";

		public override string Section => "23 Highlight Fitting Items";

		public override string Beschreibung =>
			"Hold the mouse over a weapon, helmet or armor and everything on the screen that fits it lights up: "
			+ "attachments, magazines, plates and ammo. Items you have not examined yet are not marked.";

		protected override void BindSettings(ConfigFile cfg)
		{
			_verzoegerung = Cfg.Bind(cfg, Section, "Delay in seconds", 0.25f,
				"How long the mouse has to rest on the item before the fitting items light up.");
		}

		public override void Apply()
		{
		}

		private System.IntPtr _kontext;

		private float _seit;

		private bool _begonnen;

		private Item _ziel;

		private readonly List<Il2CppReferenceArray<ItemFilter>> _filter = new List<Il2CppReferenceArray<ItemFilter>>();

		private readonly HashSet<System.IntPtr> _filterGesehen = new HashSet<System.IntPtr>();

		private readonly List<GridItemView> _offen = new List<GridItemView>();

		private int _naechste;

		private readonly Dictionary<string, bool> _bekannt = new Dictionary<string, bool>();

		private readonly List<GridItemView> _markiert = new List<GridItemView>();

		private readonly Stopwatch _uhr = new Stopwatch();

		public override void Entfernt()
		{
			Zuruecksetzen();
			_kontext = System.IntPtr.Zero;
		}

		public override void Tick()
		{
			ItemUiContext ui = ItemUiContext.Instance;
			ItemContext kontext = ui == null ? null : ui.CurrentItemContext;
			System.IntPtr zeiger = kontext?.Pointer ?? System.IntPtr.Zero;
			// A pressed button means dragging or clicking: the game's own colours take over.
			bool frei = zeiger != System.IntPtr.Zero && !Input.GetMouseButton(0);

			if (!frei || zeiger != _kontext)
			{
				if (_kontext != System.IntPtr.Zero)
				{
					Zuruecksetzen();
				}
				_kontext = frei ? zeiger : System.IntPtr.Zero;
				_seit = Time.unscaledTime;
				return;
			}

			if (!_begonnen)
			{
				if (Time.unscaledTime - _seit < _verzoegerung.Value)
				{
					return;
				}
				// Set first: an error must not repeat every frame.
				_begonnen = true;
				Beginnen(ui, kontext.Item);
			}
			Weiter();
		}

		private void Beginnen(ItemUiContext ui, Item item)
		{
			CompoundItem ganzes = item?.TryCast<CompoundItem>();
			// Single parts and magazines are not asked for, only what you wear or shoot with.
			if (ganzes == null || ganzes.TryCast<Mod>() != null || ganzes.TryCast<InventoryEquipment>() != null)
			{
				return;
			}
			ItemController steuerung = ui._itemController;
			if (steuerung != null && !steuerung.Examined(item))
			{
				return;
			}
			FilterSammeln(ganzes, 0);
			if (_filter.Count == 0)
			{
				return;
			}
			_ziel = item;
			foreach (GridItemView ansicht in Object.FindObjectsOfType<GridItemView>())
			{
				_offen.Add(ansicht);
			}
		}

		private void FilterSammeln(CompoundItem teil, int tiefe)
		{
			if (tiefe > MaxTiefe)
			{
				return;
			}
			SlotsSammeln(teil.Slots, tiefe);
			Weapon waffe = teil.TryCast<Weapon>();
			if (waffe != null)
			{
				SlotsSammeln(waffe.Chambers, tiefe);
			}
			Magazine magazin = teil.TryCast<Magazine>();
			if (magazin != null)
			{
				FilterMerken(magazin.Cartridges?.Filters);
				CylinderMagazine trommel = magazin.TryCast<CylinderMagazine>();
				if (trommel != null)
				{
					SlotsSammeln(trommel.Camoras, tiefe);
				}
			}
		}

		private void SlotsSammeln(Il2CppReferenceArray<Slot> slots, int tiefe)
		{
			if (slots == null)
			{
				return;
			}
			for (int i = 0; i < slots.Length; i++)
			{
				Slot slot = slots[i];
				// Locked = built in for good, nothing can be put there.
				if (slot == null || slot.Locked)
				{
					continue;
				}
				FilterMerken(slot.Filters);
				CompoundItem darin = slot.ContainedItem?.TryCast<CompoundItem>();
				if (darin != null)
				{
					FilterSammeln(darin, tiefe + 1);
				}
			}
		}

		private void FilterMerken(Il2CppReferenceArray<ItemFilter> filter)
		{
			// An empty filter means "anything goes" - then everything would light up.
			if (filter == null || filter.Length == 0 || !_filterGesehen.Add(filter.Pointer))
			{
				return;
			}
			for (int i = 0; i < filter.Length; i++)
			{
				if (filter[i]?.Filter == null || filter[i].Filter.Length == 0)
				{
					return;
				}
			}
			_filter.Add(filter);
		}

		private void Weiter()
		{
			if (_naechste >= _offen.Count)
			{
				return;
			}
			_uhr.Restart();
			while (_naechste < _offen.Count && _uhr.Elapsed.TotalMilliseconds < BudgetMs)
			{
				GridItemView ansicht = _offen[_naechste++];
				// May have been closed since the search.
				if (ansicht == null)
				{
					continue;
				}
				Item item = ansicht.Item;
				if (item == null || item.Pointer == _ziel.Pointer || ansicht.HighlightedGlobally
					|| !ansicht.IsSearched || !ansicht.Examined || !Passt(item))
				{
					continue;
				}
				ansicht.SelectedColor = Farbe;
				ansicht.HighlightedGlobally = true;
				ansicht.UpdateColor();
				_markiert.Add(ansicht);
			}
		}

		private bool Passt(Item item)
		{
			// For an ammo box the ammo inside counts.
			AmmoBox schachtel = item.TryCast<AmmoBox>();
			if (schachtel != null)
			{
				item = schachtel.Count > 0 ? schachtel.Cartridges?.Last : null;
				if (item == null)
				{
					return false;
				}
			}
			// The answer only depends on the kind of item - ask once per kind.
			string art = item.TemplateId.ToString();
			if (_bekannt.TryGetValue(art, out bool passt))
			{
				return passt;
			}
			for (int i = 0; i < _filter.Count && !passt; i++)
			{
				passt = ItemFilterExtension.CheckItemFilter(_filter[i], item);
			}
			_bekannt[art] = passt;
			return passt;
		}

		private void Zuruecksetzen()
		{
			foreach (GridItemView ansicht in _markiert)
			{
				if (ansicht != null && ansicht.SelectedColor == Farbe)
				{
					ansicht.HideAcceptHighlight();
				}
			}
			_markiert.Clear();
			_offen.Clear();
			_naechste = 0;
			_filter.Clear();
			_filterGesehen.Clear();
			_bekannt.Clear();
			_ziel = null;
			_begonnen = false;
		}
	}
}
