using CG.Objects;
using Gameplay.Utilities;
using HarmonyLib;
using RuntimeAssets;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VC.Common;
using VC.Common.Carryables;
using VC.Common.CoreData;
using VoidMelee.Model;
using Object = UnityEngine.Object;

namespace VoidMelee
{
    public enum Kind : byte { None, Voidclaw, Thunderbringer, SiegeHammer, Lifeweaver }
    public enum Implant { Health, Oxygen, Thrusters, Servo }
    public enum Relic { VoidPact, BloodPrice, StormConduit, OverpackedShells, EventHorizon, PhaseAnchor, LeechHeart, ForkedLightning, GroundingRod, BreachingCharge, Shatterpoint }

    /// <summary>Adds everything as real items: found as loot, carried by hand and built at the fabricator.</summary>
    internal static class Items
    {
        private class Entry { public string Id; public GUIDUnion Guid; public Func<string, VoidCrewAsset> Make; public bool Added, Repaired; }

        // These must never change, or saved items would be lost.
        private const string Prefix = "7c1f5b0e9a3d4e62b8d1a0c47e5f90";
        private static readonly Entry[,] weapons = new Entry[4, 3];
        private static readonly Entry[] implants = new Entry[4], relics = new Entry[Enum.GetValues(typeof(Relic)).Length];
        private static readonly List<Entry> all = new List<Entry>();

        static Items()
        {
            Entry New(int number, Func<string, VoidCrewAsset> make)
            {
                string id = Prefix + number.ToString("00");
                var entry = new Entry { Id = id, Guid = new GUIDUnion(id), Make = make };
                all.Add(entry);
                return entry;
            }
            for (int k = 0; k < 4; k++)
                for (int m = 0; m < 3; m++)
                {
                    int kind = k + 1, mark = m + 1;
                    // 31 to 51 are taken by suit upgrades and relics, so the Lifeweaver starts at 61
                    weapons[k, m] = New(k < 3 ? k * 10 + mark : 60 + mark, id => Weapon(id, (Kind)kind, mark));
                }
            for (int i = 0; i < implants.Length; i++) { int n = i; implants[i] = New(31 + i, id => MakeImplant(id, (Implant)n)); }
            for (int i = 0; i < relics.Length; i++) { int n = i; relics[i] = New(41 + i, id => MakeRelic(id, (Relic)n)); }
        }

        internal static bool Loaded => all.TrueForAll(e => e.Added);

        internal static GUIDUnion Guid(Kind kind, int mark) => weapons[(int)kind - 1, mark - 1].Guid;
        /// <summary>For enemies. Better marks are rarer.</summary>
        internal static GUIDUnion RandomWeapon(out string name)
        {
            var kind = (Kind)UnityEngine.Random.Range(1, 5);
            float roll = UnityEngine.Random.value;
            int mark = roll < 0.60f ? 1 : roll < 0.90f ? 2 : 3;
            name = kind + "Mk" + mark;
            return Guid(kind, mark);
        }

        internal static GUIDUnion Guid(Implant implant) => implants[(int)implant].Guid;

        internal static int RelicCount => relics.Length;
        internal static GUIDUnion RelicGuid(int index) => relics[index].Guid;
        internal static bool IsOurRelic(GUIDUnion guid) => Array.Exists(relics, e => e.Guid.Equals(guid));

        internal static bool IsWeapon(CarryableObject item, out Kind kind, out int mark)
        {
            kind = Kind.None;
            mark = 0;
            if (item == null) return false;
            for (int k = 0; k < 4; k++)
                for (int m = 0; m < 3; m++)
                    if (item.ContainerGuid.Equals(weapons[k, m].Guid)) { kind = (Kind)(k + 1); mark = m + 1; return true; }
            return false;
        }

        internal static bool IsImplant(CarryableObject item, out Implant implant)
        {
            int i = Find(item, implants);
            implant = (Implant)Mathf.Max(0, i);
            return i >= 0;
        }

