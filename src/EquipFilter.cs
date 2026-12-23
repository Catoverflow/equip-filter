using System;
using HarmonyLib;
using UnityEngine;

// Equip Filter
//
// Choose Equip (or Use) in a water filter's right-click menu, then click a liquid container: the
// filter cleans what is in it, as if the liquid had been poured through a pitcher holding that
// filter. Dragging a filter onto a container is left to the game, so a container with filter
// slots (Artisan Workshop's jugs and tanks) still takes the filter into its slot.
//
// The game's own filter step (WaterHelper.HandleFilter) spends the filter's durability one step
// at a time, up to 10000 steps per liquid, and every step rewrites the filter's durability tags
// and redraws it; a large filter on a large tank took seconds. Here the same steps are counted in
// plain numbers and the filter's durability is written once.
namespace EquipFilter
{
	public class Mod : IMod
	{
		public void Init(ModManifest manifest)
		{
		}

		public void OnEnable()
		{
		}

		public void OnDisable()
		{
			Clicks.Reset();
		}
	}

	internal static class Filter
	{
		// A water filter without a use of its own. One that says for itself whether it can be equipped
		// (the UV lamp, or another mod's filter) also says what a click with it does, and keeps that.
		public static bool IsFilter(GameItem item)
		{
			return item != null && item.IsTag("WATER_FILTER") && item.maySelectSlotItemFunc == null && item.canSelectSlotItemFunc == null;
		}

		// A filter that can clean: one the player owns, with durability left. It need not lie in a grid:
		// Item Drawer takes one out of an equipped drawer and uses it before putting it back.
		public static bool Usable(GameItem filter)
		{
			return IsFilter(filter) && !filter.forceDisableUse
				&& GeneralHelper.IsItemEffectivelyOwned(filter) && DurabilityHelper.GetRealDurability(filter) > 0;
		}

		// What an equipped filter may be clicked on: a container the player owns with liquid in it.
		// Wine is left alone (a filter would take the fruit out of it).
		public static bool MayClean(GameItem filter, GameItem container)
		{
			return filter != container && Usable(filter) && container != null && container.IsTag("LIQUID_CONTAINER_TAG")
				&& !container.IsTag("WINE_CONTAINER_TAG") && GeneralHelper.IsItemEffectivelyOwned(container)
				&& !WaterHelper.IsEmpty(container);
		}

		// Whether a use takes anything out. The first liquid this filter can catch gets at least one
		// step, so it is enough to find one.
		public static bool WouldRemove(GameItem filter, GameItem container)
		{
			if (DurabilityHelper.GetRealDurability(filter) <= 0)
			{
				return false;
			}
			int size = filter.ReadTagInt("FILTER_SIZE_TAG");
			foreach (Liquid liquid in Liquid.Liquids)
			{
				int amount = container.ReadTagInt(liquid.currentPart);
				if (amount > 0 && Catches(liquid, size) && amount > Floor(liquid, amount))
				{
					return true;
				}
			}
			return false;
		}

		// The game's rules: a filter catches particles at least as large as its own size, never
		// microbes (those need the UV filter).
		static bool Catches(Liquid liquid, int size)
		{
			return liquid.identifier != "microbe" && size <= liquid.particleSize && liquid.filterVolumeRemoved > 0;
		}

		// The game's rules: a filter never takes a liquid below this share of what there was.
		static int Floor(Liquid liquid, int amount)
		{
			return (int)((double)amount * liquid.filterMinimumPurity);
		}

		// One use on a container: what the pitcher does to each liquid poured through it, in the
		// same order and with the same steps, but with the durability written once at the end.
		// False if nothing was taken out.
		public static bool Clean(GameItem filter, GameItem container)
		{
			int size = filter.ReadTagInt("FILTER_SIZE_TAG");
			int real = DurabilityHelper.GetRealDurability(filter);
			int fake = DurabilityHelper.GetFakeDurability(filter);
			int max = DurabilityHelper.GetMaxDurability(filter);
			int count = Liquid.Liquids.Count;
			int[] before = new int[count];
			int[] after = new int[count];
			bool changed = false;
			for (int i = 0; i < count; i++)
			{
				Liquid liquid = Liquid.Liquids[i];
				before[i] = container.ReadTagInt(liquid.currentPart);
				after[i] = Remaining(liquid, before[i], size, ref real, ref fake, max);
				changed |= after[i] != before[i];
			}
			if (!changed)
			{
				return false;
			}
			for (int i = 0; i < count; i++)
			{
				if (after[i] != before[i])
				{
					int value = after[i];
					container.ModifyTag(Liquid.Liquids[i].currentPart, state => state.Enable().SetInt(value), skipValidate: true);
				}
			}
			// What the game's last durability step would have written.
			DurabilityHelper.SetDurability(filter, real, fake, max, DurabilityHelper.GetDefDurability(filter));
			// What the game does to a container something was poured out of: its price, its
			// purity line and its picture.
			WaterFeatureHelper.OnLiquidContainerPourOutOf(container);
			return true;
		}

