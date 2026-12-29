# Repair plan

## What's wrong

The code lives in `.csx` scripts, which support less than normal C#. The editor's compile status says "success"
because it doesn't check scripts; the errors only show as console warnings. Four things stop almost every class loading,
so prefabs and maps show "Missing Component":

| Not allowed in scripts | Where | Fix (each one tested in the editor) |
| --- | --- | --- |
| `abstract` classes and members | SbPart, SbDevice, SbMachine, SbValve, SbPassiveGenerator, SbRegulator, SbExchanger, SbTank, SbToolMode | Plain classes with `virtual` members and harmless defaults |
| Mutable `static` fields | `SbAir.Infinite` | `static readonly` holder object with an instance field |
| `Component.IDamageable` (`in` parameter) | SbDevice | Host adds a `Prop` as a relay: high `Health`, `OnPropTakeDamage` calls `TakeDamage` |
| `HudPainter` as a type name | SbHud | Pass the `CameraComponent`, use `var hud = camera.BeginHud()` and dispose it |

Errors inside method bodies are not reported at load, so every device also has to be run. Running them found two more:

- A private RPC can't be called from an interface method when the object is a subclass. This broke Use on every device. `SbDevice.RequestUse` is now public.
- `Gizmo` is not available to scripts, so `SbPlanet` and `SbStar` logged an error every frame in the editor. Their outlines were removed.

## Second problem: broken collision

Found by the asset check. The engine drops collision hulls with too many points, so 80 models lost some or all of theirs:

- 30 models, used by 36 devices, have no collision at all (compressors, gas tanks, circle solar panels and more).
- The three small canisters, used by 24 storage devices, only keep a 5-unit fragment.
- A few models, such as the resource pump, have collision turned the wrong way.

Fix: simplify every hull to 32 points or fewer, and turn the wrong ones the right way.

## Third problem: maps

- The conversion turned about half the building faces the wrong way, so walls were invisible and passable from one side.
  Building faces are now double-sided. Every one was checked in game.
- Two doors had become solid walls on `sb_binarysystem`: one sealed the spawn room, the other the house on Kentsros.
  The conversion doesn't include door movement, so both doorways are now open.
- Terrain was smoothed and planets got closed undersides. Textures, building details and lighting are new.

## Mechanics fixed during testing

- A ship was pulled down by its own gravity plating and climate regulator. A build now ignores its own gravity;
  players and loose objects on it still feel it.
- Wind generators made 100 times too much energy.

## Steps

All done.

1. **Foundation** (core, SbPart, SbDevice, SbMachine, world, tools): apply the fixes above.
2. **Devices** (distribution, power, regulators, storage): remove `abstract`.
3. **Asset check** (read only): missing models, materials, sounds, prefab and spawn menu links.
4. **Collision**: simplify and turn the hulls, then compare each model's collision with its shape.
5. **Load check**: no script diagnostics, no missing components.
6. **Run every device type** and fix what fails.
7. **Play test**: solar panel + node + energy storage, linked with the real link code.
