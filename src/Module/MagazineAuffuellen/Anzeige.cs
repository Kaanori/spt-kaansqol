// ---------------------------------------------------------------
//  Loading display for Top Up Magazines.
//
//  The game shows a turning ring on the magazine icon while rounds go
//  in, but only inside the inventory window. With the window closed
//  this draws the same thing on the screen: the magazine's icon, a ring
//  that fills up, a mark that goes round once per cartridge and the
//  number of rounds. Drawing only, it changes nothing in the game.
// ---------------------------------------------------------------
using System;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace KaansQoL.MagazineAuffuellen
{
	internal sealed class LadeAnzeige
	{
		private const int Striche = 48;

		private Magazine _magazin;

		private ItemIcon _bild;

		private int _start, _ziel, _stand;

		private float _seit, _dauer;

		private GUIStyle _stil;

		public void Beginn(Magazine magazin, int ziel)
		{
			_magazin = magazin;
			_start = _stand = magazin.Count;
			_ziel = ziel;
			_seit = Time.time;
			_dauer = 0f;
			_bild = null;
			try
			{
				_bild = ItemViewFactory.LoadItemIcon(magazin);
			}
			catch (Exception e)
			{
				// Without the picture the ring and the number are still there.
				Plugin.Log.LogWarning("Top Up Magazines: no icon - " + e.Message);
			}
		}

		public void Schluss()
		{
			_magazin = null;
			_bild = null;
		}

		public void Zeichnen()
		{
			if (_magazin == null || Event.current.type != EventType.Repaint)
			{
				return;
			}
			int jetzt = _magazin.Count;
			if (jetzt != _stand)
			{
				// Time per cartridge is measured, skills change it.
				_dauer = (Time.time - _seit) / Mathf.Max(1, jetzt - _stand);
				_stand = jetzt;
				_seit = Time.time;
			}
			float schuss = _dauer > 0f ? Mathf.Clamp01((Time.time - _seit) / _dauer) : 0f;
			float anteil = Mathf.Clamp01((_stand - _start + schuss) / Mathf.Max(1, _ziel - _start));

			Matrix4x4 matrix = GUI.matrix;
			Color farbe = GUI.color;
			try
			{
				GUI.matrix = Matrix4x4.identity;
				float m = Screen.height / 1080f;
				Vector2 mitte = new Vector2(Screen.width * 0.5f, Screen.height * 0.78f);
				float radius = 46f * m;

				Texture bild = _bild?.Sprite?.texture;
				if (bild != null)
				{
					GUI.color = Color.white;
					float k = 58f * m;
					GUI.DrawTexture(new Rect(mitte.x - k * 0.5f, mitte.y - k * 0.5f, k, k), bild, ScaleMode.ScaleToFit, true);
				}
				for (int i = 0; i < Striche; i++)
				{
					GUI.color = i < anteil * Striche ? new Color(1f, 1f, 1f, 0.95f) : new Color(0f, 0f, 0f, 0.45f);
					Strich(mitte, 360f * i / Striche, radius, 3f * m, 8f * m);
				}
				// Before the first cartridge is in its time is unknown: turn once per second.
				float runde = _dauer > 0f ? schuss : Mathf.Repeat(Time.time - _seit, 1f);
				GUI.color = new Color(1f, 0.75f, 0.2f, 1f);
				Strich(mitte, 360f * runde, radius + 7f * m, 4f * m, 7f * m);

				GUI.matrix = Matrix4x4.identity;
				if (_stil == null)
				{
					_stil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
				}
				_stil.fontSize = Mathf.RoundToInt(20f * m);
				string text = _stand + " / " + _magazin.MaxCount;
				Rect platz = new Rect(mitte.x - 100f * m, mitte.y + radius + 12f * m, 200f * m, 30f * m);
				GUI.color = new Color(0f, 0f, 0f, 0.8f);
				GUI.Label(new Rect(platz.x + m, platz.y + m, platz.width, platz.height), text, _stil);
				GUI.color = Color.white;
				GUI.Label(platz, text, _stil);
			}
			finally
			{
				GUI.color = farbe;
				GUI.matrix = matrix;
			}
		}

		private static void Strich(Vector2 mitte, float winkel, float radius, float breite, float laenge)
		{
			GUI.matrix = Matrix4x4.TRS(mitte, Quaternion.Euler(0f, 0f, winkel), Vector3.one);
			GUI.DrawTexture(new Rect(-breite * 0.5f, -radius - laenge * 0.5f, breite, laenge), Texture2D.whiteTexture);
		}
	}
}
