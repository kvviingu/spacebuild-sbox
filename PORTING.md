# What was ported

## Entities

| Garry's Mod | Here |
| --- | --- |
| `base_sb_planet1`, `base_sb_planet2`, `base_cube_environment` | `SbPlanet` |
| `base_sb_star1`, `base_sb_star2` | `SbStar` |
| `base_sb_environment`, `base_rd3_entity` | `SbField`, `SbPart`, `SbDevice` |
| `base_climate_control`, `base_gravity_control` | `SbClimateRegulator`, `SbGravityRegulator` |
| `base_air_exchanger`, `base_temperature_exchanger` | `SbAirExchanger`, `SbTemperatureExchanger` |
| `base_terraformer` | `SbTerraformer` |
| `generator_energy_*` | `SbFusionReactor`, `SbHydroGenerator`, `SbSolarPanel`, `SbSteamTurbine`, `SbWindGenerator` |
| `generator_gas`, `generator_gas_o2h_water`, `generator_gas_steam` | `SbGasCompressor`, `SbWaterSplitter`, `SbWaterHeater` |
| `generator_liquid_water`, `generator_liquid_water2`, `generator_liquid_hvywater`, `generator_liquid_nitrogen` | `SbWaterPump`, `SbFuelCell`, `SbHeavyWaterElectrolyzer`, `SbNitrogenLiquifier` |
| `generator_ramscoop`, `generator_recycler_*` | `SbRamScoop`, `SbNitrogenRecycler`, `SbLiquidNitrogenRecycler` |
| `storage_*` | `SbEnergyCell`, `SbGasTank`, `SbSteamTank`, `SbLiquidTank`, `SbResourceCache` |
| `resource_node`, `rd_pump` | `SbNode`, `SbPump` |
| `rd_node_valve`, `rd_one_way_valve`, `rd_ent_valve` | `SbNodeValve` (with `OneWay`), `SbEntityValve` |
| `other_*` | `SbSuitDispenser`, `SbLamp`, `SbProbe`, `SbScreen` |
| `nature_plant`, `nature_dev_tree` | `SbPlant`, `SbDevTree` |
| SBEP: `sbep_base_door`, `sbep_base_door_controller` | `SbDoor` |
| SBEP: `gyropod_advanced` | `SbPilotSeat` |

All 215 menu entries are here, plus the two recyclers and the hot nitrogen tank, which the old menu left out.
The dev tree and terraformer only show with developer entities switched on.

## Tools

| Garry's Mod | Here |
| --- | --- |
| Link, Valve Link, Entity Valve Link | Resource Link |
| Smart Link | Smart Link |
| Auto Link | Auto Link |
| Gravity Plating | Gravity Plating |
| Resource Debug | Device Repair (also repairs) |
| The spawner tools | Sandbox's spawn menu |
| SBEP: Part Assembler | Part Assembler |
| SBEP: Door | Ship Doors |
| Parenting tools from other addons | Parent |

Wiremod inputs and outputs became Sandbox signals, with the same names where possible.

## Different on purpose

- Solar panels go by the angle to the sun. The original made nothing when a panel lay flat.
- Storing resources reports what really didn't fit, so gas no longer disappears when a tank fills up.
- Plants use their temperature ranges in the right order.
- The liquid nitrogen recycler needs hot liquid nitrogen. The original gave liquid nitrogen for free.
- Auto Link stays inside the node's range. The original went twice as far.
- Pasted dupes start with empty tanks. Saves keep them full.
- A build ignores gravity from its own plating and regulators, so ships don't fall. Players on board still feel it.

## Stand-ins

Some devices used Valve's own Half-Life 2 props, which can't be shipped. These use Spacebuild models instead:
both air exchangers, both temperature exchangers, climate and gravity regulators, probe, suit dispenser,
heavy water electrolyzer, the small ram scoops, lamp, spotlight and air hydroponics.
Half-Life 2 map textures and sounds were replaced too, so the maps keep their layout, but the surfaces, terrain detail
and lighting are new. Two sliding doors on `sb_binarysystem` are now open doorways.

