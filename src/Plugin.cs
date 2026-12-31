// ---------------------------------------------------------------
//  Kaan's QoL  -  one mod instead of many small ones.
//
//  Combines the former standalone mods AutoLaufen, Blickrichtung,
//  Sortierknopf, AllesAnnehmen, BehaelterOhneGewicht, Windstille,
//  KeinSchmerzmittelFilter, KartentuerHacken, TuerAbschliessen,
//  PfeilSpitze, ZonenKills and
//  GespraechsFolgen and brings along the new module
//  "Magazine Swap". Since 1.1.0 the quest modules
//  (ZonenKills, GespraechsFolgen) are part of it; the server part
//  additionally brings "Kein Aufgaben-Fehlschlag" and the data point for
//  the dialogue consequences (see Server/). New since 1.2.0:
//  "Smooth Sun" (SonneGlatt) - sunlight glides instead of jumping.
//
//  This is how it works:
//   - Every module is in src/Module/<Name>/ and has its own
//     section in F12 with the switch "Enabled" at the very top.
//   - This plugin creates all settings, takes over the values from the
//     old cfg files on the first start (Migration.cs)
//     and only applies a module's patches if it is
//     switched on. Every module keeps its own patch
//     list - switching on/off also works in the middle of a game.
//   - If the old standalone plugin of a module is still installed,
//     this module does NOT run (otherwise everything would be patched twice).
// ---------------------------------------------------------------
using BepInEx.Unity.IL2CPP;
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace KaansQoL
{
	[BepInPlugin(Guid, "Kaan's QoL", Version)]
	[BepInDependency("com.sptushonka.core")]
	// The old standalone mods: only so that they are loaded BEFORE us and we find them
	// in IL2CPPChainloader.Instance.Plugins. None of them is required.
	[BepInDependency("com.kaan.autolaufen", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("kaan.blickrichtung", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.sortierknopf", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.allesannehmen", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.behaelterohnegewicht", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.windstille", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.keinschmerzmittelfilter", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.kartentuerhacken", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.tuerabschliessen", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.pfeilspitze", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.zonenkills", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency("com.kaan.gespraechsfolgen", BepInDependency.DependencyFlags.SoftDependency)]
	// Third-party mods that individual modules need, or before which they should load.
	[BepInDependency("com.mpstark.dynamicmaps", BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency(MenueKlappen.MenueGuid, BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency(GespraechsFolgen.GespraechsFolgenModule.VisitApiGuid, BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency(TuerAbschliessen.OrbitSperre.OrbitGuid, BepInDependency.DependencyFlags.SoftDependency)]
	// Mods with the same function as one of our modules (QolModule.KonfliktPlugins): load them first, so that we see them.
	[BepInDependency(Falten.FaltenModule.FoldablesGuid, BepInDependency.DependencyFlags.SoftDependency)]
	[BepInDependency(AllesAnnehmen.AllesAnnehmenModule.ReceiveAllChatsGuid, BepInDependency.DependencyFlags.SoftDependency)]
	public class Plugin : BasePlugin
	{
		internal const string Guid = "com.kaan.qol";
		internal const string Version = "2.6.2";

		internal static new ManualLogSource Log;

		internal static Plugin Instance;

		internal static List<QolModule> Module;

		private readonly HashSet<QolModule> _tickFehler = new HashSet<QolModule>();

		/// <summary>Our MonoBehaviour: Update, OnGUI and coroutines.</summary>
		internal Treiber Treiber;

		public override void Load()
		{
			Log = base.Log;
			Instance = this;

			Module = Einrichten(Config, BepInEx.Paths.ConfigPath, s => Log.LogInfo(s), s => Log.LogWarning(s));

			foreach (QolModule m in Module)
			{
				Pruefen(m);
			}
			foreach (QolModule m in Module)
			{
				Abgleichen(m);
			}

			MenueKlappen.Einschalten();

			// BasePlugin itself gets no Update/OnGUI.
			Treiber = AddComponent<Treiber>();

			int an = 0;
			foreach (QolModule m in Module)
			{
				if (m.Aktiv)
				{
					an++;
				}
			}
			Log.LogInfo("Kaan's QoL " + Version + ": " + an + " of " + Module.Count + " modules active.");
		}

		/// <summary>
		/// Create all modules, bind settings and take over the old cfg
		/// files. Callable without a Unity instance - the offline test uses that.
		/// </summary>
		internal static List<QolModule> Einrichten(ConfigFile cfg, string configOrdner,
			Action<string> info, Action<string> warnung)
		{
			List<QolModule> liste = new List<QolModule>
			{
				new AutoLaufen.AutoLaufenModule(),
				new Blickrichtung.BlickrichtungModule(),
				new Sortierknopf.SortierknopfModule(),
				new AllesAnnehmen.AllesAnnehmenModule(),
				new BehaelterOhneGewicht.BehaelterOhneGewichtModule(),
				new Windstille.WindstilleModule(),
				new KeinSchmerzmittelFilter.KeinSchmerzmittelFilterModule(),
				new KartentuerHacken.KartentuerHackenModule(),
				new TuerAbschliessen.TuerAbschliessenModule(),
				new PfeilSpitze.PfeilSpitzeModule(),
				new MagazineSwap.MagazineSwapModule(),
				new ZonenKills.ZonenKillsModule(),
				new GespraechsFolgen.GespraechsFolgenModule(),
				new SonneGlatt.SonneGlattModule(),
				new Stapeln.StapelnModule(),
				new Falten.FaltenModule(),
				new PlatzTausch.PlatzTauschModule(),
				new MagazineAuffuellen.MagazineAuffuellenModule(),
				new SuchMenue.SuchMenueModule(),
				new SchulterLehnen.SchulterLehnenModule(),
				new PasstMarkieren.PasstMarkierenModule(),
				new BodenBenutzen.BodenBenutzenModule(),
				new ServerEinstellungen.ServerEinstellungenModule(),
				new ProfilAuswahl.ProfilAuswahlModule()
			};

			HashSet<ConfigDefinition> vorher = Migration.Vorhandene(cfg);
			foreach (QolModule m in liste)
			{
				m.BindAll(cfg);
				// The F12 menu shows the sections in the order they are created: "10 Map Extracts"
				// belongs right after module 09, although it is part of the server settings module.
				if (m is TuerAbschliessen.TuerAbschliessenModule)
				{
					foreach (QolModule n in liste)
					{
						(n as ServerEinstellungen.ServerEinstellungenModule)?.AusgaengeBinden(cfg);
					}
				}
			}

			// The takeover writes many values - save only at the end.
			bool alt = cfg.SaveOnConfigSet;
			cfg.SaveOnConfigSet = false;
			int gesamt = 0;
			try
			{
				foreach (QolModule m in liste)
				{
					int n = Migration.Run(cfg, m, vorher, configOrdner, warnung);
					if (n > 0)
					{
						info("Migrated " + n + " settings from " + m.AlterName);
					}
					gesamt += n;
				}
			}
			finally
			{
				cfg.SaveOnConfigSet = alt;
			}
			if (gesamt > 0)
			{
				cfg.Save();
			}
			return liste;
		}

		/// <summary>Blocks the module if the old standalone plugin is still there or a third-party plugin is missing.</summary>
		private static void Pruefen(QolModule m)
		{
			if (m.AlteGuid != null && IL2CPPChainloader.Instance.Plugins.ContainsKey(m.AlteGuid))
			{
				m.Gesperrt = "old stand-alone mod " + m.AlterName + " (" + m.AlteGuid + ") is still installed";
				if (m.Enabled.Value)
				{
					Log.LogWarning("Module '" + m.Section + "' stays OFF: the old stand-alone mod " + m.AlterName
						+ " (" + m.AlteGuid + ") is still installed - running both would patch everything twice. "
						+ "Move " + m.AlterName + " out of BepInEx/plugins to use the module.");
				}
				return;
			}
			foreach (string guid in m.KonfliktPlugins)
			{
				if (IL2CPPChainloader.Instance.Plugins.TryGetValue(guid, out var anderes))
				{
					string name = anderes?.Metadata?.Name ?? guid;
					m.Gesperrt = name + " (" + guid + ") does the same";
					if (m.Enabled.Value)
					{
						Log.LogWarning("Module '" + m.Section + "' stays OFF: " + name + " (" + guid
							+ ") is installed and does the same. Remove that mod to use the module.");
					}
					return;
				}
			}
			foreach (string guid in m.BenoetigtPlugins)
			{
				if (!IL2CPPChainloader.Instance.Plugins.ContainsKey(guid))
				{
					m.Gesperrt = "required plugin " + guid + " is not installed";
					if (m.Enabled.Value)
					{
						Log.LogInfo("Module '" + m.Section + "' stays off: required plugin " + guid + " is not installed.");
					}
					return;
				}
			}
		}

		private static void Abgleichen(QolModule m)
		{
			bool soll = (m.Enabled.Value || m.PatchBleibtBeiAus) && m.Gesperrt == null && !m.Fehlgeschlagen;
			if (soll && !m.Aktiv)
			{
				Einschalten(m);
			}
			else if (!soll && m.Aktiv)
			{
				Ausschalten(m);
			}
		}

		private static void Einschalten(QolModule m)
		{
			try
			{
				m.Apply();
				m.Aktiv = true;
				Log.LogInfo("Module '" + m.Section + "' on.");
			}
			catch (Exception ex)
			{
				m.Fehlgeschlagen = true;
				m.Aushaengen(e => { });
				Log.LogError("Module '" + m.Section + "': patching failed, module stays off - " + ex);
			}
		}

		private static void Ausschalten(QolModule m)
		{
			m.Aushaengen(ex => Log.LogError("Module '" + m.Section + "': unpatching failed - " + ex));
			m.Aktiv = false;
			try
			{
				m.Entfernt();
			}
			catch (Exception ex)
			{
				Log.LogError("Module '" + m.Section + "': cleanup failed - " + ex);
			}
			Log.LogInfo("Module '" + m.Section + "' off.");
		}

		internal void Update()
		{
			if (Module == null)
			{
				return;
			}
			foreach (QolModule m in Module)
			{
				Abgleichen(m);
				if (!m.Aktiv)
				{
					continue;
				}
				try
				{
					m.Tick();
				}
				catch (Exception ex)
				{
					if (_tickFehler.Add(m))
					{
						Log.LogError("Module '" + m.Section + "': error in Update - " + ex);
					}
				}
			}
		}

		internal void OnGUI()
		{
			if (Module == null)
			{
				return;
			}
			foreach (QolModule m in Module)
			{
				if (!m.Aktiv)
				{
					continue;
				}
				try
				{
					m.Gui();
				}
				catch (Exception ex)
				{
					if (_tickFehler.Add(m))
					{
						Log.LogError("Module '" + m.Section + "': error in OnGUI - " + ex);
					}
				}
			}
		}
	}

	public class Treiber : MonoBehaviour
	{
		public Treiber(IntPtr pointer)
			: base(pointer)
		{
		}

		private void Update()
		{
			Plugin.Instance.Update();
		}

		private void OnGUI()
		{
			Plugin.Instance.OnGUI();
		}
	}
}
