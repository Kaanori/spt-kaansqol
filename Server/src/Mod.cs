// ---------------------------------------------------------------
//  Kaan's QoL  -  server part
//
//  Combines the former server mods BalsamDauer, AlleAusgaenge,
//  KeinAufgabenFehlschlag and the server part of GespraechsFolgen.
//  The first three work at server start (IOnLoad) on the
//  database in memory (quest rework: Quests/KeinAufgabenFehlschlag.cs,
//  its own IOnLoad with late priority); the router (AufgabenRouter.cs)
//  answers the client's request. The settings are in
//  config.json next to the DLL (see Einstellungen.cs).
// ---------------------------------------------------------------
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

// "Path" also exists in the EFT models (waypoints) - set an alias.
using Pfad = System.IO.Path;

namespace KaansQoL.Server;

public record ModMetadata : IModMetadata
{
	public string ModGuid { get; init; } = "com.kaan.qol";
	public string Name { get; init; } = "KaansQoL";
	public string Author { get; init; } = "Kaan";
	public List<string>? Contributors { get; init; } = new();
	public SemanticVersioning.Version Version { get; init; } = new(2, 6, 1);
	public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
	public bool HasPrepatcher { get; init; } = false;
	public List<string>? Incompatibilities { get; init; } = new();
	public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = new();
	public string? Url { get; init; } = "";
	public string License { get; init; } = "MIT";
}

/// <summary>The settings the server runs with - shared with EinstellungsRouter.cs.</summary>
internal static class Zustand
{
	public const string Version = "2.6.1";
	public static readonly object Sperre = new();
	public static QolEinstellungen? Einst;
	public static string Ordner = ".";
	public static ISptLogger<KaansQoLServer>? Logger;
	public static TemplateTable? Vorlagen;
}

/// <summary>Detects whether an old standalone mod is still in user/mods.</summary>
internal static class AlteMods
{
	public static bool Da(string ordnerName, string dll)
	{
		try
		{
			string ordner = Pfad.GetDirectoryName(typeof(AlteMods).Assembly.Location) ?? ".";
			string mods = Pfad.GetDirectoryName(ordner.TrimEnd(Pfad.DirectorySeparatorChar, '/')) ?? ".";
			return File.Exists(Pfad.Combine(mods, ordnerName, dll));
		}
		catch
		{
			return false;
		}
	}
}

[Injectable(InjectionType.Singleton)]
public class KaansQoLServer(
	ISptLogger<KaansQoLServer> logger,
	TemplateTable vorlagen,
	LocationTable karten) : IOnLoad
{
	public Task OnLoadAsync(CancellationToken abbruch)
	{
		try
		{
			string ordner = Pfad.GetDirectoryName(typeof(KaansQoLServer).Assembly.Location) ?? ".";

			// Are the old standalone mods still there? Then both set the same values (harmless, but twice).
			string mods = Pfad.GetDirectoryName(ordner.TrimEnd(Pfad.DirectorySeparatorChar, '/')) ?? ".";
			foreach (var alt in new[] { ("BalsamDauer", "BalsamDauer.dll"), ("AlleAusgaenge", "AlleAusgaenge.dll"),
				("KeinAufgabenFehlschlag", "KeinAufgabenFehlschlag.dll"), ("GespraechsFolgen", "GespraechsFolgenServer.dll") })
			{
				if (File.Exists(Pfad.Combine(mods, alt.Item1, alt.Item2)))
				{
					logger.Warning($"[Kaan's QoL] The old server mod {alt.Item1} is still installed - it does the same work "
					               + "as the matching part of this mod. Move the folder out of user/mods to avoid doing it twice.");
				}
			}

			var einst = Einstellungen.Laden(ordner, s => logger.Info("[Kaan's QoL] " + s), s => logger.Warning("[Kaan's QoL] " + s));

			BalsamDauer.Merken(vorlagen);
			if (einst.BalsamDuration.Enabled)
			{
				BalsamDauer.Anwenden(logger, vorlagen, einst.BalsamDuration);
			}
			// For the F12 menu of the client (EinstellungsRouter.cs).
			Zustand.Einst = einst;
			Zustand.Ordner = ordner;
			Zustand.Logger = logger;
			Zustand.Vorlagen = vorlagen;
			AlleAusgaenge.Merken(karten);
			if (einst.AllExtracts.Enabled)
			{
				AlleAusgaenge.Anwenden(s => logger.Success(s), s => logger.Warning(s), karten, einst.AllExtracts);
			}
			TauschStapel.Anwenden(logger, vorlagen, einst.BarterStacks);
			FaltGroessePatch.Vorlagen = vorlagen;
		}
		catch (Exception ex)
		{
			logger.Error("[Kaan's QoL] " + ex.Message);
		}

		// Each on its own: if one no longer fits after an SPT update, the others still work.
		int aktiv = 0;
		foreach (AbstractPatch patch in new AbstractPatch[]
			{ new AusbauPatch(), new VerbesserungPatch(), new BeutePatch(), new OpferPatch(), new FaltGroessePatch() })
		{
			try
			{
				patch.Enable();
				aktiv++;
			}
			catch (Exception ex)
			{
				logger.Error($"[Kaan's QoL] {patch.GetType().Name} could not be applied: {ex.Message}");
			}
		}
		logger.Info($"[Kaan's QoL] Stacks and folding: {aktiv} of 5 server patches active.");
		return Task.CompletedTask;
	}
}
