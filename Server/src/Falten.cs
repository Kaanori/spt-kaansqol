// ---------------------------------------------------------------
//  Fold backpacks and rigs, server half  -  NEW in Kaan's QoL 2.2.0
//
//  The "Fold" route of the server already stores the state on any
//  item. Only the size calculation ignores it for everything but
//  weapons - the server would then see the cells next to a folded
//  backpack as occupied. The size rule must be the same as in
//  src/Module/Falten/Modul.cs (client): half, rounded up.
//
//  Always active, because folded items may be in the profile.
// ---------------------------------------------------------------
using System.Reflection;
using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace KaansQoL.Server;

public class FaltGroessePatch : AbstractPatch
{
	public static TemplateTable? Vorlagen;

	public FaltGroessePatch() : base("com.kaan.qol.faltgroesse") { }

	protected override MethodBase? GetTargetMethod()
		=> AccessTools.Method(typeof(InventoryHelper), "GetSizeByInventoryItemHash");

	[PatchPostfix]
	private static void Postfix(MongoId itemTpl, MongoId itemId, InventoryItemHash inventoryItemHash, ref (int, int) __result)
	{
		if (Vorlagen is null || !inventoryItemHash.ByItemId.TryGetValue(itemId, out var item)
		    || item.Upd?.Foldable?.Folded != true || !Vorlagen.Items.TryGetValue(itemTpl, out var vorlage)
		    || vorlage.Properties is null
		    || !(Abstammung.Von(Vorlagen, vorlage, BaseClasses.BACKPACK) || Abstammung.Von(Vorlagen, vorlage, BaseClasses.VEST)))
		{
			return;
		}
		__result = (((int)vorlage.Properties.Width + 1) / 2, ((int)vorlage.Properties.Height + 1) / 2);
	}
}