## Not ported

- The marine player models.
- The terraformer does nothing, same as the original.
- Nothing makes hot liquid nitrogen, same as the original.

## Licences

Code, maps and sounds: Apache 2.0, the Spacebuild Development Team (`LICENSE`, `NOTICE`). This is a modified version.
Models and textures: MIT, from github.com/spacebuild/asset_source_archive (`licenses/`).

## Screens, linking and damage

- Small, medium and large nodes draw the original's panel on top: network number, owner, name, range, joined networks and resources. The Life Support Screen draws its own version, with this network first and other networks in brackets. Both show within 512 units. Tiny nodes and pipes only have the look-at text, same as before.
- Devices link to a resource node, not to each other. With Smart Link, left-click each device, then click the node. Right-click finishes on the nearest node in reach.
- Weapons, explosions and hard crashes damage devices. Looking at a damaged one shows its health, and Device Repair fixes it over a few seconds.

## Damage stages

New in this port. Devices are worn below 75% health, damaged below 50% and critical below 25%. Damaged ones smoke, critical ones spark and sound an alarm while running.

| Device | Worn | Damaged | Critical |
|---|---|---|---|
| Tanks | | Slow leak | Fast leak, oxygen and hydrogen can catch fire |
| Batteries | Hold 10% less | Discharge now and then | Discharge often and shock players nearby |
| Solar, wind, hydro, ram scoop | 85% output | 50% | 20%, with cut-outs |
| Machines | Use 15% more energy | 60% output | 30% output, random shutdowns |
| Fusion reactor | Uses 25% more coolant | 70% output, leaks heavy water | 50% output, overheats until repaired or switched off |
| Climate and gravity regulators, exchangers | | 30% smaller reach | Half the reach, drops out now and then |
| Nodes | | 25% less range | Links go down until it's repaired |
| Valves, pumps | | Pumps send 25% less | Valves stick shut, pumps send 60% less and skip |
| Lamps, suit dispensers | | Lamps are dimmer | Lamps flicker, dispensers refuse |

A cable that a damaged node can't hold goes dark and comes back after the repair. It only snaps past the node's full range.

`SbRules` in each map has `DamageStages` (off is how Spacebuild 3 did it) and `DamageSeverity` (0 to 2).

## Repair droids

New in this port. The Repair Droid Bay sends out 1 to 3 droids to repair damaged devices within 2000 units, on its network or attached to the same ship. Fires and critical devices go first. Plants are left alone.

- It makes repair parts, one a second, each from 400 energy, 10 carbon dioxide and 10 hydrogen. It holds 60 and keeps 1000 energy free for everything else.
- Each droid uses 20 energy a second waiting and 100 more flying. Repairing takes 100 a second plus 10 energy and 0.05 parts per point of health.
- Without parts or energy they fly home. The bay switches off when it can't even keep them waiting.
- A burning or critical device can destroy a droid. A new one takes 20 parts and 2000 energy.
- Droids fly around walls. If they find no way in for 15 seconds, they go straight through.
- Signals: On in, and On, Droids Out, Repair Parts and Damaged Devices out.

## Planets

New in this port. Planets have haze and clouds you can fly through, drawn by `shaders/atmosphere.shader`. The colour comes from the planet's gases: blue for nitrogen and oxygen, orange for carbon dioxide, violet for hydrogen. A thicker `Atmosphere` gives thicker haze.

`SbPlanet` has these settings for it:

- `ShowAir` turns it on, `Clouds` is how cloudy it is.
- `SkyCover` is how much the sky hides other planets and the stars while you're on the planet. It fades out as you fly into space.
- `GroundHeight` is how high the ground is above the planet's centre.
- `GlobeRadius` is for planets that are balls, so the air wraps around them. `IsWaterGlobe` is for balls of water, like Encartica.

