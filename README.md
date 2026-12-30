# Spacebuild for s&box

A port of Spacebuild 3 from Garry's Mod, rewritten as an addon for Facepunch's **Sandbox** in s&box.
You build in space: planets have air and gravity, the void between them does not, and your devices make,
store and move resources over networks you link up yourself.

## Status

> **Work in progress.** Tested in single player on s&box 26.12.26.
>
> - **Checked in game:** all 4 maps load, all 218 devices spawn and run, all 7 tools work, and so do the suit in space, pumps and valves,
>   ship doors, damage, leaks, explosions, burning in a star, and saving and loading.
> - **Maps:** terrain, buildings, textures and lighting were reworked, and collision was checked on all 4.
> - **Not tested:** multiplayer, drowning, and long flights with a welded ship.

## Features

- Planets and stars, vacuum and spacesuits
- Resource networks: nodes, links, valves and pumps
- 227 spawn menu devices: generators, storage, network parts and life support (2 are developer-only)
- A pilot seat that flies a ship without thrusters, with flight instruments
- Rift Gates that open a way to each other for players, props and whole ships, also between planets
- Fold Pads for short trips, also to and from a flying ship
- Ship Shields that soak up damage and throw back what flies at the ship
- Repair droids that fly out and fix a damaged ship, for a price
- 8 tools: Resource Link, Smart Link, Auto Link, Gravity Plating, Device Repair, Part Assembler, Ship Doors and Parent
- Ship parts from the Spacebuild Enhancement Pack that snap together, with 70 parts whose doors and hatches work
- 4 maps
- Wiring: every device works with Sandbox's own signals, and with the wires, gates and Expression 2 chips of [S&Wire](https://github.com/d3cr1pt0r/S-Wire) if you have it installed

[PORTING.md](PORTING.md) lists what was ported, what behaves differently from Garry's Mod and what is missing.

## Requirements

- s&box, including the s&box editor
- Facepunch's Sandbox, which this addon extends (`facepunch.sandbox`)

## Install

1. Get the files: `git clone https://github.com/kvviingu/spacebuild-sbox spacebuild`, or download the ZIP from https://github.com/kvviingu/spacebuild-sbox and unpack it.
2. In the s&box editor, choose **Open Project** and pick `spacebuild.sbproj`.
3. Wait for the first compile. Compiled models and textures are not in the repository, so the editor builds them.
4. Press **Play**.

## First thing to try

1. Spawn menu > Entities > **Spacebuild Generators**: a solar panel.
2. **Spacebuild Storage**: an energy storage. **Spacebuild Network**: a Small node 512.
3. Tool gun > **Resource Link**: click the panel, then the node. Click the storage, then the node.
4. Look at the node to see the energy go up.

Press Use on a machine to turn it on. Press it twice for overdrive.

## Folders

| Folder | What's in it |
| --- | --- |
| `Assets/scenes` | The four original maps |
| `Assets/spacebuild/code/core` | Resource networks and air. No engine code |
| `Assets/spacebuild/code/world` | Planets, stars, suits, cables, HUD |
| `Assets/spacebuild/code/entities` | Every device |
| `Assets/spacebuild/code/tools` | Tool gun modes |
| `Assets/spacebuild/entities` | Prefabs and spawn menu entries |
| `Assets/spacebuild/models`, `materials`, `maps`, `sounds` | Art |

## Make your own planet

Add an empty object to any scene and give it an **SbPlanet** component. Add an **SbStar** for sunlight that burns.
A scene without either works like a normal Sandbox map: devices run and nobody suffocates.
**SbRules** on any object holds the server settings: endless air, no noclip in space, reactor meltdowns.

## Reporting bugs

Open an issue using the bug report template. Script errors do not show in the editor's compile status,
so include the console output, especially warnings that mention `csx`.

## Credits and licences

This is a modified version of [Spacebuild 3](https://github.com/spacebuild/spacebuild) for Garry's Mod, made by the
Spacebuild Development Team. The ideas, devices, maps, models and most of the rules are theirs. Thank you!

- [SnakeSVx](https://github.com/SnakeSVx) did most of the work on GitHub, and published the [model sources](https://github.com/spacebuild/asset_source_archive) this port uses.
- On GitHub: [generalwrex](https://github.com/generalwrex), [X-Coder](https://github.com/X-Coder), [CaveeJohnson](https://github.com/CaveeJohnson), [copperwarrior](https://github.com/copperwarrior), [tjohnman](https://github.com/tjohnman), [nirahiel](https://github.com/nirahiel), [thrimbor](https://github.com/thrimbor), [The17thDoctor](https://github.com/The17thDoctor), [DataSchmuck](https://github.com/DataSchmuck), [Dracyr](https://github.com/Dracyr), [NovaAstral](https://github.com/NovaAstral), [ApertureDevelopment](https://github.com/ApertureDevelopment), [natrim](https://github.com/natrim), [SwadicalRag](https://github.com/SwadicalRag), [RevoluPowered](https://github.com/RevoluPowered), [LoRAWN](https://github.com/LoRAWN), [hopkinskong](https://github.com/hopkinskong), [ZombieFriend](https://github.com/ZombieFriend), [DavidRalphsky](https://github.com/DavidRalphsky).
- Many more people worked on it, on code, models, maps and sounds. The team's own list is in [NOTICE](NOTICE).

Did you work on Spacebuild and are missing here? Open an [issue](https://github.com/kvviingu/spacebuild-sbox/issues) and you'll be added.

- Code, maps and sounds: Apache 2.0 ([LICENSE](LICENSE), [NOTICE](NOTICE))
- Models and textures: MIT, from github.com/spacebuild/asset_source_archive ([licenses/](licenses/))
- The Rift devices, Fold Pads and Ship Shields are new in this port, models and shaders included: Apache 2.0
