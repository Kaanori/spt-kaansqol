// Arrow tip
//
// DynamicMaps (UI/Components/MapMarker.cs) builds every marker like this:
//   root "MapMarker <Name>"  (30x30, pivot 0.5/0.5, anchoredPosition = world position)
//     child "image"  (30x30, pivot 0.5/0.5, anchor centre)  <- sprite, is rotated by
//                    SetRotation() around ITS centre (localRotation)
//     child "label"  (anchor bottom centre of the root, pivot top centre)
// The arrow (Markers/arrow.png, 60x60, tip up, first opaque row = 3)
// thus lies with its CENTRE on the position and swings around the
// centre when rotating. The tip is ~14 px (at a 30 px marker) off.
//
// Fix at the root cause: pivot of the image child onto the tip (0.5 / 0.95).
// The child still sits on the root centre (= position); because Unity rotates AND
// positions around the pivot, the tip lies exactly on the position and
// the arrow rotates around the tip. Affected: PlayerMapMarker with
// image path "Markers/arrow.png" (own player, friends, enemies, Scavs;
// bosses = star.png stay untouched).
// The label is attached to the root and would now lie in the arrow body
// (the arrow reaches 30 px below the position) -> it is moved down by one marker
// size, so that it stays below the arrow at any rotation.

using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KaansQoL.PfeilSpitze
{
	internal sealed class PfeilSpitzeModule : QolModule
	{
		public override string Id => "PfeilSpitze";

		public override string Section => "12 Map Arrow Tip";

		public override string Beschreibung =>
			"DynamicMaps arrows point with their tip at the position (and rotate around the tip) instead of around the arrow's centre. "
			+ "Needs DynamicMaps.";

		public override string AlteGuid => "com.kaan.pfeilspitze";

		public override string AlterName => "PfeilSpitze";

		public override string[] BenoetigtPlugins => new[] { Modul.DynamicMapsGuid };

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Aktiv", "Enabled"),
			new MigRow("1. Allgemein", "Spitzen-Versatz", "Tip offset")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			Modul.Aktiv = Enabled;
			Modul.SpitzeY = Cfg.Bind(cfg, Section, "Tip offset", 0.95f,
				"Where the tip lies in the arrow image (0 = bottom edge, 1 = top edge). Default 0.95: the tip starts "
				+ "3 of 60 pixels below the edge. For fine-tuning.",
				new AcceptableValueRange<float>(0.5f, 1f));
		}

		public override void Apply()
		{
			Verbinden();
		}

		public override void Entfernt()
		{
			// Arrows back to the centre (Aktiv is now off).
			Zuruecksetzen();
		}

		// Own methods: types from DynamicMaps.dll are only loaded here,
		// so never if DynamicMaps is missing.
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private void Verbinden()
		{
			Aktivieren(new PfeilPatch());
			PfeilPatch.AllesNeuAnwenden();
			if (!Modul.Verbunden)
			{
				Modul.Verbunden = true;
				Modul.SpitzeY.SettingChanged += (s, e) => PfeilPatch.AllesNeuAnwenden();
			}
		}

		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void Zuruecksetzen()
		{
			PfeilPatch.AllesNeuAnwenden();
		}
	}

	internal static class Modul
	{
		internal const string DynamicMapsGuid = "com.mpstark.dynamicmaps";

		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> Aktiv;

		internal static ConfigEntry<float> SpitzeY;

		internal static bool Verbunden;
	}

	// Own class: types from DynamicMaps.dll are only loaded on switching on,
	// so never if DynamicMaps is missing.
	internal class PfeilPatch : ModulePatch
	{
		private static readonly List<DynamicMaps.UI.Components.PlayerMapMarker> Pfeile =
			new List<DynamicMaps.UI.Components.PlayerMapMarker>();

		// Private in DynamicMaps; third-party mod, not a game type.
		private static readonly PropertyInfo BildEigenschaft =
			AccessTools.Property(typeof(DynamicMaps.UI.Components.MapMarker), "Image");

		private static readonly PropertyInfo LabelEigenschaft =
			AccessTools.Property(typeof(DynamicMaps.UI.Components.MapMarker), "Label");

		protected override MethodBase GetTargetMethod()
		{
			if (BildEigenschaft == null || LabelEigenschaft == null)
			{
				Modul.Log.LogError("Arrow tip: MapMarker.Image/Label not found - DynamicMaps changed?");
				return null;
			}
			return AccessTools.Method(typeof(DynamicMaps.UI.Components.PlayerMapMarker),
				nameof(DynamicMaps.UI.Components.PlayerMapMarker.Create));
		}

		[PatchPostfix]
		private static void NachCreate(DynamicMaps.UI.Components.PlayerMapMarker __result, string imagePath)
		{
			try
			{
				if (__result == null || imagePath == null || !imagePath.EndsWith("arrow.png", StringComparison.OrdinalIgnoreCase))
					return;
				Pfeile.Add(__result);
				Anwenden(__result);
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Arrow tip: " + ex);
			}
		}

		internal static void AllesNeuAnwenden()
		{
			Pfeile.RemoveAll(m => m == null);
			foreach (var m in Pfeile) Anwenden(m);
		}

		private static void Anwenden(DynamicMaps.UI.Components.PlayerMapMarker m)
		{
			var image = BildEigenschaft.GetValue(m) as UnityEngine.UI.Image;
			var bild = image != null ? image.rectTransform : null;
			if (bild == null) return;
			bild.pivot = new Vector2(0.5f, Modul.Aktiv.Value ? Modul.SpitzeY.Value : 0.5f);

			// Label below the arrow (bottom edge of the root is 0.5 size below the position)
			var label = LabelEigenschaft.GetValue(m) as TMPro.TextMeshProUGUI;
			var wurzel = m.transform.TryCast<RectTransform>();
			if (label != null && wurzel != null)
			{
				var l = label.rectTransform;
				l.anchoredPosition = Modul.Aktiv.Value ? new Vector2(0f, -wurzel.sizeDelta.y * 0.5f) : Vector2.zero;
			}
		}
	}
}