		// WaterHelper.HandleFilter for one liquid, with the filter's durability kept in numbers. Every
		// step costs the filter its usage and takes out a fixed volume, until the filter is spent,
		// the liquid is down to its floor, or 10000 steps have been taken.
		static int Remaining(Liquid liquid, int amount, int size, ref int real, ref int fake, int max)
		{
			if (amount <= 0 || real == 0 || !Catches(liquid, size))
			{
				return amount;
			}
			int floor = Floor(liquid, amount);
			int left = amount;
			for (int step = 0; real > 0 && left > floor && step < 10000; step++)
			{
				real = Mathf.Clamp(real - liquid.filterDurabilityUsage, 0, max);
				fake = Mathf.Clamp(fake - liquid.filterDurabilityUsage, 0, max);
				left -= liquid.filterVolumeRemoved;
			}
			return Mathf.Max(0, Mathf.Clamp(left, floor, amount));
		}
	}

	// Filters count as usable on containers only while the game handles clicks with an equipped
	// (or selected) item. A drag asks the same questions, and there the game's answer stands.
	internal static class Clicks
	{
		static int depth;

		// The filter and container this mod said yes for, because the game and other mods said no.
		static GameItem claimedFilter;
		static GameItem claimedContainer;

		public static bool Active
		{
			get { return depth > 0; }
		}

		public static void Enter()
		{
			depth++;
		}

		public static void Leave()
		{
			if (depth > 0)
			{
				depth--;
			}
		}

		public static void Claim(GameItem filter, GameItem container)
		{
			claimedFilter = filter;
			claimedContainer = container;
		}

		public static bool Claimed(GameItem filter, GameItem container)
		{
			return filter != null && filter == claimedFilter && container == claimedContainer;
		}

		public static void Reset()
		{
			depth = 0;
			claimedFilter = null;
			claimedContainer = null;
		}
	}

	// The click handler for an equipped item: a click (OnEventPress), the hover tooltip and the
	// green or red highlight under the cursor (OnEventUpdate), and the blue highlights shown when an
	// item is equipped (RefreshHighlights).
	[HarmonyPatch(typeof(ItemSelectHandler), "OnEventPress")]
	internal static class ClickPress
	{
		static void Prefix(out bool __state)
		{
			Clicks.Enter();
			__state = true;
		}

		static void Finalizer(bool __state)
		{
			if (__state)
			{
				Clicks.Leave();
			}
		}
	}

	[HarmonyPatch(typeof(ItemSelectHandler), "OnEventUpdate")]
	internal static class ClickHover
	{
		static void Prefix(out bool __state)
		{
			Clicks.Enter();
			__state = true;
		}

		static void Finalizer(bool __state)
		{
			if (__state)
			{
				Clicks.Leave();
			}
		}
	}

	[HarmonyPatch(typeof(ItemSelectHandler), "RefreshHighlights")]
	internal static class ClickHighlights
	{
		static void Prefix(out bool __state)
		{
			Clicks.Enter();
			__state = true;
		}

		static void Finalizer(bool __state)
		{
			if (__state)
			{
				Clicks.Leave();
			}
		}
	}

	// Use and Equip in a filter's right-click menu (and a double click), as for the portable
	// water purifier.
	[HarmonyPatch(typeof(GameItem), "MaySelectSlotItem")]
	internal static class MaySelect
	{
		[HarmonyPriority(Priority.High)]
		static void Postfix(GameItem __instance, ref bool __result)
		{
			if (!__result && __instance.parentInventory != null && Filter.Usable(__instance))
			{
				__result = true;
			}
		}
	}

	[HarmonyPatch(typeof(GameItem), "CanSelectSlotItem")]
	internal static class CanSelect
	{
		[HarmonyPriority(Priority.High)]
		static void Postfix(GameItem __instance, ref bool __result)
		{
			if (!__result && __instance.parentInventory != null && Filter.Usable(__instance))
			{
				__result = true;
			}
		}
	}

	// An equipped filter may be used on a container with liquid in it (blue highlight), and can be
	// when the filter would take something out (green; red when not). High priority, so that this
	// mod answers before an older mod that filters on drag would.
	[HarmonyPatch(typeof(GameItem), "MayTarget", new Type[] { typeof(GameItem) })]
	internal static class MayClean
	{
		[HarmonyPriority(Priority.High)]
		static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
		{
			if (!__result && Clicks.Active && Filter.MayClean(__instance, targetItem))
			{
				__result = true;
			}
		}
	}

	[HarmonyPatch(typeof(GameItem), "CanTarget", new Type[] { typeof(GameItem) })]
	internal static class CanClean
	{
		[HarmonyPriority(Priority.High)]
		static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
		{
			if (!__result && Clicks.Active && Filter.MayClean(__instance, targetItem) && Filter.WouldRemove(__instance, targetItem))
			{
				__result = true;
				Clicks.Claim(__instance, targetItem);
			}
		}
	}

	// The click itself. The game asks MayTarget and CanTarget right before it, so a pair this mod
	// said yes for is cleaned here, and the game's own use (which has nothing to do for a filter
	// on a container) is skipped.
	[HarmonyPatch(typeof(GameItem), "Target", new Type[] { typeof(GameItem) })]
	internal static class Clean
	{
		[HarmonyPriority(Priority.High)]
		static bool Prefix(GameItem __instance, GameItem targetItem)
		{
			if (!Clicks.Active || !Clicks.Claimed(__instance, targetItem))
			{
				return true;
			}
			Clicks.Claim(null, null);
			try
			{
				if (Filter.Clean(__instance, targetItem))
				{
					AudioHelper.UseWaterFilter();
				}
			}
			catch (Exception e)
			{
				Debug.LogError("[EquipFilter] " + e);
			}
			OverlayHandler.current?.UpdateInventoryStateUI();
			return false;
		}
	}
}
