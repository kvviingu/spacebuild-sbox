# Spacebuild for s&box

A port of Spacebuild 3 from Garry's Mod, rewritten as an addon for Facepunch's **Sandbox** in s&box.
You build in space: planets have air and gravity, the void between them does not, and your devices make,
store and move resources over networks you link up yourself.

## Status

> **Work in progress.** Tested in single player on s&box 26.12.26.
>
> - **Checked in game:** all 4 maps load, all 218 devices spawn and run, all 5 tools work, and so do the suit in space, pumps and valves,
>   damage, leaks, explosions, burning in a star, and saving and loading.
> - **Maps:** terrain, buildings, textures and lighting were reworked, and collision was checked on all 4.
> - **Not tested:** multiplayer, drowning, and long flights with a welded ship.

## Features

- Planets and stars, vacuum and spacesuits
- Resource networks: nodes, links, valves and pumps
- 218 spawn menu devices: generators, storage, network parts and life support (2 are developer-only)
- 5 tools: Resource Link, Smart Link, Auto Link, Gravity Plating and Device Repair
- 4 maps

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

Spacebuild was made by the Spacebuild Development Team; contributors are listed in [NOTICE](NOTICE).
This is a modified version.

- Code, maps and sounds: Apache 2.0 ([LICENSE](LICENSE), [NOTICE](NOTICE))
- Models and textures: MIT, from github.com/spacebuild/asset_source_archive ([licenses/](licenses/))
