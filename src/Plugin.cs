using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System;
using UnityEngine;
using VoidManager;
using VoidManager.MPModChecks;

namespace VoidMelee
{
    [BepInPlugin(Guid, "Void Melee", Version)]
    [BepInProcess("Void Crew.exe")]
    [BepInDependency("VoidCrewModdingTeam.VoidManager")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "pierregloiselle.VoidMelee";
        public const string Version = "0.6.1"; // Keep in step with package/manifest.json

        internal static ManualLogSource Log;
        internal static readonly ConfigEntry<int>[,] Cost = new ConfigEntry<int>[4, 3];
        internal static ConfigEntry<int> ImplantCost;
        internal static ConfigEntry<float>[] TearDamage, BlastDamage, SlashDamage, PunchDamage, MendHeal;
        internal static ConfigEntry<float> PassiveCharge, PulseInterval, PulseRadius, PulseRepair, MendSeconds, MendRange, MendCooldown, ShieldBoost, ShieldBoostRange, BulwarkCooldown;
        internal static ConfigEntry<float> WarpRange, WarpCooldown, WarpAngle, BlastRadius, KillHealth, KillOxygen;
        internal static ConfigEntry<float> SingularityCooldown, SingularitySeconds, SingularityRadius, SingularityReach, SingularityDamage, SingularityShipDamage, SingularityCrewDamage;
        internal static ConfigEntry<float> SurgeRange, SurgeAngle, SurgeCharge, ImpaleSeconds, ImpaleCooldown, ImpaleBonus, DischargeInterval, DischargeShare, StormDamage, StormRange, StormCooldown;
        internal static ConfigEntry<float> ChainChance, ChainRange, ChainShare;
        internal static ConfigEntry<int> ChainJumps, ChargeShells;
        internal static ConfigEntry<float> DischargeDamage, ChargeSeconds, ChargePower, PunchInterval, ShockwaveLength, ConeAngle, LungeDistance, ShrapnelRange, ShatterSeconds, ShatterBonus;
        internal static ConfigEntry<float> Glow, DropChance, MarkRange, MarkSpeed, MarkCooldown;
        internal static ConfigEntry<bool> BlastHurtsCrew, EquipOnPickup, StartUnlocked, StartWithMk3;
        internal static ConfigEntry<KeyCode> EquipKey, UnequipKey, DropKey, ReloadKey, SpecialKey;

        private int loadAttempts;
        private float nextLoad;

        private ConfigEntry<float>[] PerMark(string section, string name, string text, params float[] values)
        {
            var made = new ConfigEntry<float>[3];
            for (int i = 0; i < 3; i++) made[i] = Config.Bind(section, $"{name}Mk{i + 1}", values[i], text);
            return made;
        }

        private void Awake()
        {
            Log = Logger;
            int[] cost = { 25, 35, 55 }, oldCost = { 15, 20, 35 };
            string[] prefix = { "", "Thunderbringer", "SiegeHammer", "Lifeweaver" }; // The Voidclaw keeps its old names, so old config files still work
            for (int k = 0; k < 4; k++)
                for (int i = 0; i < 3; i++)
                    Cost[k, i] = Config.Bind("Fabricator", $"{prefix[k]}CostMk{i + 1}", cost[i], "Scrap (alloys) needed. Everyone in the lobby should use the same value.");
            StartUnlocked = Config.Bind("Fabricator", "WeaponsUnlockedAtStart", true, "Every weapon can be built from the start of a run. The host decides. When off, you have to find one first.");
            StartWithMk3 = Config.Bind("Fabricator", "Mk3WeaponsInShelf", false, "For testing. The host puts one Voidclaw, Thunderbringer, Siege Hammer and Lifeweaver, all Mk III, in the ship's storage shelf when the ship is loaded. Not when the ship already has them.");
            DropChance = Config.Bind("Loot", "EnemyDropChance", 0.04f, "Chance, from 0 to 1, that an enemy that can drop loot also drops one of these weapons. The host decides.");
            ImplantCost = Config.Bind("Fabricator", "ImplantCost", 20, "Scrap (alloys) needed for a suit upgrade.");

            MarkRange = Config.Bind("Upgrades", "RangePerMark", 0.2f, "Extra range for every mark above the first. 0.2 means 20% for a Mk 2 and 40% for a Mk 3.");
            MarkSpeed = Config.Bind("Upgrades", "AttackSpeedPerMark", 0.15f, "Extra attack speed for every mark above the first.");
            MarkCooldown = Config.Bind("Upgrades", "CooldownPerMark", 0.15f, "How much shorter cooldowns get for every mark above the first.");

            const string claw = "Voidclaw", sword = "Thunderbringer", hammer = "Siege Hammer", weaver = "Lifeweaver";
            TearDamage = PerMark(claw, "TearDamagePerSecond", "Damage per second when you first latch on. It climbs to triple over 20 seconds, and drained shields are added on top.", 40f, 65f, 100f);
            BlastDamage = PerMark(claw, "DeathBlastDamage", "Damage of the void explosion when your target dies.", 40f, 60f, 90f);
            WarpRange = Config.Bind(claw, "WarpRange", 1500f, "Metres.");
            WarpAngle = Config.Bind(claw, "WarpAimAngle", 25f, "How far from your crosshair, in degrees, an enemy can be.");
            WarpCooldown = Config.Bind(claw, "WarpCooldown", 12f, "Seconds.");
            BlastRadius = Config.Bind(claw, "DeathBlastRadius", 60f, "Metres.");
            BlastHurtsCrew = Config.Bind(claw, "DeathBlastHurtsCrew", true, "The explosion hurts everything except you, including your ship and crew mates.");
            KillHealth = Config.Bind(claw, "KillHealth", 35f, "Health you get back when your target dies.");
            KillOxygen = Config.Bind(claw, "KillOxygen", 0.35f, "Share of your oxygen that you get back when your target dies.");
            SingularityCooldown = Config.Bind(claw, "SingularityCooldown", 90f, "Seconds.");
            SingularitySeconds = Config.Bind(claw, "SingularitySeconds", 30f, "How long it grows before it collapses.");
            SingularityRadius = Config.Bind(claw, "SingularityRadius", 70f, "Final size in metres.");
            SingularityReach = Config.Bind(claw, "SingularityReach", 900f, "How far away it pulls at the end, in metres.");
            SingularityDamage = Config.Bind(claw, "SingularityDamagePerSecond", 180f, "For enemies inside it.");
            SingularityShipDamage = Config.Bind(claw, "SingularityShipDamagePerSecond", 4f, "For your own ship inside it.");
            SingularityCrewDamage = Config.Bind(claw, "SingularityCrewDamagePerSecond", 6f, "For people inside it.");

            SlashDamage = PerMark(sword, "SlashDamage", "Half energy, half kinetic. Impale does six times as much.", 70f, 105f, 150f);
            SurgeRange = Config.Bind(sword, "SurgeRange", 1500f, "How far Impale can surge you as lightning towards the enemy you look at, in metres.");
            SurgeAngle = Config.Bind(sword, "SurgeAimAngle", 12f, "How far from your crosshair, in degrees, an enemy can be to surge to it or to be impaled up close.");
            SurgeCharge = Config.Bind(sword, "SurgeChargeSeconds", 0.45f, "How long the sword charges before it surges.");
            ImpaleSeconds = Config.Bind(sword, "ImpaleDisableSeconds", 30f, "How long an impaled ship cannot move or shoot.");
            ImpaleCooldown = Config.Bind(sword, "ImpaleCooldown", 25f, "Seconds.");
            ImpaleBonus = Config.Bind(sword, "ImpaleDamageMultiplier", 1.5f, "Damage that an impaled ship takes from everything. Does not multiply with a shattered ship's: the higher one counts.");
            DischargeInterval = Config.Bind(sword, "ImpaleDischargeInterval", 3f, "Mk 3 only. Seconds between the discharges of an impaled ship.");
            DischargeShare = Config.Bind(sword, "ImpaleDischargeDamage", 2.5f, "Mk 3 only. Damage of each discharge, compared with a slash. Up to three enemies nearby take half as much.");
            ChainChance = Config.Bind(sword, "ChainChance", 0.35f, "Chance, from 0 to 1, that a slash that hits sends lightning on to other enemies.");
            ChainRange = Config.Bind(sword, "ChainRange", 300f, "How far lightning can jump from one enemy to the next, in metres. Also used by the discharges.");
            ChainJumps = Config.Bind(sword, "ChainJumps", 4, "How many more enemies it can hit.");
            ChainShare = Config.Bind(sword, "ChainDamage", 0.6f, "Damage of the first jump, compared with the slash. Every jump after that does a fifth less.");
            StormDamage = Config.Bind(sword, "StormDamage", 500f, "Damage to every enemy in range. Swarms are wiped out.");
            StormRange = Config.Bind(sword, "StormRange", 4000f, "Metres.");
            StormCooldown = Config.Bind(sword, "StormCooldown", 40f, "Seconds.");

            PunchDamage = PerMark(hammer, "PunchDamage", "Kinetic. The shockwave does about a third as much.", 250f, 400f, 600f);
            DischargeDamage = Config.Bind(hammer, "DischargeDamagePerShellMk3", 1500f, "Mk 3 only. Kinetic, for every shell that was loaded. The shrapnel does a bit over half as much.");
            PunchInterval = Config.Bind(hammer, "PunchInterval", 1.8f, "Seconds between punches.");
            ChargeShells = Config.Bind(hammer, "ChargeMaxShells", 4, "The most shells that a charged punch can use.");
            ChargeSeconds = Config.Bind(hammer, "ChargeSecondsPerShell", 0.55f, "How long to hold the button for each shell.");
            ChargePower = Config.Bind(hammer, "ChargeDamagePerShell", 2f, "Extra damage for each shell in a charged punch, in normal punches. 2 means that four shells hit nine times as hard.");
            ShockwaveLength = Config.Bind(hammer, "ShockwaveConeLength", 100f, "How far the shockwave of a punch reaches in front of you, in metres. Every shell of a charged punch adds three quarters of this.");
            ConeAngle = Config.Bind(hammer, "ConeAngle", 40f, "How wide the shockwave and the shrapnel spread, in degrees from the middle to the edge.");
            LungeDistance = Config.Bind(hammer, "LungeDistance", 550f, "Metres.");
            ShrapnelRange = Config.Bind(hammer, "ShrapnelRange", 950f, "Metres.");
            ShatterSeconds = Config.Bind(hammer, "ShatterSeconds", 20f, "How long a shattered ship cannot move and takes extra damage.");
            ShatterBonus = Config.Bind(hammer, "ShatterDamageMultiplier", 1.5f, "Damage that a shattered ship takes from everything.");

            MendHeal = PerMark(weaver, "MendHull", "Share of your ship's hull that one mend restores, from 0 to 1. Only damage that welding breaches cannot fix is mended.", 0.06f, 0.09f, 0.12f);
            PassiveCharge = Config.Bind(weaver, "PassiveChargeSeconds", 30f, "How long it takes to charge fully by itself while equipped, inside the ship too. Higher marks charge faster, like cooldowns.");
            PulseInterval = Config.Bind(weaver, "PulseInterval", 2.5f, "Seconds between repair pulses while you hold left click. Higher marks pulse faster.");
            PulseRadius = Config.Bind(weaver, "PulseRadius", 35f, "How far a repair pulse reaches around you, in metres.");
            PulseRepair = Config.Bind(weaver, "PulseRepair", 0.15f, "Share of a defect or minor hull breach that one pulse fixes, from 0 to 1. A Mk 2 fixes a quarter more, a Mk 3 half more.");
            MendSeconds = Config.Bind(weaver, "MendSeconds", 4f, "How long the mend takes to pour into the hull.");
            MendRange = Config.Bind(weaver, "MendRange", 1500f, "How far from your ship you can mend it, in metres.");
            MendCooldown = Config.Bind(weaver, "MendCooldown", 15f, "Seconds between mends, besides the charge.");
            ShieldBoost = Config.Bind(weaver, "ShieldRechargePerSecond", 0.02f, "Share of each shield that it adds every second while you are out in space near your ship. A Mk 2 adds a quarter more, a Mk 3 half more.");
            ShieldBoostRange = Config.Bind(weaver, "ShieldRechargeRange", 500f, "How close to your ship you have to be, in metres.");
            BulwarkCooldown = Config.Bind(weaver, "BulwarkCooldown", 90f, "Mk 3 only. Seconds.");

            Glow = Config.Bind("Look", "GlowStrength", 12f, "Brightness of the glowing parts.");
            EquipKey = Config.Bind("Controls", "Equip", KeyCode.Alpha1, "Equips a weapon that you carry, or installs a suit upgrade that you carry.");
            SpecialKey = Config.Bind("Controls", "Special", KeyCode.F, "The Mk 3 special: Singularity, Storm, Discharge or Bulwark. Middle click works too. Things that F uses, like doors, come first.");
            UnequipKey = Config.Bind("Controls", "Unequip", KeyCode.G, "Also puts your weapon away while your hands are empty. With something in your hands, G lets go of it instead.");
            EquipOnPickup = Config.Bind("Controls", "EquipOnPickup", true, "Equips a weapon as soon as you pick it up.");
            ReloadKey = Config.Bind("Controls", "Reload", KeyCode.R, "Loads the Siege Hammer from the ammo crate that you carry or look at.");
            DropKey = Config.Bind("Controls", "DropInSpace", KeyCode.G, "Lets go of what you carry while your weapon is out.");

            // Config files keep the old defaults. Move those along once, but leave values that someone chose alone.
            ConfigEntry<int> defaults = Config.Bind("Internal", "Defaults", 0, "Used to update old settings. Leave it as it is.");
            if (defaults.Value < 1)
            {
                for (int k = 0; k < 3; k++)
                    for (int i = 0; i < 3; i++)
                        if (Cost[k, i].Value == oldCost[i]) Cost[k, i].Value = cost[i];
                if (WarpCooldown.Value == 30f) WarpCooldown.Value = 12f;
                defaults.Value = 1;
            }
            if (defaults.Value < 2)
            {
                if (LungeDistance.Value == 400f) LungeDistance.Value = 550f;
                defaults.Value = 2;
            }
            if (defaults.Value < 3)
            {
                if (DischargeDamage.Value == 700f) DischargeDamage.Value = 2500f;
                defaults.Value = 3;
            }
            if (defaults.Value < 4)
            {
                if (ShrapnelRange.Value == 500f) ShrapnelRange.Value = 800f;
                defaults.Value = 4;
            }
            if (defaults.Value < 5)
            {
                if (UnequipKey.Value == KeyCode.F) UnequipKey.Value = KeyCode.G;
                defaults.Value = 5;
            }
            if (defaults.Value < 6)
            {
                // The hammer holds twice as many shells, so each one is worth a bit less
                if (DischargeDamage.Value == 2500f) DischargeDamage.Value = 1500f;
                if (ShrapnelRange.Value == 800f) ShrapnelRange.Value = 950f;
                defaults.Value = 6;
            }
            if (defaults.Value < 7)
            {
                if (StormRange.Value == 3000f) StormRange.Value = 4000f;
                if (StormCooldown.Value == 120f) StormCooldown.Value = 40f;
                defaults.Value = 7;
            }
            if (defaults.Value < 8)
            {
                if (PassiveCharge.Value == 90f) PassiveCharge.Value = 30f;
                defaults.Value = 8;
            }
            if (defaults.Value < 9)
            {
                StartWithMk3.Value = false;
                defaults.Value = 9;
            }

            foreach (Type patch in new[] { typeof(Patches.ThrowStart), typeof(Patches.ThrowEnd), typeof(Patches.Interact), typeof(Patches.EvaDistance), typeof(Patches.WeakenedDamage), typeof(RelicLoot.InTables), typeof(RelicLoot.AsReward),
                typeof(Patches.FindItem), typeof(Patches.TryFindItem), typeof(Patches.SpawnItem), typeof(Patches.Tooltip), typeof(Patches.EnemyDrop), typeof(Patches.UsedUpItem) })
            {
                // One at a time, so that one broken by a game update does not stop the others.
                try { Harmony.CreateAndPatchAll(patch, Guid); }
                catch (Exception e) { Log.LogError($"{patch.Name} could not be applied: {e.Message}"); }
            }
            gameObject.AddComponent<Arsenal>();
            gameObject.AddComponent<CrewWeapons>();
            gameObject.AddComponent<Voidclaw.ClawHost>();
            TryLoad();
            Log.LogInfo($"Void Melee {Version} loaded.");
        }

        private void Update()
        {
            if (!Items.Loaded && loadAttempts < 6 && Time.realtimeSinceStartup > nextLoad) TryLoad();
        }

        private void TryLoad()
        {
            loadAttempts++;
            nextLoad = Time.realtimeSinceStartup + 5f;
            try { Items.Load(); }
            catch (Exception e) { Log.LogError($"Could not add the items to the game (try {loadAttempts}): {e}"); }
        }
    }

    /// <summary>What a higher mark improves besides damage. A Mk 1 has the plain values from the config file.</summary>
    internal static class Marks
    {
        private static int Above(int mark) => Mathf.Clamp(mark, 1, 3) - 1;
        internal static float Range(int mark) => Mathf.Max(0.1f, 1f + Plugin.MarkRange.Value * Above(mark));
        internal static float Speed(int mark) => Mathf.Max(0.1f, 1f + Plugin.MarkSpeed.Value * Above(mark));
        internal static float Cooldown(int mark) => Mathf.Max(0.1f, 1f - Plugin.MarkCooldown.Value * Above(mark));
    }

    public class VoidMeleePlugin : VoidPlugin
    {
        public override MultiplayerType MPType => MultiplayerType.All;
        public override string Author => "pierregloiselle";
        public override string Description => "Melee weapons for fighting outside the ship: the Voidclaw, the Thunderbringer, the Siege Hammer and the Lifeweaver, with suit upgrades and relics.";
    }
}