        internal static bool IsRelic(CarryableObject item, out Relic relic)
        {
            int i = Find(item, relics);
            relic = (Relic)Mathf.Max(0, i);
            return i >= 0;
        }

        private static int Find(CarryableObject item, Entry[] list) => item == null ? -1 : Array.FindIndex(list, e => item.ContainerGuid.Equals(e.Guid));
        /// <summary>One at a time, so that one bad item does not stop the others.</summary>
        internal static void Load()
        {
            foreach (Entry entry in all)
            {
                if (entry.Added) continue;
                VoidCrewAsset asset = null;
                try
                {
                    asset = entry.Make(entry.Id);
                    RuntimeAssetsAPI.LoadAsset(asset, entry.Guid);
                    entry.Added = true;
                    if (Array.IndexOf(relics, entry) >= 0) RelicLoot.Mark(entry.Guid);
                    Plugin.Log.LogInfo($"Added {asset.Name}.");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"Could not add item {entry.Id}: {e}");
                    if (asset != null) Object.Destroy(asset.gameObject);
                }
            }
        }

        // ---- Repairing items

        private static bool repairing;

        /// <summary>
        /// The game can delete the original of an item between the hub and a run, but still lists it. Anything that then asks
        /// for it fails, and the Astral Map stops working when such an item is a reward. This makes a new original in its place.
        /// </summary>
        internal static void Repair(GUIDUnion guid)
        {
            if (repairing) return;
            Entry entry = all.Find(e => e.Added && e.Guid.Equals(guid));
            if (entry == null) return;
            var register = AccessTools.Field(typeof(ResourceAssets.RuntimeAssetsRegister), "_assets")?.GetValue(ResourceAssets.RuntimeAssetsRegister.Instance) as Dictionary<GUIDUnion, Object>;
            if (register == null || !register.TryGetValue(guid, out Object asset) || asset != null) return;
            repairing = true;
            VoidCrewAsset source = null;
            try
            {
                source = entry.Make(entry.Id);
                register[guid] = Original(source, guid);
                if (!entry.Repaired) Plugin.Log.LogInfo($"{source.Name} had been deleted by the game and was made again.");
            }
            catch (Exception e)
            {
                if (!entry.Repaired) Plugin.Log.LogError($"Could not make item {entry.Id} again: {e}");
            }
            finally
            {
                entry.Repaired = true;
                if (source != null) Object.Destroy(source.gameObject);
                repairing = false;
            }
        }

        /// <summary>Does what the game does when it adds an item, without listing it a second time.</summary>
        private static GameObject Original(VoidCrewAsset source, GUIDUnion guid)
        {
            var carry = source.GetComponent<CarryableBaseAsset>();
            RuntimeAssetTable table = RuntimeAssetTable.Instance;
            GameObject plain = (carry is CarryableStatModAsset ? table.CarryableModObject : table.CarryableObject).Asset.gameObject;
            plain.SetActive(false);
            CarryableObject made = Object.Instantiate(plain).GetComponent<CarryableObject>();
            Object.DontDestroyOnLoad(made.gameObject);
            made.name = source.name;
            made.ContainerGuid = guid;
            var changes = made.GetComponent<RuntimeAssets.ReferenceAssets.RuntimeCarryable>();
            changes.ApplyChanges(carry);
            Object.Destroy(changes);
            return made.gameObject;
        }

        // ---- Making items

        private static GameObject Root(string name, GameObject model, Vector3 centre, Vector3 size, out BoxCollider box)
        {
            // Kept inactive so that nothing on it starts running until the game makes a copy.
            var root = new GameObject(name);
            root.SetActive(false);
            Object.DontDestroyOnLoad(root);
            model.transform.SetParent(root.transform, false);
            box = root.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            return root;
        }

