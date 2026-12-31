// ---------------------------------------------------------------
//  Common template for all modules of Kaan's QoL.
//
//  Every module used to be its own plugin. Now it only brings
//  along: its name, its F12 section, its settings,
//  the list of its patches (ModulePatch) - and possibly Update()/OnGUI().
//  Plugin.cs decides whether a module runs:
//    - only if "Enabled" is on,
//    - not if the old standalone plugin is still installed,
//    - not if a required third-party plugin is missing.
//  Every module remembers its OWN patches; switching off means
//  Disable() per patch - that also works in the middle of a game.
// ---------------------------------------------------------------
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SPTushonka.Reflection.Patching;

namespace KaansQoL
{
	/// <summary>One row of the move table: old place in the old cfg -> new entry.</summary>
	internal struct MigRow
	{
		public string AltSektion, AltKey, NeuKey;

		public MigRow(string altSektion, string altKey, string neuKey)
		{
			AltSektion = altSektion;
			AltKey = altKey;
			NeuKey = neuKey;
		}
	}

	internal abstract class QolModule
	{
		/// <summary>Short name = folder name under src/Module.</summary>
		public abstract string Id { get; }

		/// <summary>F12 section, e.g. "01 Auto Run".</summary>
		public abstract string Section { get; }

		/// <summary>Text of the "Enabled" switch.</summary>
		public abstract string Beschreibung { get; }

		/// <summary>GUID of the former standalone plugin (null = new module).</summary>
		public virtual string AlteGuid => null;

		/// <summary>Display name of the former plugin for the log.</summary>
		public virtual string AlterName => Id;

		/// <summary>Third-party plugins (GUIDs) that must be loaded for the module to run.</summary>
		public virtual string[] BenoetigtPlugins => new string[0];

		/// <summary>
		/// Third-party plugins (GUIDs) that do the same as this module. If one of them
		/// is loaded, the module stays off and the other mod wins. Every GUID also needs a
		/// soft dependency in Plugin.cs, otherwise the other mod may load after us.
		/// </summary>
		public virtual string[] KonfliktPlugins => new string[0];

		/// <summary>Rows for the takeover from the old cfg.</summary>
		public virtual MigRow[] Umzug => new MigRow[0];

		/// <summary>
		/// true = the patches stay applied even with "Enabled = off" (the module checks
		/// the switch itself). Needed when switching off is only cleanly
		/// undone by the patch itself (KeinSchmerzmittelFilter).
		/// </summary>
		public virtual bool PatchBleibtBeiAus => false;

		/// <summary>false = "Enabled" is off until the player switches it on.</summary>
		public virtual bool StandardAn => true;

		public ConfigEntry<bool> Enabled { get; private set; }

		// What this module has applied - only that is removed again.
		private readonly List<ModulePatch> _patches = new List<ModulePatch>();

		internal bool Aktiv;

		/// <summary>Reason why the module must not run (null = free).</summary>
		internal string Gesperrt;

		/// <summary>Patch has failed - do not retry every frame.</summary>
		internal bool Fehlgeschlagen;

		public void BindAll(ConfigFile cfg)
		{
			Enabled = Cfg.Bind(cfg, Section, "Enabled", StandardAn, Beschreibung);
			BindSettings(cfg);
		}

		protected abstract void BindSettings(ConfigFile cfg);

		/// <summary>Apply patches - each one via Aktivieren().</summary>
		public abstract void Apply();

		protected void Aktivieren(ModulePatch patch)
		{
			// Remember first: if Enable() fails halfway,
			// Aushaengen() also cleans up the half-applied class.
			_patches.Add(patch);
			patch.Enable();
		}

		/// <summary>Remove all of the module's patches again.</summary>
		internal void Aushaengen(Action<Exception> fehler)
		{
			for (int i = _patches.Count - 1; i >= 0; i--)
			{
				try
				{
					_patches[i].Disable();
				}
				catch (Exception ex)
				{
					fehler(ex);
				}
			}
			_patches.Clear();
		}

		/// <summary>After removing the patches: clean up state.</summary>
		public virtual void Entfernt()
		{
		}

		/// <summary>Every frame while the module is active.</summary>
		public virtual void Tick()
		{
		}

		/// <summary>OnGUI while the module is active.</summary>
		public virtual void Gui()
		{
		}
	}
}