Ponds use s&box's `WaterBody`, and planets with ground have a reflection probe. Extra cameras sometimes get no depth from the engine, and hills look too hazy in those.

## Ship doors and the Part Assembler

From the Spacebuild Enhancement Pack (SBEP). Credits are in `licenses/SBEP.md`.

- 70 ship parts have working doors and hatches, 179 in all. They're in the spawn menu under SBEP Doors and SBEP Lifts. The same parts from the prop lists stay plain props until you left-click them with Ship Doors.
- Press Use on the part to open or close its doors. Doors open and close at the original speed, and turn solid or passable at the original moment.
- Ship Doors: left-click adds doors, or locks and unlocks them. Right-click changes the door model where there's a choice. Reload removes the doors.
- Signals: Open, Lock and Open Door 1 to 6 in, Open and Locked out. Open is 0.5 when only some doors are open.
- Part Assembler: left-click a marker on one part, then a matching marker on another. The first part moves over with everything attached to it, and gets welded. Settings turn off welding, collision between the two, and freezing.
- The original's list has three more frames, the double-width large lifts. Their models don't exist, so they're left out.
- Some special parts, such as lift shafts and engines, have a different outline from the hull they join. They touch, but their edges don't line up.
- SBEP's moving lifts and docking clamps aren't ported. Lift shafts are parts with working doors only.

## Parenting ships

The Parent tool makes the parts of a ship into one physics object. It doesn't bend, and it takes much less physics work than many welds.

- Left-click parents a part and everything welded to it, or the parts you picked with right-click. Reload unparents the ship, and the old welds come back. Undo takes off what that click added.
- Parts keep their collision, devices, cables and doors. You can still remove, link or repair them one by one, and add more later.
- Thrusters, hoverballs, wheels and balloons need a body of their own, so they stay welded to the ship instead.
- If one of the parts is frozen, the whole ship is.
- Duplicates and saves keep a ship parented.
- Bullets and blasts hurt the parts they reach, like on a welded ship.
- In a star, only the parts that are inside it burn.

## Wiring and Expression 2

