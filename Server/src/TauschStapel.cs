// ---------------------------------------------------------------
//  Barter item stacks  -  NEW in Kaan's QoL 2.2.0
//  (requested by MiLoZ on the Forge)
//
//  Raises StackMaxSize of barter items (screws, wires, tools, ...)
//  from 1 to barterStacks.maxStack. Only items whose stack size is
//  still 1 are changed, so other stack mods keep their values.
//
//  Left out on purpose:
//    - dog tags             each one has its own name and level
//    - fuel, filters and everything else with a fill level
//    - quest items
//    - graphics cards       the bitcoin farm swallows a whole stack
//
//  Some places in the server only expect stacks of money or ammo and
//  would delete or hand out a whole stack. The patches below fix them:
//    AusbauPatch / VerbesserungPatch   hideout upgrades take only what is needed
//    BeutePatch                        crates and airdrops still give single pieces
//    OpferPatch                        the cultist circle values every piece of a stack
//
//  The patches also stay active when stacking is switched off,
//  because stacks from before may still be in the profile.
//  Client half: src/Module/Stapeln/Modul.cs.
// ---------------------------------------------------------------
using System.Reflection;
using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Services;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Hideout;

namespace KaansQoL.Server;

internal static class TauschStapel
{
	// Graphics card: HideoutHelper adds the whole item to the bitcoin farm, a stack would count as one card.
	private const string Grafikkarte = "57347ca924597744596b4e71";

	/// <summary>All barter items that can be stacked by this mod (also filled when stacking is off).</summary>
	internal static readonly HashSet<MongoId> Teile = new();

	private static readonly Dictionary<MongoId, (int? Min, int? Max)> _ur = new();

	/// <summary>Put the game's own stack sizes back, then apply the settings again.</summary>
	public static void Umschalten(ISptLogger<KaansQoLServer> logger, TemplateTable vorlagen, StapelEinstellungen einst)
	{
		foreach (var (id, u) in _ur)
		{
			if (!vorlagen.Items.TryGetValue(id, out var item) || item.Properties is not { } p) continue;
			// Only items with a stack size of 1 are ever touched, see Anwenden.
			p.StackMaxSize = 1;
			p.StackMinRandom = u.Min;
			p.StackMaxRandom = u.Max;
		}
		Anwenden(logger, vorlagen, einst);
	}

	public static void Anwenden(ISptLogger<KaansQoLServer> logger, TemplateTable vorlagen, StapelEinstellungen einst)
	{
		var ausnahmen = new HashSet<string>(einst.Exceptions ?? new(), StringComparer.OrdinalIgnoreCase);
		int max = Math.Clamp(einst.MaxStack, 1, 1000);
		int n = 0;
		foreach (var (id, item) in vorlagen.Items)
		{
			var p = item.Properties;
			if (p is null || item.Type != "Item" || p.StackMaxSize != 1
			    || id.ToString() == Grafikkarte || ausnahmen.Contains(id.ToString()) || ausnahmen.Contains(item.Name ?? "")
			    || p.QuestItem == true || p.MaxResource > 0 || p.Resource > 0
			    || !Abstammung.Von(vorlagen, item, BaseClasses.BARTER_ITEM)
			    || Abstammung.Von(vorlagen, item, BaseClasses.DOGTAGS)
			    || Abstammung.Von(vorlagen, item, BaseClasses.FUEL))
			{
				continue;
			}
			Teile.Add(id);
			if (!einst.Enabled || max < 2)
			{
				continue;
			}
			_ur.TryAdd(id, (p.StackMinRandom, p.StackMaxRandom));
			p.StackMaxSize = max;
			p.StackMinRandom = 1;
			p.StackMaxRandom = 1;
			n++;
		}
		logger.Info(n > 0
			? $"[Barter Item Stacks] {n} barter items can be stacked up to {max}."
			: "[Barter Item Stacks] switched off.");
	}

