// ---------------------------------------------------------------
//  Top up magazines with a key  -  NEW in Kaan's QoL 2.3.0
//  (requested by MiLoZ on the Forge)
//
//  Press the key (default K) in a raid: the magazines in your rig and
//  pockets are filled one after the other with the ammo you carry
//  there, the round with the highest penetration first. Magazines for
//  the weapon in your hands come first.
//
//  Every magazine is loaded through InventoryController.LoadMagazine,
//  the same call as dragging ammo onto it: same time per round, same
//  skill, same sound. No inventory window is needed.
//
//  IT STOPS when you press the key again, or when the game itself
//  stops loading (closing the inventory, loading by hand). Going on
//  then would interrupt what the player is doing. If only the
//  magazine being filled was used for a reload, the next one follows.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using UnityEngine;
using Aufgabe = Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult>;

namespace KaansQoL.MagazineAuffuellen
{
	internal sealed class MagazineAuffuellenModule : QolModule
	{
		public override string Id => "MagazineAuffuellen";

		public override string Section => "20 Top Up Magazines";

		public override string Beschreibung =>
			"Press a key in a raid to fill the magazines in your rig and pockets with the best ammo you carry there "
			+ "(highest penetration first). Takes the normal loading time. Press the key again to stop.";

		private ConfigEntry<KeyboardShortcut> _taste;

		private ConfigEntry<bool> _mehrQuellen;

		private InventoryController _inventar;

		private Aufgabe _laeuft;

		private Magazine _magazin;

		private int _soll;

		private readonly HashSet<string> _fertig = new HashSet<string>();

		protected override void BindSettings(ConfigFile cfg)
		{
			_taste = Cfg.Bind(cfg, Section, "Hotkey", new KeyboardShortcut(KeyCode.K),
				"Starts topping up, pressed again it stops. Only in a raid.");
			_mehrQuellen = Cfg.Bind(cfg, Section, "Ammo from backpack and secure container", false,
				"On: ammo lying directly in your backpack or secure container is used too. "
				+ "Off: only ammo in the rig and pockets.");
		}

		public override void Apply()
		{
		}

		public override void Entfernt()
		{
			Ende(true);
		}

		public override void Tick()
		{
			bool gedrueckt = Gedrueckt();
			if (!gedrueckt && _inventar == null)
			{
				return;
			}
			Player spieler = InGameStatus.InRaid && Singleton<GameWorld>.Instantiated
				? Singleton<GameWorld>.Instance?.MainPlayer : null;
			if (spieler == null || spieler.HealthController == null || !spieler.HealthController.IsAlive)
			{
				Ende(false);
				return;
			}
			if (_inventar != null)
			{
				if (gedrueckt)
				{
					Ende(true);
					return;
				}
				if (_laeuft != null && !_laeuft.IsCompleted)
				{
					return;
				}
				if (!Weiter())
				{
					Ende(false);
					return;
				}
				Naechstes(spieler);
				return;
			}
			if (Tippt())
			{
				return;
			}
			_fertig.Clear();
			_inventar = spieler.InventoryController;
			if (_inventar != null && !Naechstes(spieler))
			{
				NotificationManager.DisplayWarningNotification("Top Up Magazines: nothing to top up");
			}
		}

		private bool Gedrueckt()
		{
			KeyboardShortcut t = _taste.Value;
			// Not IsDown(): that refuses while any other key (W, Shift) is held.
			return t.MainKey != KeyCode.None && Input.GetKeyDown(t.MainKey) && t.Modifiers.All(m => Input.GetKey(m));
		}

		/// <summary>The key is a letter: do not react while something is typed into a search field.</summary>
		private static bool Tippt()
		{
			GameObject feld = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
			if (feld == null)
			{
				return false;
			}
			TMPro.TMP_InputField tmp = feld.GetComponent<TMPro.TMP_InputField>();
			return tmp != null && tmp.isFocused;
		}

		/// <summary>After one loading run: go on with the next one?</summary>
		private bool Weiter()
		{
			if (_laeuft == null || _magazin == null)
			{
				return false;
			}
			if (_laeuft.IsFaulted || _laeuft.IsCanceled || _laeuft.Result == null || !_laeuft.Result.Succeed)
			{
				// The game refused this magazine; the others may still work.
				_fertig.Add(_magazin.Id);
				return true;
			}
			if (_magazin.Count >= _soll)
			{
				return true;
			}
			// Interrupted. Taken for a reload -> next magazine; otherwise the player wants something else.
			_fertig.Add(_magazin.Id);
			return _magazin.CurrentAddress?.TryCast<GridItemAddress>() == null;
		}

		private bool Naechstes(Player spieler)
		{
			InventoryEquipment a = _inventar.Inventory?.Equipment;
			if (a == null)
			{
				Ende(false);
				return false;
			}
			List<Item> griffbereit = InFach(a, EquipmentSlot.TacticalVest);
			griffbereit.AddRange(InFach(a, EquipmentSlot.Pockets));
			List<Item> quellen = new List<Item>(griffbereit);
			if (_mehrQuellen.Value)
			{
				quellen.AddRange(InFach(a, EquipmentSlot.Backpack));
				quellen.AddRange(InFach(a, EquipmentSlot.SecuredContainer));
			}
			List<Ammo> munition = quellen.Select(x => x.TryCast<Ammo>())
				.Where(x => x != null && x.StackObjectsCount > 0 && x.PinLockState != EItemPinLockState.Locked && _inventar.Examined(x))
				.OrderByDescending(x => x.PenetrationPower).ThenByDescending(x => x.Damage)
				.ToList();
			if (munition.Count > 0)
			{
				Weapon waffe = spieler.HandsController?.Item?.TryCast<Weapon>();
				Slot schacht = waffe?.GetMagazineSlot();
				List<Magazine> magazine = griffbereit.Select(x => x.TryCast<Magazine>())
					.Where(m => m != null && m.Count < m.MaxCount && !_fertig.Contains(m.Id) && _inventar.Examined(m))
					.OrderByDescending(m => schacht != null && schacht.CheckCompatibility(m))
					.ThenByDescending(m => m.Count)
					.ToList();
				foreach (Magazine m in magazine)
				{
					Ammo beste = munition.FirstOrDefault(x => m.CheckCompatibility(x));
					if (beste == null)
					{
						continue;
					}
					int anzahl = Math.Min(m.MaxCount - m.Count, beste.StackObjectsCount);
					_magazin = m;
					_soll = m.Count + anzahl;
					_laeuft = _inventar.LoadMagazine(beste, m, anzahl);
					return true;
				}
			}
			Ende(false);
			return false;
		}

		private static List<Item> InFach(InventoryEquipment ausruestung, EquipmentSlot fach)
		{
			List<Item> liste = new List<Item>();
			CompoundItem behaelter = ausruestung.GetSlot(fach)?.ContainedItem?.TryCast<CompoundItem>();
			if (behaelter?.Grids == null)
			{
				return liste;
			}
			foreach (EFT.InventoryLogic.Grid g in behaelter.Grids)
			{
				Stapeln.SchnellPatch.Sammeln(g.Items, liste);
			}
			return liste;
		}

		private void Ende(bool abbrechen)
		{
			if (abbrechen && _inventar != null && _laeuft != null && !_laeuft.IsCompleted)
			{
				_inventar.StopProcesses();
			}
			_inventar = null;
			_laeuft = null;
			_magazin = null;
			_fertig.Clear();
		}
	}
}