        private static VoidCrewAsset Describe(GameObject root, string id, string name, string text, Sprite icon)
        {
            var asset = root.AddComponent<VoidCrewAsset>();
            AccessTools.Field(typeof(VoidCrewAsset), "assetGuid")?.SetValue(asset, id);
            asset.Name = name;
            asset.Description = text;
            asset.Icon = icon;
            return asset;
        }

        private static void Craft(GameObject root, int cost)
        {
            root.AddComponent<VC.Common.CraftableItem>().Config = new CraftableItemConfig
            {
                Cost = cost,
                RecycleValue = cost / 2,
                RequiredFabricatorLevel = 0,
                AvailableInGameModes = 0, // Adding it to the game's own list can hide every other blueprint. The host unlocks it instead (ClawHost.Unlock).
                CanBeRecycled = true
            };
        }

        private static void Loot(GameObject root, int weight, SectorDifficulty reward, LootRarities rarity, params ItemDropCategory[] places)
        {
            var loot = root.AddComponent<LootTableItem>();
            loot.SectorCompletionReward = weight == 0 ? new SectorCompletionReward[0] : new[]
            {
                new SectorCompletionReward { Weight = weight, Amount = 1, Chapters = new[] { 0, 1 }, EncounterDifficulty = reward }
            };
            loot.DropTableEntries = Array.ConvertAll(places, where => new DropTableEntry
            {
                Amount = 1, Rarity = rarity, DropCategory = where, LocationType = LootSpawnLocationType.Floating | LootSpawnLocationType.Chest
            });
        }

        private static VoidCrewAsset Weapon(string id, Kind kind, int mark)
        {
            GameObject model = Rigs.Build(kind, mark);
            Vector3 centre = kind == Kind.Voidclaw ? new Vector3(0f, 0f, -0.05f) : kind == Kind.Thunderbringer ? new Vector3(0f, 0f, 0.42f) : kind == Kind.Lifeweaver ? new Vector3(0f, 0f, 0.14f) : new Vector3(0f, 0f, -0.08f);
            Vector3 size = kind == Kind.Voidclaw ? new Vector3(0.24f, 0.22f, 0.66f) : kind == Kind.Thunderbringer ? new Vector3(0.34f, 0.10f, 1.30f) : kind == Kind.Lifeweaver ? new Vector3(0.18f, 0.18f, 0.64f) : new Vector3(0.28f, 0.28f, 0.76f);
            GameObject root = Root(kind + "Mk" + mark, model, centre, size, out BoxCollider box);

            string text =
                kind == Kind.Voidclaw ? "A gauntlet held together by tendrils of void. Killing with it restores health and oxygen.\nRight click: warp onto the enemy nearest your crosshair and dig in.\nLeft click: slash."
                    + (mark == 3 ? "\nF while latched: Singularity." : "")
                : kind == Kind.Thunderbringer ? "A split greatsword with a storm between its halves. Half energy, half kinetic.\nLeft click: slash, which can chain lightning between enemies.\nRight click: impale, which shuts a ship down and weakens it. Aimed at an enemy further away, you charge and surge to it as lightning first."
                    + (mark == 3 ? " It also discharges again and again.\nF: Storm." : "")
                : kind == Kind.Lifeweaver ? "A scepter with a living heart. It mends your ship and never attacks.\nLeft click: a pulse that slowly fixes defects and minor hull breaches around you.\nIt charges by itself. Right click, fully charged and looking at your ship: mend the hull damage that welding cannot fix.\nNear your ship, its shields recharge faster."
                    + (mark == 3 ? "\nF: Bulwark, which refills every shield and fixes all hull damage at once." : "")
                : "An arm-mounted hydraulic ram.\nLeft click: punch. Hold to charge it with up to 4 shells.\nRight click: lunge (1 shell), even in the middle of something else.\n" + (mark == 3 ? "F: discharge every shell for enormous damage.\n" : "") + "Reload at any ammo crate.";
            string name = (kind == Kind.SiegeHammer ? "Siege Hammer" : kind.ToString()) + " Mk " + new string('I', mark);
            VoidCrewAsset asset = Describe(root, id, name, text + (mark == 1 ? "" : $"\nBetter than a Mk I: more damage, {Marks.Range(mark) - 1f:+0%;-0%} range, {Marks.Speed(mark) - 1f:+0%;-0%} attack speed, {Marks.Cooldown(mark) - 1f:+0%;-0%} cooldowns.") + "\nPick up to equip. G puts it away. " + (kind == Kind.Lifeweaver ? "It works inside the ship too." : "It only works out in space."),
                kind == Kind.Voidclaw ? LoadIcon($"voidclaw{mark}.png") : Icons.Draw(Rigs.Parts(kind, mark)));

            var carry = root.AddComponent<CarryableBaseAsset>();
            carry.OverrideCollider = box;
            carry.OverrideRenderer = model.GetComponentInChildren<Renderer>(true);
            Craft(root, Plugin.Cost[(int)kind - 1, mark - 1].Value);

            SectorDifficulty reward = mark == 1 ? SectorDifficulty.All
                : mark == 2 ? SectorDifficulty.Hard | SectorDifficulty.Insane | SectorDifficulty.Boss
                : SectorDifficulty.Insane | SectorDifficulty.Boss;
            if (mark == 1) Loot(root, 3, reward, LootRarities.Rare, ItemDropCategory.Wreck_Generic, ItemDropCategory.Wreck_Ambush, ItemDropCategory.Wreck_METEM);
            else Loot(root, 4 - mark, reward, mark == 2 ? LootRarities.Epic : LootRarities.Legendary, ItemDropCategory.Wreck_METEM);
            return asset;
        }