	/// <summary>
	/// Takes the needed pieces from stacks that are bigger than the request and removes these entries from
	/// the list. What stays in the list is used up completely and is handled by the server as before.
	/// </summary>
	internal static List<Item> TeilstapelAbziehen(PmcData pmc, List<HideoutItem>? liste)
	{
		var geaendert = new List<Item>();
		if (liste is null || pmc?.Inventory?.Items is null)
		{
			return geaendert;
		}
		for (int i = liste.Count - 1; i >= 0; i--)
		{
			var bedarf = liste[i];
			var item = pmc.Inventory.Items.FirstOrDefault(x => x.Id == bedarf.Id);
			if (item?.Upd?.StackObjectsCount is not { } vorrat || !Teile.Contains(item.Template)
			    || bedarf.Count is not > 0 || vorrat <= bedarf.Count)
			{
				continue;
			}
			item.Upd.StackObjectsCount = vorrat - bedarf.Count;
			geaendert.Add(item);
			liste.RemoveAt(i);
		}
		return geaendert;
	}
}

/// <summary>Walks up the template tree.</summary>
internal static class Abstammung
{
	public static bool Von(TemplateTable vorlagen, TemplateItem item, MongoId ahne)
	{
		var id = item.Parent;
		for (int i = 0; i < 20 && vorlagen.Items.TryGetValue(id, out var vater); i++)
		{
			if (id == ahne)
			{
				return true;
			}
			id = vater.Parent;
		}
		return false;
	}
}

public class AusbauPatch : AbstractPatch
{
	public AusbauPatch() : base("com.kaan.qol.ausbau") { }

	protected override MethodBase? GetTargetMethod()
		=> AccessTools.Method(typeof(HideoutController), nameof(HideoutController.StartUpgrade));

	// The client has already taken the pieces from its own stack, so nothing is reported back.
	[PatchPrefix]
	private static void Prefix(PmcData pmcData, HideoutUpgradeRequestData request)
		=> TauschStapel.TeilstapelAbziehen(pmcData, request?.Items);
}

public class VerbesserungPatch : AbstractPatch
{
	public VerbesserungPatch() : base("com.kaan.qol.verbesserung") { }

	protected override MethodBase? GetTargetMethod()
		=> AccessTools.Method(typeof(HideoutController), nameof(HideoutController.ImproveArea));

	[PatchPrefix]
	private static void Prefix(PmcData pmcData, HideoutImproveAreaRequestData request, ref List<Item>? __state)
		=> __state = TauschStapel.TeilstapelAbziehen(pmcData, request?.Items);

	// Here the client waits for the server's answer: report the new stack sizes.
	[PatchPostfix]
	private static void Postfix(MongoId sessionId, ItemEventRouterResponse __result, List<Item>? __state)
	{
		if (__state is { Count: > 0 } && __result?.ProfileChanges is not null
		    && __result.ProfileChanges.TryGetValue(sessionId, out var aenderung) && aenderung.Items is not null)
		{
			aenderung.Items.ChangedItems ??= new();
			aenderung.Items.ChangedItems.AddRange(__state);
		}
	}
}

public class BeutePatch : AbstractPatch
{
	public BeutePatch() : base("com.kaan.qol.beute") { }

	protected override MethodBase? GetTargetMethod()
		=> AccessTools.Method(typeof(LootGenerator), "GetRandomisedStackCount");

	[PatchPostfix]
	private static void Postfix(TemplateItem item, LootRequest options, ref int __result)
	{
		if (__result > 1 && TauschStapel.Teile.Contains(item.Id)
		    && options?.ItemStackLimits?.ContainsKey(item.Id) != true)
		{
			__result = 1;
		}
	}
}

public class OpferPatch : AbstractPatch
{
	public OpferPatch() : base("com.kaan.qol.opfer") { }

	protected override MethodBase? GetTargetMethod()
		=> AccessTools.Method(typeof(CircleOfCultistService), "GetSacrificedItems");

	[PatchPostfix]
	private static void Postfix(List<Item> __result)
	{
		if (__result is null) return;
		foreach (var item in __result.ToList())
		{
			if (item.Upd?.StackObjectsCount is not > 1 || !TauschStapel.Teile.Contains(item.Template)) continue;
			for (int i = 1; i < (int)item.Upd.StackObjectsCount; i++)
			{
				// No SlotId: the server only deletes entries that lie in the circle, the real stack is one of them.
				__result.Add(new Item { Id = new MongoId(), Template = item.Template, Upd = new Upd { StackObjectsCount = 1 } });
			}
		}
	}
}
