using CG.Game;
using CG.Game.Player;
using CG.Ship.Hull;
using Gameplay.Utilities;
using Opsive.UltimateCharacterController.Traits;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoidMelee
{
    /// <summary>Suit upgrades for one person. They last for the run, also after you are cloned again.</summary>
    internal static class Implants
    {
        internal const int Most = 3;

        private class Origin : IModifierSource { }

        private static readonly int[] counts = new int[4];
        private static LocalPlayer applied;

        internal static string Name(Implant i) =>
            i == Implant.Health ? "Reinforced Suit" : i == Implant.Oxygen ? "Deep Void Tank" : i == Implant.Thrusters ? "Overtuned Thrusters" : "Weapon Servo";

        internal static string Text(Implant i) =>
            i == Implant.Health ? "+25% health." : i == Implant.Oxygen ? "+40% jetpack oxygen."
            : i == Implant.Thrusters ? "+20% jetpack thrust and dash thrust, 20% shorter dash cooldown." : "+15% damage with Void Melee weapons.";

        internal static int Count(Implant i) => counts[(int)i];

        internal static void Reset()
        {
            Array.Clear(counts, 0, counts.Length);
            applied = null;
        }

        internal static void Add(LocalPlayer player, Implant implant)
        {
            counts[(int)implant]++;
            Apply(player, implant);
        }

        internal static void Tick(LocalPlayer player)
        {
            if (player == applied || player == null) return;
            // A new body needs everything again
            applied = player;
            for (int i = 0; i < counts.Length; i++)
                for (int n = 0; n < counts[i]; n++) Apply(player, (Implant)i);
        }

        private static void Apply(LocalPlayer player, Implant implant)
        {
            void Change(StatType stat, float amount)
            {
                var source = new Origin();
                try { player.Stats.ApplyModifier(new StatMod(new FloatModifier(amount, ModifierType.AdditiveMultiplier, source), stat.Id)); }
                catch (Exception e) { Plugin.Log.LogError($"Could not change {stat.Name}: {e}"); }
            }
            switch (implant)
            {
                case Implant.Health:
                    Change(StatType.MaxHitPoints, 0.25f);
                    break;
                case Implant.Oxygen:
                    Change(StatType.JetpackOxygenCapacity, 0.40f);
                    break;
                case Implant.Thrusters:
                    Change(StatType.JetpackThrust, 0.20f);
                    Change(StatType.JetpackDashThrust, 0.20f);
                    Change(StatType.JetpackDashCooldown, -0.20f);
                    break;
            }
        }

        /// <summary>Gives back health, and a share of every oxygen supply you have.</summary>
        internal static void Restore(LocalPlayer player, float health, float oxygenShare)
        {
            player.Heal(health, player);
            foreach (AttributeManager manager in player.GetComponentsInChildren<AttributeManager>())
                foreach (Opsive.UltimateCharacterController.Traits.Attribute a in manager.Attributes)
                    if (a != null && a.Name != null && a.Name.IndexOf("oxygen", StringComparison.OrdinalIgnoreCase) >= 0)
                        a.Value = Mathf.Min(a.MaxValue, a.Value + a.MaxValue * oxygenShare);
        }
    }

    /// <summary>Relics work while they sit in the ship's relic shrine. Each one is a trade.</summary>
    internal static class Relics
    {
        private static readonly bool[] active = new bool[Enum.GetValues(typeof(Relic)).Length];
        private static float nextCheck;

        internal static string Name(Relic r) =>
            r == Relic.VoidPact ? "Void Pact" : r == Relic.BloodPrice ? "Blood Price" : r == Relic.StormConduit ? "Storm Conduit" : r == Relic.OverpackedShells ? "Overpacked Shells" : r == Relic.EventHorizon ? "Event Horizon"
            : r == Relic.PhaseAnchor ? "Phase Anchor" : r == Relic.LeechHeart ? "Leech Heart" : r == Relic.ForkedLightning ? "Forked Lightning" : r == Relic.GroundingRod ? "Grounding Rod"
            : r == Relic.BreachingCharge ? "Breaching Charge" : "Shatterpoint";

        internal static string Text(Relic r) =>
            r == Relic.VoidPact ? "Voidclaw damage +60%.\nIts kills no longer restore health or oxygen.\nShip shields -15%."
            : r == Relic.BloodPrice ? "Damage of all Void Melee weapons +75%.\nEvery attack costs 3 health.\nShip weapon damage -5%."
            : r == Relic.StormConduit ? "Thunderbringer damage +40%.\nImpale takes 50% longer to recharge.\nJump charge speed -10%."
            : r == Relic.OverpackedShells ? "Siege Hammer damage +60%.\nIt holds half as many shells.\nEngine power -10%."
            : r == Relic.EventHorizon ? "Singularities grow 50% larger and reach further.\nThey hurt your ship four times as much.\nShield recharge speed -10%."
            : r == Relic.PhaseAnchor ? "Voidclaw warps recharge twice as fast.\nVoidclaw damage -20%.\nJump charge speed -10%."
            : r == Relic.LeechHeart ? "Voidclaw kills restore twice as much, and you heal while latched on.\nWarp range -30%.\nShield recharge speed -10%."
            : r == Relic.ForkedLightning ? "Thunderbringer slashes chain twice as often, to 2 more enemies.\nThunderbringer damage -15%.\nEngine power -10%."
            : r == Relic.GroundingRod ? "Impaled ships discharge with a Thunderbringer of any mark, and more often.\nThey are shut down for a third less time.\nShip shields -10%."
            : r == Relic.BreachingCharge ? "Siege Hammer lunges use no shells and go 50% further.\nIt holds 2 fewer shells.\nShip weapon damage -5%."
            : "Impaled and shattered ships take another 50% damage from everything.\nDamage of all Void Melee weapons -10%.\nShip shields -15%.";

        /// <summary>What a relic costs the ship, as the game's own kind of stat change.</summary>
        internal static List<StatMod> ShipCost(Relic r)
        {
            StatType stat = r == Relic.VoidPact || r == Relic.GroundingRod || r == Relic.Shatterpoint ? StatType.ShieldMaxHitPoints
                : r == Relic.BloodPrice || r == Relic.BreachingCharge ? StatType.Damage
                : r == Relic.StormConduit || r == Relic.PhaseAnchor ? StatType.JumpChargeSpeed
                : r == Relic.OverpackedShells || r == Relic.ForkedLightning ? StatType.EnginePower : StatType.ShieldRechargeSpeed;
            float amount = r == Relic.VoidPact || r == Relic.Shatterpoint ? -0.15f : stat == StatType.Damage ? -0.05f : -0.10f;
            return new List<StatMod> { new StatMod(new FloatModifier(amount, ModifierType.AdditiveMultiplier), stat.Id) };
        }

        internal static bool Has(Relic relic)
        {
            if (Time.time >= nextCheck || nextCheck > Time.time + 2f)
            {
                nextCheck = Time.time + 1f;
                Array.Clear(active, 0, active.Length);
                var ship = ClientGame.Current != null ? ClientGame.Current.PlayerShip : null;
                if (ship != null)
                    foreach (ModSocket socket in ship.GetComponentsInChildren<ModSocket>(true))
                        if (Items.IsRelic(socket.Payload, out Relic found)) active[(int)found] = true;
            }
            return active[(int)relic];
        }

        internal static float Damage(Kind kind)
        {
            float power = Has(Relic.BloodPrice) ? 1.75f : 1f;
            if (kind == Kind.Voidclaw && Has(Relic.VoidPact)) power *= 1.6f;
            if (kind == Kind.Thunderbringer && Has(Relic.StormConduit)) power *= 1.4f;
            if (kind == Kind.SiegeHammer && Has(Relic.OverpackedShells)) power *= 1.6f;
            if (kind == Kind.Voidclaw && Has(Relic.PhaseAnchor)) power *= 0.8f;
            if (kind == Kind.Thunderbringer && Has(Relic.ForkedLightning)) power *= 0.85f;
            if (Has(Relic.Shatterpoint)) power *= 0.9f;
            return power;
        }

        /// <summary>The cost of attacking with Blood Price. It never kills you by itself.</summary>
        internal static void PayInBlood(LocalPlayer player)
        {
            if (Has(Relic.BloodPrice) && player.HitPoints > 6f) player.ApplyRawDamage(3f, player);
        }
    }
}