        private static VoidCrewAsset MakeImplant(string id, Implant implant)
        {
            List<Part> parts = TrinketModel.Implant((int)implant);
            GameObject model = Rigs.Assemble(parts);
            GameObject root = Root("Implant" + implant, model, Vector3.zero, new Vector3(0.22f, 0.22f, 0.30f), out BoxCollider box);
            VoidCrewAsset asset = Describe(root, id, Implants.Name(implant), Implants.Text(implant) + "\nHold it and press 1 to install. Up to 3 of each, for this run.", Icons.Draw(parts));
            var carry = root.AddComponent<CarryableBaseAsset>();
            carry.OverrideCollider = box;
            carry.OverrideRenderer = model.GetComponentInChildren<Renderer>(true);
            Craft(root, Plugin.ImplantCost.Value);
            Loot(root, 3, SectorDifficulty.All, LootRarities.Rare, ItemDropCategory.Wreck_Generic, ItemDropCategory.Wreck_METEM);
            return asset;
        }

        private static VoidCrewAsset MakeRelic(string id, Relic relic)
        {
            List<Part> parts = TrinketModel.Relic((int)relic);
            GameObject model = Rigs.Assemble(parts);
            GameObject root = Root("Relic" + relic, model, Vector3.zero, new Vector3(0.24f, 0.24f, 0.34f), out BoxCollider box);
            VoidCrewAsset asset = Describe(root, id, Relics.Name(relic), Relics.Text(relic), Icons.Draw(parts));
            var carry = root.AddComponent<CarryableStatModAsset>();
            carry.OverrideCollider = box;
            carry.OverrideRenderer = model.GetComponentInChildren<Renderer>(true);
            carry.IsRelic = true;
            // The game's own writer makes the text, so it is always in the form that the game reads.
            carry.StatModsDescription = StatModJsonUtils.ToJson(Relics.ShipCost(relic), true);
            Loot(root, 0, SectorDifficulty.All, LootRarities.Epic); // Nowhere by itself: RelicLoot puts it wherever the game has relics
            return asset;
        }

        private static Sprite LoadIcon(string name)
        {
            using (Stream stream = typeof(Items).Assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return null;
                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length) read += stream.Read(bytes, read, bytes.Length - read);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                texture.LoadImage(bytes);
                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }
    }
}
