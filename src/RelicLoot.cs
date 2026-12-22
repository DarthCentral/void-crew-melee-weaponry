using Gameplay.Loot;
using HarmonyLib;
using ResourceAssets;
using System;
using System.Collections.Generic;
using VC.Common.CoreData;

namespace VoidMelee
{
    /// <summary>Puts our relics wherever the game has its own, with the same rarity, so that they are found in all the same ways.</summary>
    internal static class RelicLoot
    {
        private static readonly HashSet<string> logged = new HashSet<string>();

        /// <summary>Files one of our relics under relics, like the game's own.</summary>
        internal static void Mark(GUIDUnion guid)
        {
            CarryableContainer items = CarryableContainer.Instance;
            if (items != null && items.TryGetByGuid(guid, out CarryableDef def) && def != null) def.SetPurchaseCategory(PurchasableItemSubCategory.Mods_Relic);
        }

        /// <summary>Everything in the game's own relic list.</summary>
        private static HashSet<GUIDUnion> Listed()
        {
            var found = new HashSet<GUIDUnion>();
            RuntimeAssetTable table = RuntimeAssetTable.Instance;
            if (table != null && table.LootTablesByCategory != null && table.LootTablesByCategory.TryGetValue(ItemDropCategory.Relics, out LootTable list) && list != null)
                foreach (LootTableEntry entry in list.Loot)
                    if (entry != null && entry.ItemRef != null && !Items.IsOurRelic(entry.ItemRef.AssetGuid)) found.Add(entry.ItemRef.AssetGuid);
            return found;
        }

        private static bool IsGameRelic(CraftableItemRef item, HashSet<GUIDUnion> listed)
        {
            if (item == null || Items.IsOurRelic(item.AssetGuid)) return false;
            if (listed.Contains(item.AssetGuid)) return true;
            CarryableContainer items = CarryableContainer.Instance;
            return items != null && items.TryGetByGuid(item.AssetGuid, out CarryableDef def) && def != null && def.Category == PurchasableItemSubCategory.Mods_Relic;
        }

        private static CraftableItemRef Ours(int index) => new CraftableItemRef { AssetGuid = Items.RelicGuid(index), IsRuntime = true };

        private static void LogOnce(string text) { if (logged.Add(text)) Plugin.Log.LogInfo(text); }

        /// <summary>The game copies a loot table and then calls this on the copy, for every wreck, chest, station, enemy and wave.</summary>
        [HarmonyPatch(typeof(LootTable), "ApplyLimiters")]
        internal static class InTables
        {
            private static bool failed;

            private static void Postfix(LootTable __instance)
            {
                try { Add(__instance); }
                catch (Exception e)
                {
                    if (!failed) Plugin.Log.LogError("Could not add relics to a loot table: " + e);
                    failed = true;
                }
            }

            private static void Add(LootTable table)
            {
                if (!Items.Loaded || table == null || table.Loot == null) return;
                HashSet<GUIDUnion> listed = Listed();
                var theirs = new List<LootTableEntry>();
                var kinds = new HashSet<GUIDUnion>();
                foreach (LootTableEntry entry in table.Loot)
                {
                    if (entry == null || entry.ItemRef == null) continue;
                    if (Items.IsOurRelic(entry.ItemRef.AssetGuid)) return;
                    if (!IsGameRelic(entry.ItemRef, listed)) continue;
                    theirs.Add(entry);
                    kinds.Add(entry.ItemRef.AssetGuid);
                }
                if (theirs.Count == 0) return;

                // The same for everyone in the lobby, different in every sector
                GameSessionSector sector = GameSessionManager.ActiveSector;
                Gameplay.Quests.Quest quest = GameSessionManager.ActiveSession?.ActiveQuest;
                var random = new System.Random(unchecked((quest != null ? quest.Seed : 0) * 31 + (sector != null ? sector.Id : 0)));

                // Never more of ours than the game has here, so that a list with few relics does not become all relics
                int count = Math.Min(Items.RelicCount, kinds.Count), first = random.Next(Items.RelicCount), like = random.Next(theirs.Count);
                for (int i = 0; i < count; i++)
                {
                    LootTableEntry copy = theirs[(like + i) % theirs.Count];
                    table.Loot.Add(new LootTableEntry
                    {
                        ItemRef = Ours((first + i) % Items.RelicCount),
                        Amount = copy.Amount,
                        LootRarity = copy.LootRarity,
                        PossibleSpawnLocationTypes = copy.PossibleSpawnLocationTypes
                    });
                }
                LogOnce($"Loot table {table.name.Replace("(Clone)", "")} has {kinds.Count} relics of the game. Added {count} of ours.");
            }
        }

        /// <summary>When a mission reward is one of the game's relics, it can be one of ours instead. Missions give relics as often as before.</summary>
        [HarmonyPatch(typeof(DropBucket), "GetDrop")]
        internal static class AsReward
        {
            private static bool failed;

            private static void Postfix(System.Random __0, ref ValueTuple<CraftableItemRef, int> __result)
            {
                try
                {
                    if (!Items.Loaded || __0 == null) return;
                    HashSet<GUIDUnion> listed = Listed();
                    if (!IsGameRelic(__result.Item1, listed)) return;
                    int ours = Items.RelicCount, pick = __0.Next(ours + Math.Max(ours, listed.Count));
                    if (pick >= ours) return;
                    __result = new ValueTuple<CraftableItemRef, int>(Ours(pick), __result.Item2);
                    Plugin.Log.LogInfo($"A mission reward is {Relics.Name((Relic)pick)}.");
                }
                catch (Exception e)
                {
                    if (!failed) Plugin.Log.LogError("Could not make a relic a mission reward: " + e);
                    failed = true;
                }
            }
        }
    }
}