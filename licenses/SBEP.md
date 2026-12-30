# Spacebuild Enhancement Pack (SBEP)

The models and textures under `Assets/spacebuild/models/sbep` and `Assets/spacebuild/materials/sbep`, and the spawn lists under `Assets/spacebuild/spawnlists/sbep`, come from the Spacebuild Enhancement Pack for Garry's Mod.

> Spacebuild Enhancement Pack
> Copyright (C) 2012-2014 Spacebuild Development Team

**The original idea for the pack was Cheeseman55's** (written "Cheesman52" in the pack's own NOTICE). DarthPJB started it as the Space-build Model Pack.

## Sources

| Source | Version used | Licence |
| --- | --- | --- |
| [spacebuild/asset_source_archive](https://github.com/spacebuild/asset_source_archive) (meshes, collision meshes, textures, door animations) | `1310e9c` | MIT, Copyright (c) 2023 spacebuild ([text](asset_source_archive-MIT.txt)) |
| [spacebuild/sbep](https://github.com/spacebuild/sbep) (material settings, categories, skin names, and the code and tables listed under Code) | `4708468` | Apache License 2.0 ([text](../LICENSE)) |

SBEP moved from the GPL to the Apache License 2.0 in 2014. The authors' answers are recorded in [thrimbor/sbep issue 1](https://github.com/thrimbor/sbep/issues/1).

## Code

These were rewritten in C# from the Lua in spacebuild/sbep, which is under the Apache License 2.0. The files here are modified versions.

| Here | From |
| --- | --- |
| `code/entities/SbDoor.csx`: door types, timing, and where the doors sit in each frame | `entities/sbep_base_door`, `entities/sbep_base_door_controller`, `autorun/sbep_model_lists.lua`. Door system by Hysteria |
| `code/tools/SbShipTools.csx`: the Part Assembler and Ship Doors tools | `stools/sbep_part_assembler.lua` by Tingle1337, `stools/sbep_door.lua` by Hysteria |
| `code/entities/SbPilotSeat.csx`: flying a ship by turning and pushing it, steering by looking, levelling | `entities/gyropod_advanced` |
| `code/core/SbPartPoints.csx`: the connection points of each part | `autorun/sbep_part_data.lua` |

## Contributors

As listed in SBEP's NOTICE:

SnakeSVx, selekton99, DataSchmuck, Dracyr, nirahiel, LoRAWN, RevoluPowered, ExE-Boss, X-Coder, Tingle1337, hopkinskong, tjohnman, generalwrex, natrim, CerusVI, foxrox (Slyfo), glenskunk, Hysteria (unintendedhysteria), Jhaxby1, Paradukes, punisher239, richard.maw, copy112, levybreak098, Shanjaq, theappleofpineappe, thomasevansenator, firgof.umbra, binarysudokumusic, PHX, asphid.jackal, megamadgamer, robojoos, sgtoverkiller, DarthPJB, hzzzln, ReaperSWE, votekick, yoman258.

SBEP's README also lists TheMerkyShadow and copperwarrior.

## Parts without a recorded answer

SBEP and the asset archive publish these parts under the licences above, but no answer from their authors is recorded in the licence issue:

- `models/sbep/cerus` (ModBridge, by CerusVI, who was asked)
- `models/sbep/kriegshield`, `models/sbep/mandrac`, `models/sbep/twinbladetm` and `models/sbep/sbep_community`
- `models/sbep/stat_turrets` and the force fields in `models/sbep/smallbridge/sents`, which use materials from `materials/sbep/cmats` and `materials/sbep/lazor`

If you made any of these and want them credited differently or removed, please open an issue.

## Changes

- Meshes were converted from SMD to OBJ, with the original scale and origin. The 34 door models are DMX instead, with their original opening and closing animations.
- Collision uses the original convex pieces. A few animated models, whose collision could not be matched to the visible mesh, use hulls made from the mesh instead.
- Other animated models are in their resting pose and do not move.
- Connection points were turned to match the converted models. 60 of them were moved by up to about an inch so parts meet without a gap, and 44 models that have no points were dropped from the table.
- Source materials were rewritten for s&box. The PNG textures are unchanged, except that alpha channels are now separate files.
- The spawn lists follow SBEP's own categories.

## Left out

- The HEV suit and jumpsuit player models, which are based on Valve's.
- Models of ships from Star Fox, Star Wars and Macross.
- Billboards, posters, snacks and a noodle cup that show real product packaging, altered or not.

Some textures were also swapped for other SBEP textures: those that carry names from the X games, one Valve glass texture, two product wrappers, and a few that were missing from the archive.
