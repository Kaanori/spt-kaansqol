// ---------------------------------------------------------------
//  Sort button for secure container and backpack
//
//  The stash already has a sort button in the game: the component
//  EFT.UI.DragAndDrop.GridSortPanel. It carries all the logic in
//  itself - confirmation, progress display, InteractionsHandlerClass
//  .Sort and the network transfer.
//
//  That is why NOTHING is rebuilt here: an existing GridSortPanel
//  is cloned, hung into the view of the container and pointed at it with
//  Show(steuerung, behaelter). As a result the button looks
//  like the one in the stash and behaves the same way.
//
//  It is attached at ContainedGridsView.Show - the view that shows
//  the contents of secure container and backpack in the
//  equipment screen.
// ---------------------------------------------------------------
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace KaansQoL.Sortierknopf
{
	internal sealed class SortierknopfModule : QolModule
	{
		public override string Id => "Sortierknopf";

		public override string Section => "03 Sort Button";

		public override string Beschreibung =>
			"Adds the stash's sort button to the secure container and backpack view, and allows sorting during a raid.";

		public override string AlteGuid => "com.kaan.sortierknopf";

		public override string AlterName => "Sortierknopf";

		public override MigRow[] Umzug => new[]
		{
			new MigRow("1. Allgemein", "Eingeschaltet", "Enabled"),
			new MigRow("1. Allgemein", "Im Sicherheitsbehaelter", "In secure container"),
			new MigRow("1. Allgemein", "Im Rucksack", "In backpack"),
			new MigRow("1. Allgemein", "In jedem Behaelter", "In every container"),
			new MigRow("1. Allgemein", "Auch im Raid sortieren", "Sort in raid too"),
			new MigRow("2. Lage", "Versatz waagerecht", "Offset horizontal"),
			new MigRow("2. Lage", "Versatz senkrecht", "Offset vertical"),
			new MigRow("2. Lage", "Oben rechts verankern", "Anchor top right"),
			new MigRow("2. Lage", "Ebene", "Level"),
			new MigRow("2. Lage", "Groesse", "Size")
		};

		protected override void BindSettings(ConfigFile cfg)
		{
			string s = Section;
			Modul.An = Enabled;
			Modul.Sicherheitsbehaelter = Cfg.Bind(cfg, s, "In secure container", true, "Show the sort button in the secure container.");
			Modul.Rucksack = Cfg.Bind(cfg, s, "In backpack", true, "Show the sort button in the backpack.");
			Modul.Alles = Cfg.Bind(cfg, s, "In every container", false,
				"Pockets, vests, cases and crates get the button too.");
			Modul.ImRaid = Cfg.Bind(cfg, s, "Sort in raid too", true,
				"The game blocks sorting completely during a raid - even its own buttons. Without this\n"
				+ "setting it only says \"is not appropriate for sorting\" when you press the button.\n"
				+ "The block is lifted only for containers that belong to you.");
			Modul.Leeren = Cfg.Bind(cfg, s, "Empty backpack button", true,
				"A second button on the worn backpack: moves everything in it into the stash.\n"
				+ "What does not fit stays in the backpack. Not shown in raid.");
			Modul.VersatzX = Cfg.Bind(cfg, s, "Offset horizontal", -6f,
				"From the chosen corner. With the anchor on the right, negative values go left.",
				new AcceptableValueRange<float>(-400f, 400f));
			Modul.VersatzY = Cfg.Bind(cfg, s, "Offset vertical", 24f,
				"Positive = up.", new AcceptableValueRange<float>(-400f, 400f));
			Modul.Rechts = Cfg.Bind(cfg, s, "Anchor top right", true, "Off = top left.");
			Modul.Ebene = Cfg.Bind(cfg, s, "Level", 1,
				"Which element the button is attached to. 0 = the grid view itself, 1 = one level up "
				+ "(where the BACKPACK heading sits), 2 = two levels up. The names are written to the log when it is set.",
				new AcceptableValueRange<int>(0, 3));
			Modul.Groesse = Cfg.Bind(cfg, s, "Size", 1f, "1 = like in the stash.",
				new AcceptableValueRange<float>(0.3f, 2f));
		}

		public override void Apply()
		{
			// Register with IL2CPP before the first GetComponent<UnserKnopf>.
			if (!ClassInjector.IsTypeRegisteredInIl2Cpp<UnserKnopf>())
			{
				ClassInjector.RegisterTypeInIl2Cpp<UnserKnopf>();
			}
			if (!ClassInjector.IsTypeRegisteredInIl2Cpp<EntleerenHinweis>())
			{
				ClassInjector.RegisterTypeInIl2Cpp<EntleerenHinweis>();
			}
			Aktivieren(new AnsichtPatch());
			Aktivieren(new SortierenPatch());
			Aktivieren(new SortPruefungPatch());
			Aktivieren(new RaidOperationPatch());
			Aktivieren(new SuchstandPatch());
		}
	}

	internal static class Modul
	{
		internal static ManualLogSource Log => KaansQoL.Plugin.Log;

		internal static ConfigEntry<bool> An;

		internal static ConfigEntry<bool> Sicherheitsbehaelter;

		internal static ConfigEntry<bool> Rucksack;

		internal static ConfigEntry<bool> Alles;

		internal static ConfigEntry<bool> ImRaid;

		internal static ConfigEntry<bool> Leeren;

		internal static ConfigEntry<float> VersatzX;

		internal static ConfigEntry<float> VersatzY;

		internal static ConfigEntry<bool> Rechts;

		internal static ConfigEntry<int> Ebene;

		internal static ConfigEntry<float> Groesse;
	}

	/// <summary>Marks our own buttons so that no second ones are created.</summary>
	internal class UnserKnopf : MonoBehaviour
	{
		public UnserKnopf(IntPtr pointer) : base(pointer) { }

	}

	internal class AnsichtPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

		// There are two Show methods: the abstract one with six parameters and
		// the implemented one with eight. The second is wanted - via the
		// parameter count instead of the types, because one of them
		// (FilterPanel) is in none of the referenced assemblies.
		private static MethodBase Ziel()
		{
			foreach (MethodInfo m in typeof(ContainedGridsView).GetMethods(
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (m.Name == "Show" && !m.IsAbstract && m.GetParameters().Length == 8)
				{
					Modul.Log.LogInfo("Sort button hooks onto " + m.DeclaringType.Name + ".Show");
					return m;
				}
			}
			Modul.Log.LogError("ContainedGridsView.Show with eight parameters not found.");
			return null;
		}

		[PatchPostfix]
		private static void Danach(ContainedGridsView __instance, CompoundItem compoundItem,
								   EFT.InventoryLogic.ItemController itemController)
		{
			try
			{
				if (!Modul.An.Value || __instance == null || compoundItem == null)
				{
					return;
				}
				if (!Zustaendig(compoundItem))
				{
					return;
				}

				GridSortPanel vorlage = Vorlage(__instance);
				if (vorlage == null)
				{
					Modul.Log.LogWarning("No GridSortPanel found to clone - "
						+ "open the stash once, then it is loaded.");
					return;
				}
				Transform eltern = Elternteil(__instance.transform);
				if (eltern == null || eltern.GetComponentInChildren<UnserKnopf>() != null)
				{
					return;
				}

				// Get the controller FIRST. Without it the button would only be
				// decoration - then do not create one at all.
				InventoryController steuerung = itemController?.TryCast<InventoryController>();
				if (steuerung == null)
				{
					Modul.Log.LogWarning("No inventory controller - no sort button for "
						+ compoundItem.TemplateId);
					return;
				}

				GridSortPanel klon = UnityEngine.Object.Instantiate(vorlage, eltern, worldPositionStays: false);
				try
				{
					klon.gameObject.name = "SortierknopfKaan";
					klon.gameObject.AddComponent<UnserKnopf>();
					Entschaerfen(klon);
					Platzieren(klon.transform.TryCast<RectTransform>(), vorlage.transform.TryCast<RectTransform>());
					klon.gameObject.SetActive(value: true);
					Anrichten(klon, steuerung, compoundItem);
					// _canvasGroup is already empty in the stash template -
					// the game never calls SetUnlockStatus there itself. Without a
					// CanvasGroup the button is fully visible and
					// usable anyway; only if there is one is it unlocked.
					if (klon._canvasGroup != null)
					{
						klon.SetUnlockStatus(value: true);
					}
					Modul.Log.LogInfo("Sort button placed on " + compoundItem.TemplateId
						+ " | chain: " + Kette(__instance.transform));
				}
				catch (Exception ex)
				{
					// Leave nothing half-finished behind - otherwise
					// stray bars hang on screen.
					UnityEngine.Object.Destroy(klon.gameObject);
					Modul.Log.LogError("Building the sort button failed, clone removed: " + ex);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Sort button: " + ex);
			}
			finally
			{
				// Independent of the sort button, but placed next to it.
				if (__instance != null)
				{
					Entleeren.Anbringen(Elternteil(__instance.transform), compoundItem, itemController);
				}
			}
		}

		/// <summary>Names of the parent elements - for setting the level.</summary>
		private static string Kette(Transform t)
		{
			string s = "";
			int i = 0;
			while (t != null && i < 4)
			{
				s += ((i > 0) ? " < " : "") + i + ":" + t.name;
				t = t.parent;
				i++;
			}
			return s;
		}

		/// <summary>
		/// Points the clone at container and controller - WITHOUT Show().
		///
		/// The mod ChouUn.Iof hangs a postfix on GridSortPanel.Show.
		/// It expects a panel that sits inside the game's UI structure,
		/// and grabs into thin air with our freshly created clone. The result
		/// was the message "ChouUn.Iof threw an exception" in game.
		///
		/// Show() itself does nothing more than set two fields - we
		/// can do that directly, then no third-party postfix runs there either.
		/// </summary>
		private static void Anrichten(GridSortPanel klon, InventoryController steuerung, CompoundItem item)
		{
			klon._controller = steuerung;
			klon._item = item;
		}

		private static bool Zustaendig(CompoundItem item)
		{
			if (Modul.Alles.Value)
			{
				return true;
			}
			try
			{
				string slot = item.CurrentAddress?.Container?.ID;
				if (Modul.Sicherheitsbehaelter.Value && slot == "SecuredContainer")
				{
					return true;
				}
				if (Modul.Rucksack.Value && slot == "Backpack")
				{
					return true;
				}
			}
			catch
			{
			}
			return false;
		}

		/// <summary>
		/// Any already loaded GridSortPanel as template - the one of the
		/// stash. FindObjectsOfTypeAll also finds hidden ones.
		/// </summary>
		private static GridSortPanel Vorlage(ContainedGridsView ansicht)
		{
			GridSortPanel[] alle = Resources.FindObjectsOfTypeAll<GridSortPanel>();
			for (int i = 0; i < alle.Length; i++)
			{
				GridSortPanel p = alle[i];
				if (p == null || p.GetComponent<UnserKnopf>() != null)
				{
					continue;
				}
				if (ansicht != null && p.transform.IsChildOf(ansicht.transform))
				{
					continue;
				}
				return p;
			}
			return null;
		}

		/// <summary>
		/// Takes from the clone everything with which it could intercept input.
		///
		/// The GridSortPanel comes with a loading overlay (_loaderPanel) that
		/// is laid over the area while sorting. In the clone it is
		/// never switched off again - so it lies invisibly in the way
		/// and swallows mouse wheel and clicks. Exactly that blocked
		/// scrolling in the crates.
		///
		/// In addition, EVERY graphic except that of the button itself is
		/// deregistered from input. After that the clone can only intercept
		/// something where the button really sits.
		/// </summary>
		private static void Entschaerfen(GridSortPanel klon)
		{
			try
			{
				GameObject go = klon._loaderPanel;
				if (go != null && go != klon.gameObject)
				{
					go.SetActive(value: false);
					Modul.Log.LogInfo("Sort button: _loaderPanel turned off.");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogWarning("Overlay cannot be turned off: " + ex.Message);
			}
			try
			{
				Graphic behalten = null;
				Button knopf = klon.GetComponentInChildren<Button>(includeInactive: true);
				if (knopf != null)
				{
					behalten = knopf.targetGraphic;
				}
				Graphic[] alle = klon.GetComponentsInChildren<Graphic>(includeInactive: true);
				int aus = 0;
				for (int i = 0; i < alle.Length; i++)
				{
					if (alle[i] != null && alle[i] != behalten && alle[i].raycastTarget)
					{
						alle[i].raycastTarget = false;
						aus++;
					}
				}
				if (aus > 0)
				{
					Modul.Log.LogInfo("Sort button: " + aus + " graphics removed from input.");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogWarning("Raycast cannot be turned off: " + ex.Message);
			}
		}

		private static void Platzieren(RectTransform rt, RectTransform vorlage)
		{
			if (rt == null)
			{
				return;
			}
			// Hang it in a CORNER and take over the size of the template.
			// Without this the clone keeps the stretching of its original
			// place in the stash - hence the long bars across the
			// screen.
			float x = (Modul.Rechts.Value ? 1f : 0f);
			rt.anchorMin = new Vector2(x, 1f);
			rt.anchorMax = new Vector2(x, 1f);
			rt.pivot = new Vector2(x, 1f);
			if (vorlage != null && vorlage.rect.width > 1f && vorlage.rect.height > 1f)
			{
				rt.sizeDelta = new Vector2(vorlage.rect.width, vorlage.rect.height);
			}
			else if (rt.sizeDelta.x < 1f || rt.sizeDelta.y < 1f)
			{
				rt.sizeDelta = new Vector2(28f, 28f);
			}
			rt.offsetMin = new Vector2(rt.offsetMin.x, rt.offsetMin.y);
			rt.anchoredPosition = new Vector2(Modul.VersatzX.Value, Modul.VersatzY.Value);
			rt.localScale = Vector3.one * Modul.Groesse.Value;
			rt.localRotation = Quaternion.identity;

			// If the button sits in an element with automatic layout,
			// that would otherwise immediately push it somewhere else again.
			LayoutElement le = rt.GetComponent<LayoutElement>();
			if (le == null)
			{
				le = rt.gameObject.AddComponent<LayoutElement>();
			}
			le.ignoreLayout = true;
		}

		/// <summary>
		/// The element it is attached to. One level above the
		/// grid view sits the area with the heading.
		/// </summary>
		private static Transform Elternteil(Transform ansicht)
		{
			Transform t = ansicht;
			for (int i = 0; i < Modul.Ebene.Value; i++)
			{
				if (t.parent == null)
				{
					break;
				}
				t = t.parent;
			}
			return t;
		}
	}

	// ---------------------------------------------------------------
	//  Enable sorting in raid
	//
	//  In raid the game does not allow sorting at all - not even
	//  its own buttons. The reason is in
	//  EFT.InventoryLogic.InventoryController:
	//
	//      public virtual bool IsAllowedToSort(CompoundItem item)
	//      {
	//          return false;
	//      }
	//
	//  Only BackEndInventoryController - the controller of menu and
	//  stash - overrides this and allows it if the container
	//  belongs to it:
	//
	//      return item.CurrentAddress?.GetOwner() == this;
	//
	//  In raid, however, the character is attached to
	//  SinglePlayerInventoryController. That inherits, via
	//  PlayerInventoryController, the version that always says no -
	//  hence the message "... is not appropriate for sorting".
	//
	//  Here the same rule that BSG uses in the menu is applied.
	//  Limited to PlayerInventoryController, so that other
	//  player bodies (ObservedPlayerInventoryController, likewise
	//  derived directly from InventoryController) stay
	//  out.
	//
	//  SPT 5.0 (IL2CPP): IsAllowedToSort itself ("return false") must
	//  not be patched - over a thousand methods of the game share
	//  this machine code. Patched instead are the two
	//  places that ask about it when sorting: ItemManipulator.Sort
	//  and ApplySortItemsPositionResult.CanExecute. The game's own
	//  buttons in container windows stay hidden in raid.
	// ---------------------------------------------------------------
	internal static class Raid
	{
		internal static bool Darf(InventoryController steuerung, CompoundItem item)
		{
			if (Modul.ImRaid == null || !Modul.ImRaid.Value || steuerung == null || item == null
				|| steuerung.TryCast<Player.PlayerInventoryController>() == null)
			{
				return false;
			}
			// The same condition as in the menu: the container must
			// belong to this controller itself. GetOwnerOrNull instead of
			// GetOwner - the throwing version would raise an exception for an item
			// that was just put down.
			var besitzer = item.CurrentAddress?.GetOwnerOrNull();
			return besitzer != null && besitzer.Pointer == steuerung.Pointer;
		}

		/// <summary>
		/// ItemManipulator.Sort without the question IsAllowedToSort - rebuilt step
		/// by step following the game code of 4.1.
		/// </summary>
		internal static OperationResult<ApplySortItemsPositionResult> Sortieren(
			CompoundItem behaelter, InventoryController steuerung, bool simulate)
		{
			var raster = behaelter.Grids;
			var alle = new List<Item>();
			foreach (EFT.InventoryLogic.Grid g in raster)
			{
				foreach (Item i in g.Items.ToManagedList())
				{
					if (!g.CanAccept(i))
					{
						return new AutomaticSortNonFilteredItemError(behaelter, i);
					}
					if (i.PinLockState == EItemPinLockState.Free)
					{
						alle.Add(i);
					}
				}
			}

			var entfernt = new Il2CppSystem.Collections.Generic.List<ContainerRemoveResult>();
			var abgelegt = new Il2CppSystem.Collections.Generic.List<GridAddResult>();

			bool zurueck = false;

			void EntfernenZurueck()
			{
				zurueck = true;
				for (int i = entfernt.Count - 1; i >= 0; i--) entfernt[i].RollBack();
			}

			void AblegenZurueck()
			{
				for (int i = abgelegt.Count - 1; i >= 0; i--) abgelegt[i].RollBack();
			}

			try
			{
				foreach (Item i in alle)
				{
					var weg = i.Parent.Remove(i, simulate: false);
					if (weg.Failed)
					{
						EntfernenZurueck();
						return weg.Error;
					}
					entfernt.Add(weg.Value);
				}

				List<Item> offen = ItemSorter.Sort(
					alle.ToIl2CppList().Cast<Il2CppSystem.Collections.Generic.IEnumerable<Item>>()).ToManagedList();
				int versuche = 5;
				while (offen.Count > 0 && versuche > 0)
				{
					Item item = offen[0];
					offen.RemoveAt(0);
					bool passt = false;
					foreach (EFT.InventoryLogic.Grid g in raster)
					{
						var dazu = g.AddAnywhere(item, EErrorHandlingType.Ignore);
						if (!dazu.Failed)
						{
							passt = true;
							abgelegt.Add(dazu.Value);
							break;
						}
					}
					if (passt)
					{
						continue;
					}
					versuche--;
					while (abgelegt.Count > 0)
					{
						GridAddResult letzte = abgelegt[abgelegt.Count - 1];
						Item vorher = letzte.Item;
						EFT.InventoryLogic.Grid fach = letzte.Grid;
						letzte.RollBack();
						abgelegt.RemoveAt(abgelegt.Count - 1);
						offen.Insert(0, vorher);
						var neu = fach.AddAnywhere(item, EErrorHandlingType.Ignore);
						if (!neu.Failed)
						{
							passt = true;
							abgelegt.Add(neu.Value);
							break;
						}
					}
					if (!passt)
					{
						offen.Insert(0, item);
						break;
					}
				}

				bool alles = offen.Count == 0;
				if (!alles || simulate)
				{
					AblegenZurueck();
					EntfernenZurueck();
				}
				if (!alles)
				{
					return new AutomaticSortFailedError(behaelter);
				}
				return new OperationResult<ApplySortItemsPositionResult>(new ApplySortItemsPositionResult(
					behaelter,
					entfernt.Cast<Il2CppSystem.Collections.Generic.IEnumerable<ContainerRemoveResult>>(),
					abgelegt.Cast<Il2CppSystem.Collections.Generic.IEnumerable<GridAddResult>>(),
					steuerung));
			}
			catch
			{
				// Failed midway: first put everything back, otherwise the
				// items already taken out would be gone.
				if (!zurueck)
				{
					AblegenZurueck();
					EntfernenZurueck();
				}
				throw;
			}
		}
	}

	internal class SortierenPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Sort));
		}

		// 5.0-CHECK: Raid.Sortieren follows the body of ItemManipulator.Sort from 4.1 (the
		// 5.0 body cannot be viewed), and the result is a struct of the game
		// that comes back from a prefix. Sort in raid and look at the inventory.
		[PatchPrefix]
		private static bool Vorher(CompoundItem sortedItem, InventoryController controller, bool simulate,
			ref OperationResult<ApplySortItemsPositionResult> __result)
		{
			try
			{
				if (!Raid.Darf(controller, sortedItem))
				{
					return true;
				}
				__result = Raid.Sortieren(sortedItem, controller, simulate);
				return false;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Sort button: sorting in raid - " + ex);
				return true;
			}
		}
	}

	internal class SortPruefungPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ApplySortItemsPositionResult), nameof(ApplySortItemsPositionResult.CanExecute));
		}

		[PatchPostfix]
		private static void Danach(ApplySortItemsPositionResult __instance, ref bool __result)
		{
			try
			{
				// Never turn a yes from the game into a no.
				if (!__result)
				{
					__result = Raid.Darf(__instance._inventoryController, __instance._sortedItem);
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Sort button: raid unlock - " + ex);
			}
		}
	}

	// ---------------------------------------------------------------
	//  Sorting in raid: the missing operation
	//
	//  The permission above is not enough on its own. The sort button builds an
	//  ApplySortItemsPositionResult and passes it to
	//  TryRunNetworkTransaction. There it becomes an operation:
	//
	//    - In the menu, BackEndInventoryController
	//      .ConvertOperationResultToOperation turns it into an
	//      ApplyInventoryChangesOperation. That moves the items
	//      and reports all events on completion (Dispose) - only
	//      that makes the open grid view rebuild.
	//    - In raid the base version in ItemController runs. It does not know
	//      sorting and throws
	//        "operationResult is of unexpected type
	//         ApplySortItemsPositionResult"
	//      (found in Logs/.../errors.log).
	//
	//  Consequences of the exception in raid:
	//    - Without third-party mods: nothing is sorted at all, and the button
	//      stays "busy" until closing (ChangeProgress(false)
	//      is never reached).
	//    - With UIFixes ("Stack before sort"): UIFixes sorts with
	//      simulate:false, so the items have already moved - but
	//      not a single event is reported. The view stays old,
	//      the search state keeps the old slots, and after
	//      reopening, the moved items appear as
	//      hatched "unsearched" cells.
	//
	//  Remedy: use the same operation in raid as in the menu.
	//  ApplyInventoryChangesOperation works purely locally (remove +
	//  place); only ToDescriptor() would be needed for real online
	//  play, and the single-player raid never calls that.
	//  Limited like the permission: only the controller of your own
	//  character and only if it may sort this container
	//  (so never crates or bodies). The menu never reaches this
	//  patch - BackEndInventoryController takes care of the sorting
	//  itself beforehand.
	// ---------------------------------------------------------------
	internal class RaidOperationPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return Ziel();
		}

		private static MethodBase Ziel()
		{
			return AccessTools.Method(typeof(ItemController),
				nameof(ItemController.ConvertOperationResultToOperation));
		}

		[PatchPrefix]
		private static bool Vorher(ItemController __instance, IOperationResult operationResult,
								   ref EFT.InventoryLogic.Operations.AbstractOperation __result)
		{
			try
			{
				ApplySortItemsPositionResult sortieren = operationResult?.TryCast<ApplySortItemsPositionResult>();
				if (sortieren == null)
				{
					return true;
				}
				Player.PlayerInventoryController steuerung = __instance.TryCast<Player.PlayerInventoryController>();
				if (steuerung == null || !Raid.Darf(steuerung, sortieren._sortedItem))
				{
					return true;
				}
				__result = new EFT.InventoryLogic.Operations.ApplyInventoryChangesOperation(
					steuerung.GetAndIncrementNextOperationId(), steuerung, sortieren);
				return false;
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Sort button: raid operation - " + ex);
				return true;
			}
		}
	}

	// ---------------------------------------------------------------
	//  Sorting in raid: items stay "known"
	//
	//  In raid every container of the player is searchable
	//  (ISearchableContainer). The search state is tied to the item AND
	//  the exact position: ActiveSearchController.IsItemKnown compares the
	//  remembered slot (_knownItems[item]) with the current address.
	//  An ordinary move (AddResult.RaiseEvents) records the
	//  new slot - sorting does not: ItemManipulator.Sort places
	//  the items anew via Grid.AddAnywhere (GridAddResult),
	//  and ApplySortItemsPositionResult.RaiseEvents only reports
	//  remove/add. Everything that changes its slot during sorting
	//  then counts as unsearched and is shown hatched
	//  until you press "Search".
	//
	//  The game itself does not know the problem, because it does not allow
	//  sorting in raid at all - only SortierenPatch and RaidOperationPatch
	//  above make it possible (RaiseEvents runs in raid via
	//  ApplyInventoryChangesOperation.Dispose).
	//  So here: what was known before sorting is also known at the new
	//  slot. Runs BEFORE the events are reported, so that the
	//  views are created as known items right away. Outside
	//  the raid no compartment is searchable, then nothing happens.
	// ---------------------------------------------------------------
	internal class SuchstandPatch : ModulePatch
	{
		protected override MethodBase GetTargetMethod()
		{
			return AccessTools.Method(typeof(ApplySortItemsPositionResult), nameof(ApplySortItemsPositionResult.RaiseEvents));
		}

		[PatchPrefix]
		private static void Vorher(ApplySortItemsPositionResult __instance, CommandStatus status)
		{
			try
			{
				if (status != CommandStatus.Succeed)
				{
					return;
				}
				IPlayerSearchController suche = __instance._inventoryController?.SearchController?.TryCast<IPlayerSearchController>();
				if (suche == null || __instance._removeResults == null || __instance._addResults == null)
				{
					return;
				}
				Dictionary<Item, ItemAddress> vorher = new Dictionary<Item, ItemAddress>();
				foreach (ContainerRemoveResult r in __instance._removeResults.ToManagedList())
				{
					if (r?.Item != null && r.Address != null)
					{
						vorher[r.Item] = r.Address;
					}
				}
				int nachgetragen = 0;
				foreach (GridAddResult a in __instance._addResults.ToManagedList())
				{
					Item item = a?.Item;
					if (item == null || item.Parent == null || !vorher.TryGetValue(item, out ItemAddress alt))
					{
						continue;
					}
					// What was unknown before stays so - sorting is
					// not searching.
					if (!suche.IsItemKnown(item, alt) || suche.IsItemKnown(item, item.Parent))
					{
						continue;
					}
					suche.SetItemAsKnown(item, raiseEvents: false);
					nachgetragen++;
				}
				if (nachgetragen > 0)
				{
					Modul.Log.LogInfo("Sort button: " + nachgetragen + " items registered as known after sorting.");
				}
			}
			catch (Exception ex)
			{
				Modul.Log.LogError("Sort button: search state after sorting - " + ex);
			}
		}
	}
}
