// ---------------------------------------------------------------
//  Sections that fold in the F12 menu (BetterBepInEx only)
//
//  Kaan's QoL has more than 20 sections, and the menu always shows all
//  of them open. This makes the section headings on OUR page clickable:
//  closed sections show only their heading. Every other mod's page
//  stays as it is, and so does the search and the "Changed" filter -
//  they always show every hit.
//
//  How: the menu builds a list of blocks (heading, row, row, ...).
//  After it has added one of our sections, the rows are taken out
//  again if the section is closed. The heading gets a link, which the
//  menu then draws as a button; a click on it would open the linked
//  page, here it folds the section instead.
//
//  Everything is found by name. If the menu is missing or was changed
//  by an update, this part stays off and the menu looks like before.
// ---------------------------------------------------------------
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KaansQoL
{
	internal static class MenueKlappen
	{
		internal const string MenueGuid = "com.mybutthasarash.betterbepinex";

		private static readonly HashSet<string> _offen = new HashSet<string>();

		private static Type _fenster, _abschnitt;
		private static FieldInfo _bloecke, _filter, _suche, _stempel, _anker;
		private static FieldInfo _zeileSeite, _seiteGuid, _abschnittName;
		private static FieldInfo _blockKey, _blockLink;
		private static MethodInfo _addGroup, _drawBlock, _select;

		// The section heading that is being drawn right now (null = something else).
		private static string _gezeichnet;
		private static bool _fehler, _geklappt;

		internal static void Einschalten()
		{
			BepInEx.PluginInfo menue;
			if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(MenueGuid, out menue) || menue?.Instance == null)
			{
				return;
			}
			var patches = new List<ModulePatch>();
			try
			{
				Suchen(menue.Instance.GetType().Assembly);
				foreach (ModulePatch p in new ModulePatch[] { new GruppePatch(), new ZeichnenPatch(), new KlickPatch() })
				{
					patches.Add(p);
					p.Enable();
				}
				Plugin.Log.LogInfo("F12 menu: the sections of this mod can be folded.");
			}
			catch (Exception ex)
			{
				foreach (ModulePatch p in patches)
				{
					try { p.Disable(); }
					catch (Exception) { }
				}
				Plugin.Log.LogWarning("F12 menu: sections cannot be folded with this version of the menu - " + ex.Message);
			}
		}

		private static void Suchen(Assembly menue)
		{
			_fenster = Typ(menue, "BetterBepInEx.MenuWindow");
			_abschnitt = Typ(menue, "BetterBepInEx.Section");
			Type block = _fenster.GetNestedType("Block", AccessTools.all) ?? throw new MissingMemberException("Block");
			_bloecke = Feld(_fenster, "_blocks");
			_filter = Feld(_fenster, "_filter");
			_suche = Feld(_fenster, "_rowQuery");
			_stempel = Feld(_fenster, "_listStamp");
			_anker = Feld(_fenster, "_anchorRow");
			_zeileSeite = Feld(Typ(menue, "BetterBepInEx.Row"), "Page");
			_seiteGuid = Feld(Typ(menue, "BetterBepInEx.Page"), "Guid");
			_abschnittName = Feld(_abschnitt, "Name");
			_blockKey = Feld(block, "Key");
			_blockLink = Feld(block, "Link");
			_addGroup = Methode("AddGroup");
			_drawBlock = Methode("DrawBlock");
			_select = Methode("Select");
		}

		private static Type Typ(Assembly a, string name)
		{
			return a.GetType(name, true);
		}

		private static FieldInfo Feld(Type t, string name)
		{
			return t.GetField(name, AccessTools.all) ?? throw new MissingFieldException(t.Name, name);
		}

		private static MethodInfo Methode(string name)
		{
			return _fenster.GetMethod(name, AccessTools.all) ?? throw new MissingMethodException(_fenster.Name, name);
		}

		private static void Melden(Exception ex)
		{
			if (!_fehler)
			{
				_fehler = true;
				Plugin.Log.LogError("F12 menu, folding: " + ex);
			}
		}

		/// <summary>After a section was added to the list: mark the heading and take out the rows if closed.</summary>
		private class GruppePatch : ModulePatch
		{
			protected override MethodBase GetTargetMethod()
			{
				return _addGroup;
			}

			[PatchPrefix]
			private static void Vorher(object __instance, out int __state)
			{
				__state = ((IList)_bloecke.GetValue(__instance)).Count;
			}

			[PatchPostfix]
			private static void Nachher(object __instance, object key, GUIContent header, IList rows, int __result, int __state)
			{
				try
				{
					if (_fehler || __result <= 0 || header == null || rows.Count == 0 || key == null || key.GetType() != _abschnitt)
					{
						return;
					}
					object seite = _zeileSeite.GetValue(rows[0]);
					if ((string)_seiteGuid.GetValue(seite) != Plugin.Guid)
					{
						return;
					}
					if (_geklappt)
					{
						// The menu keeps the first visible row in place when its list changes. After a
						// click the heading has to stay where it is instead.
						_geklappt = false;
						_anker.SetValue(__instance, null);
					}
					string name = (string)_abschnittName.GetValue(key);
					if (_suche.GetValue(__instance) != null || Convert.ToInt32(_filter.GetValue(__instance)) != 0)
					{
						header.text = name.ToUpperInvariant();
						return;
					}

					var bloecke = (IList)_bloecke.GetValue(__instance);
					bool offen = _offen.Contains(name);
					header.text = (offen ? "[-]  " : "[+]  ") + name.ToUpperInvariant();
					object kopf = bloecke[__state];
					_blockLink.SetValue(kopf, seite);
					bloecke[__state] = kopf;
					if (!offen)
					{
						for (int i = bloecke.Count - 1; i > __state; i--)
						{
							bloecke.RemoveAt(i);
						}
					}
				}
				catch (Exception ex)
				{
					Melden(ex);
				}
			}
		}

		/// <summary>Remembers which heading is being drawn, so that the click knows its section.</summary>
		private class ZeichnenPatch : ModulePatch
		{
			protected override MethodBase GetTargetMethod()
			{
				return _drawBlock;
			}

			[PatchPrefix]
			private static void Vorher(object __instance, int __0)
			{
				_gezeichnet = null;
				try
				{
					object block = ((IList)_bloecke.GetValue(__instance))[__0];
					object key = _blockKey.GetValue(block);
					if (key != null && key.GetType() == _abschnitt && _blockLink.GetValue(block) != null)
					{
						_gezeichnet = (string)_abschnittName.GetValue(key);
					}
				}
				catch (Exception ex)
				{
					Melden(ex);
				}
			}

			[PatchPostfix]
			private static void Nachher()
			{
				_gezeichnet = null;
			}
		}

		/// <summary>A click on one of our headings folds the section instead of opening a page.</summary>
		private class KlickPatch : ModulePatch
		{
			protected override MethodBase GetTargetMethod()
			{
				return _select;
			}

			[PatchPrefix]
			private static bool Vorher(object __instance)
			{
				if (_gezeichnet == null)
				{
					return true;
				}
				if (!_offen.Remove(_gezeichnet))
				{
					_offen.Add(_gezeichnet);
				}
				_geklappt = true;
				// Makes the menu build its list anew with the next frame.
				_stempel.SetValue(__instance, (int)_stempel.GetValue(__instance) + 1);
				return false;
			}
		}
	}
}
