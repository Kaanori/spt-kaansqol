// ---------------------------------------------------------------
//  Balm duration  (formerly its own server mod BalsamDauer)
//
//  At server start, sets the effect duration of the Golden Star balm
//  (golden_star_balm) to a configurable value. Default: 15 min.
//
//  Out of the box the balm lasts
//      Pain (Pain)                350 s  = 5:50 min
//      Radiation (RadExposure)    400 s  = 6:40 min
//  Both are raised to the configured duration.
//
//  Why a separate mod:
//  SVM knows no effect durations of individual items - the whole
//  preset set contains nothing about it. And touching the database
//  directly no longer works since SPT 4.1: it is checksum-protected, a
//  modified items.json aborts the server start. Mods are allowed to
//  change the same table at runtime - that is what they are for.
//
//  Deliberately NOT touched: the balm's three StimulatorBuffs
//  (BuffsGoldenStarBalm, 5 s each). These are +1 energy and +1 hydra-
//  tion PER SECOND - stretched to 15 min that would be +900 energy and
//  +900 hydration from one balm. The 5 s are not a typo by BSG
//  here, but the way the intake is accounted for.
//
//  The duration is in config.json (balsamDuration.minutes).
// ---------------------------------------------------------------
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace KaansQoL.Server;

internal static class BalsamDauer
{
	// Golden Star balm ("Zvezdochka"), template ID from templates/items.json.
	private const string BalsamId = "5751a89d24597722aa0e8db0";

	public static void Anwenden(ISptLogger<KaansQoLServer> logger, TemplateTable vorlagen, BalsamEinstellungen einst)
	{
		double minuten = einst.Minutes;
		List<string> effekte = einst.Effects.Count > 0 ? einst.Effects : new List<string> { "Pain", "RadExposure" };

		if (minuten <= 0)
		{
			logger.Info("[Balm Duration] minutes <= 0 - nothing to do.");
			return;
		}

		var sekunden = minuten * 60.0;

		if (!vorlagen.Items.TryGetValue(BalsamId, out var balsam))
		{
			logger.Warning($"[Balm Duration] Template {BalsamId} not found - "
			               + "has the ID changed?");
			return;
		}

		var schaden = balsam.Properties?.EffectsDamage;
		if (schaden is null || schaden.Count == 0)
		{
			logger.Warning("[Balm Duration] The balm has no effects_damage - "
			               + "nothing to change.");
			return;
		}

		var geaendert = new List<string>();

		foreach (var name in effekte)
		{
			if (!Enum.TryParse<DamageEffectType>(name, ignoreCase: true, out var art))
			{
				logger.Warning($"[Balm Duration] Unknown effect \"{name}\" in "
				               + "config.json - skipped.");
				continue;
			}

			if (!schaden.TryGetValue(art, out var eigenschaften))
			{
				logger.Warning($"[Balm Duration] The balm has no effect {art} - "
				               + "skipped.");
				continue;
			}

			var vorher = eigenschaften.Duration;
			eigenschaften.Duration = sekunden;
			geaendert.Add($"{art} {vorher:0} s -> {sekunden:0} s");
		}

		if (geaendert.Count == 0)
		{
			logger.Warning("[Balm Duration] Not a single effect changed.");
			return;
		}

		logger.Success($"[Balm Duration] Golden Star balm set to {minuten} min: "
		               + string.Join(", ", geaendert) + ".");
	}
}
