# Void Melee

Melee weapons for Void Crew: the **Voidclaw**, the **Thunderbringer**, the **Siege Hammer** and the **Lifeweaver**, with suit upgrades and relics. **Early test version.** Everyone in the lobby needs the mod.

## Getting things
Every weapon can be built at the fabricator from the start of a run: 25 scrap for a Mk 1, 35 for a Mk 2, 55 for a Mk 3. You can also find weapons as mission rewards, in wrecks, or dropped by enemies (a 4% chance from each enemy that can drop loot). Suit upgrades are mission rewards or in wrecks, and finding one unlocks it for 20 scrap. Relics drop where other relics do.

## Using weapons
Every ship starts with one of each weapon, all Mk III, in its storage shelf (the host can turn this off with `Mk3WeaponsInShelf`). Pick a weapon up to equip it. **G** puts it away again while your hands are empty. **F** (or middle click) uses the Mk 3 special, unless you look at something F works on, like a door. You can still use your hands: the weapon is tucked away while you carry, press or repair something, and comes back when you are done. With something in your hands, **G** lets go of it, also in space. You wear the weapon on your left hand everywhere, but it only works out in space. It is out of sight while you use a terminal, the helm or a gun.

### Marks
The numbers further down are for a Mk 1, except for what only a Mk 3 can do. Every mark is better at everything:

| | Mk 1 | Mk 2 | Mk 3 |
|---|---|---|---|
| Range of every attack | | +20% | +40% |
| Attack speed | | +15% | +30% |
| Cooldowns | | -15% | -30% |
| Voidclaw warp | 1.5 km, 12 s | 1.8 km, 10.2 s | 2.1 km, 8.4 s |
| Voidclaw damage per second | 40 | 65 | 100 |
| Thunderbringer surge | 1.5 km | 1.8 km | 2.1 km |
| Thunderbringer Impale cooldown | 25 s | 21.3 s | 17.5 s |
| Thunderbringer slash damage | 70 | 105 | 150 |
| Siege Hammer lunge | 550 m | 660 m | 770 m |
| Siege Hammer time between punches | 1.8 s | 1.6 s | 1.4 s |
| Siege Hammer punch damage | 250 | 400 | 600 |
| Siege Hammer shells | 12 | 14 | 16 |
| Lifeweaver repair pulse | 15% of a fault | 19% | 23% |
| Lifeweaver mend | 6% of the hull | 9% | 12% |
| Lifeweaver shield recharge near the ship | 2% a second | 2.5% | 3% |

### Voidclaw
| Control | Action |
|---|---|
| Right click | Warp onto the enemy nearest your crosshair, up to 1.5 km away (12 second cooldown). Click again to let go. |
| Automatic | While latched you drain its shields and tear into the hull. The drained shield is added to your damage, which climbs the longer you hold on. |
| Left click | Slash |
| F or middle click (Mk 3, latched) | Singularity: slowly grows and pulls in friend and foe, then collapses. It barely hurts your ship (90 second cooldown). |

When a latched enemy dies it explodes, hurting everything nearby except you, and you get health and oxygen back.

### Thunderbringer
Half energy, half kinetic.

| Control | Action |
|---|---|
| Left click | Slash. Each hit has a 35% chance to chain lightning to up to 4 more enemies, each within 300 m of the last. |
| Right click | Impale: heavy damage. Aim at an enemy further away, up to 1.5 km, and you charge for a moment, then surge to it as a bolt of lightning and impale it. Up close, with the enemy in or near your crosshair, you just impale. For 30 seconds the ship cannot move or shoot and takes 50% more damage from everything. With a Mk 3 it also discharges every 3 seconds, for 2.5 times the damage of a slash to itself and half that to up to 3 enemies near it (25 second cooldown). |
| F or middle click (Mk 3) | Storm: red lightning strikes every enemy within 4 km and wipes out swarms (40 second cooldown) |

### Siege Hammer
| Control | Action |
|---|---|
| Left click | Punch: huge, slow hits with a cone-shaped shockwave, 100 m long, that hurts enemies in front of you and pushes them away |
| Hold left click | Charged punch: loads a shell about every half second, up to 4. Let go to hit. With 4 shells it does 9 times the damage, and its cone reaches 4 times as far (400 m) and carries twice as much of that damage. |
| Right click | Lunge where you look. Hurts what you hit and everything behind you. Uses 1 shell. |
| F or middle click (Mk 3) | Discharge: fires every shell at once for 1,500 damage each, 24,000 with all 16. Shatters the target, which cannot move and takes 50% more damage from everything, and sends a wide cone of shrapnel past it, over 1.3 km long. |
| Use any ammo crate (heavy caliber, Mk 1 to 3, missiles...), or R while carrying one | Reload. While the hammer is not full, this loads it instead of picking the crate up |

### Lifeweaver
A support weapon that repairs your ship and never attacks. It is the only one that also works inside the ship. It works alongside the welder: its pulse only fixes minor breaches (major ones still need a plate and the welder), and its mend only restores the hull damage that welding breaches cannot give back.

| Control | Action |
|---|---|
| Left click (hold to repeat) | A repair pulse every 2.5 seconds. It slowly fixes defects and minor hull breaches within 35 m: about 7 pulses each at Mk I, 6 at Mk II and 5 at Mk III. |
| Automatic | It charges by itself while equipped: full in 30 seconds at Mk I, about 26 at Mk II and 21 at Mk III. |
| Right click, fully charged | Look at your ship, up to 1.5 km away, and pour a stream of light into it. It mends 6% of the hull over 4 seconds (15 second cooldown). |
| Automatic | While you are out in space within 500 m of your ship, its shields recharge 2% faster every second. |
| F or middle click (Mk 3) | Bulwark: refills every shield of your ship and fixes all hull damage, closing every breach, at once (90 second cooldown). |

## Suit upgrades
Hold one and press **1** to install it. Up to three of each, for the rest of the run.

- **Reinforced Suit:** +25% health
- **Deep Void Tank:** +40% jetpack oxygen
- **Overtuned Thrusters:** more thrust, shorter dash cooldown
- **Weapon Servo:** +15% damage with these weapons

## Relics
Put them in the relic shrine.

| Relic | Gives | Costs |
|---|---|---|
| Void Pact | Voidclaw damage +60% | Its kills restore nothing. Ship shields -15%. |
| Blood Price | All melee damage +75% | Every attack costs 3 health. Ship weapon damage -5%. |
| Storm Conduit | Thunderbringer damage +40% | Impale recharges 50% slower. Jump charge speed -10%. |
| Overpacked Shells | Siege Hammer damage +60% | Half as many shells. Engine power -10%. |
| Event Horizon | Singularities 50% larger | They hurt your ship four times as much. Shield recharge speed -10%. |
| Phase Anchor | Voidclaw warps recharge twice as fast | Voidclaw damage -20%. Jump charge speed -10%. |
| Leech Heart | Voidclaw kills restore twice as much, and you heal while latched on | Warp range -30%. Shield recharge speed -10%. |
| Forked Lightning | Thunderbringer slashes chain twice as often, to 2 more enemies | Thunderbringer damage -15%. Engine power -10%. |
| Grounding Rod | Impaled ships discharge with any mark, every 1.8 seconds | They are shut down for 20 seconds instead of 30. Ship shields -10%. |
| Breaching Charge | Siege Hammer lunges use no shells and go 50% further | It holds 4 fewer shells. Ship weapon damage -5%. |
| Shatterpoint | Impaled and shattered ships take another 50% damage from everything | All melee damage -10%. Ship shields -15%. |

Damage, costs, cooldowns and keys can be changed in the config file.