Every device can be wired with Sandbox's own signals. For the old Wiremod way of building, install the separate addon
[S&Wire](https://github.com/d3cr1pt0r/S-Wire) (Steam Workshop item 3857630523). It isn't part of Spacebuild and isn't needed to play.

- With S&Wire installed, every device and ship door is a wire device: its Wiring Tool, gates, screens and Expression 2 chips connect right to it.
- Ports are named like the signals, without spaces, such as `On`, `Overdrive` and `Multiplier`. Devices also have `Health` and `MaxHealth`.
- Resource nodes have the amount and the room of every resource in their network, such as `Energy` and `MaxEnergy`. That replaces the resource functions Spacebuild added to Expression 2.
- An input goes to 0 when its wire is removed.
- Old Expression 2 code has to be rewritten, because S&Wire's chips use a language based on C#. This one keeps an oxygen compressor going from 25% to 75%:

```csharp
[Input] float Oxygen;
[Input] float MaxOxygen;
[Output] float On;

void OnTick()
{
    if (Oxygen < MaxOxygen * 0.25) On = 1;
    if (Oxygen > MaxOxygen * 0.75) On = 0;
}
```

For scripts: send a device's outputs with `Send( nameof( MyOutput ), MyOutput, value )` and add its inputs to `ReceiveSignal`. The ports come from the signals by themselves.
Without S&Wire the developer log has a few lines about `SbWire` missing its types. They're harmless.

## Pilot Seat

Flies the ship it's on, parented or welded, without thrusters. It works like SBEP's advanced gyropod with a seat linked to it. It's in the spawn menu under Spacebuild Life Support.

- Link it to a node with a battery. It switches on when you sit down, and gives you air from the network.
- W and S fly forward and back, A and D sideways, Space and Ctrl up and down. Let go and the ship stops and holds its place, also against gravity.
- The ship turns towards where you look. Hold Alt to look around. With Mouse Steering off, A and D turn the ship.
- Shift with A or D rolls, Shift with W or S pitches. Reload switches Level, which keeps the ship upright.
- The display shows speed, energy, height or the distance to the nearest planet, heading and an artificial horizon. The ring is where the nose points.
- It uses 10 energy a second, plus up to about 1.5 for every 100 of the ship's mass when it pushes, turns or holds the ship up.
- When you get up on the ground it switches off. In the air the ship slows down and holds its place while there's energy.
- Only one seat flies a ship at a time. A damaged one pushes and turns less.
- Signals: On, Level, Forward, Right, Up, Roll Right, Pitch Down and Turn Right in, from -1 to 1. On, Pilot, Speed and Ship Mass out.
- Settings: top speed, 200 km/h unless you change it, turn speed and mouse steering.
- The gyropod's aim mode, freeze input and wireless version aren't ported.

## Rift Gates

New in this port, with their own design, models and shader. They're in the spawn menu under Spacebuild Rift.

- A Rift Gate opens a way to any other Rift Gate on the map. Players, props and ships go through in both directions, and keep their speed. What goes in at the front comes out at the front.
- The small gate is for players and props. The Large Rift Gate is six times the size, for ships, parented or welded. A ship goes as a whole when its middle passes the light. Something too big for the gate on the other side isn't let through.
- Frozen things don't travel, and neither does anything attached to them.
- Opening takes 4 seconds and costs 400 energy plus 0.04 for every unit of distance. Keeping it open costs 20 a second. A large gate costs four times as much. The gate that opens the way pays, and it closes when its network runs out.
- It closes by itself after 45 seconds, or what you set. Use on either gate closes it too.
- Gates name themselves after the planet they're on. You can change the name, or lock a gate so others can't find it.
- The Rift Console works the nearest gate within 2500 units. Look at a line and press Use to open the way there, or on the top lines to close it.
- The Rift Condenser holds 40,000 energy. The Void Tap makes 150 energy a second in space, and less the more air there is.
- A worn gate costs 15% more, a damaged one 40% and a critical one 80%, and that one can also drop out.
- Signals: Open and Destination in, where Destination is the number in the console's list and 0 is the last gate used. Open, Charging, Incoming and Travelers out.

## Fold Pads

New in this port. They're in the spawn menu under Spacebuild Rift.

- A Fold Pad swaps what stands on it with what stands on another pad within 10,000 units. Pick the pad on its screen, or press Use on the pad itself for the last one.
- Players and props go if all of them is between the leaves. Something wider, frozen, or attached to something outside stays.
- A pad can be part of a flying ship. What arrives moves along with it.
- A swap costs 40 energy plus 0.02 for every unit of distance. The pad you use pays.
- Signals: Fold and Destination in, Folding and Occupied out.

## Ship Shields

New in this port. Weld or parent a Ship Shield to a ship and link it to energy. The shell fits itself around everything attached.

- It takes damage that comes from outside for every player, device and prop inside. Damage from inside, falling and a lack of air go through.
- It throws back props that fly in faster than 300 units a second, and rockets burst on it. Slower things and players go through. Bullets that hurt nothing aren't stopped, because the shell isn't solid.
- It holds 1000 damage and gets 25 back a second for 50 energy, but not in the 3 seconds after a hit. A blast counts once, however many devices it reaches. When it breaks it's gone for 12 seconds.
- Keeping it up costs 10 energy a second, and more for a bigger ship.
- A worn shield holds 10% less, a damaged one 40% and a critical one 70%, and that one also flickers.
- Signals: On in. Up, Strength (in percent) and Hit (damage in the last second) out.

## Sounds

The machine, reactor and regulator loops, the leak and the pump beeps are the original addon's files. Click, warning, snap, spark and fire use sounds that come with s&box. Ship doors use s&box sounds and the addon's pump sound, because SBEP's were Valve's.
