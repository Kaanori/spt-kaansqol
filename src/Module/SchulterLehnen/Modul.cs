// ---------------------------------------------------------------
//  Left shoulder when leaning left  -  NEW in Kaan's QoL 2.4.0
//  (requested by Hidd on the Forge)
//
//  Lean left and the weapon goes to the left shoulder, straighten up
//  and it comes back.
//
//  WHERE THE LEVER IS: MovementContext.Tilt runs from -5 (left) to
//  5 (right). The change itself is FirearmController.ChangeLeftStance(),
//  the same call the game's own key uses - so the game still refuses
//  it where it does not fit (prone, blind fire, mounted weapon,
//  weapons that cannot be used on the left).
//
//  Only takes back what it did itself: if you already were on the left
//  shoulder, or change it by key while leaning, it stays that way.
// ---------------------------------------------------------------
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace KaansQoL.SchulterLehnen
{
	internal sealed class SchulterLehnenModule : QolModule
	{
		/// <summary>Two thresholds, so that slow leaning does not flicker at the border.</summary>
		private const float LinksAb = -2.5f;

		private const float GeradeAb = -1f;

		private const float Wiederholung = 0.3f;

		public override string Id => "SchulterLehnen";

		public override string Section => "22 Left Shoulder When Leaning";

		public override string Beschreibung =>
			"Leaning left puts the weapon on the left shoulder, straightening up brings it back. Off by default.";

		public override bool StandardAn => false;

		private bool _links;

		private bool _vonUns;

		private float _naechster;

		private Player _spieler;

		protected override void BindSettings(ConfigFile cfg)
		{
		}

		public override void Apply()
		{
			Vergessen();
		}

		public override void Entfernt()
		{
			Vergessen();
		}

		private void Vergessen()
		{
			_links = false;
			_vonUns = false;
			_spieler = null;
		}

		public override void Tick()
		{
			Player spieler = InGameStatus.InRaid && Singleton<GameWorld>.Instantiated
				? Singleton<GameWorld>.Instance?.MainPlayer : null;
			MovementContext bewegung = spieler?.MovementContext;
			if (bewegung?.LeftStanceController == null || spieler.HealthController == null || !spieler.HealthController.IsAlive)
			{
				Vergessen();
				return;
			}
			if (_spieler == null || _spieler.Pointer != spieler.Pointer)
			{
				Vergessen();
				_spieler = spieler;
			}

			float neigung = bewegung.Tilt;
			if (!_links && neigung <= LinksAb)
			{
				_links = true;
				if (!_vonUns && !bewegung.LeftStanceEnabled)
				{
					Wechseln(spieler);
					// Refused by the game: nothing to take back later.
					_vonUns = bewegung.LeftStanceEnabled;
				}
			}
			else if (_links && neigung >= GeradeAb)
			{
				_links = false;
				_naechster = 0f;
			}

			if (!_vonUns)
			{
				return;
			}
			if (!bewegung.LeftStanceEnabled)
			{
				// Taken back by key or by the game.
				_vonUns = false;
				return;
			}
			if (!_links && Time.time >= _naechster)
			{
				// Can be refused for a moment (reloading, for example): try again.
				_naechster = Time.time + Wiederholung;
				Wechseln(spieler);
				_vonUns = bewegung.LeftStanceEnabled;
			}
		}

		private static void Wechseln(Player spieler)
		{
			spieler.HandsController?.TryCast<Player.FirearmController>()?.ChangeLeftStance();
		}
	}
}
