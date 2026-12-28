# Lantern Depths

A turn-based roguelike in C# where light is the resource: your lantern burns oil every turn, and how much is left decides how far you see and how far away you are seen.

![A fight beside a lit brazier](docs/screenshot.png)

![The final boss preparing a sweep](docs/boss.png)

## Features

- 8 floors of seeded procedural dungeons with a final boss. Every run shows its seed, and you can type one to replay the same dungeon.
- A lantern that shrinks from radius 8 to 1. Close its shutter to save oil and sneak, or light braziers to hold back the dark.
- 6 enemy types with their own behaviour, plus a three-phase boss:

  | Enemy | Behaviour |
  | --- | --- |
  | Cellar rat | Hunts in packs, runs away when hurt and alone |
  | Lamp moth | Flies erratically towards light and drinks lantern oil |
  | Bone archer | Shoots every other turn and keeps its distance; misses more when you are dim |
  | Shade | Lurks outside bright light, attacks relentlessly in the dark |
  | Stone brute | Slow, with a heavy slam announced one turn ahead |
  | Ash acolyte | Heals allies, summons rats, throws embers |
  | The Wick Eater | Snuffs braziers; each one that burns weakens its armor |

- 17 items (weapons, armor, charms, potions, scrolls, throwing knives) and 9 perks to choose from on level-up.
- Fog of war, auto-explore, click-to-travel, message log, minimap, permadeath with save and resume.
- Smooth movement, tinted flickering light, damage numbers, particles and screen shake.
- All art, the font and every sound are made in code. There are no asset files.

## Controls

| Input | Action |
| --- | --- |
| Arrows, WASD or numpad | Move, attack, light a brazier |
| Q E Z C or numpad corners | Move diagonally |
| Space | Wait a turn |
| F, Tab | Throw a knife, switch target |
| 1 to 0 | Use or equip a pack item |
| I | Open the pack |
| L | Open or close the lantern shutter (free action) |
| X | Auto-explore, then walk to the stairs |
| Enter | Take the stairs |
| Mouse | Travel, attack, throw, use pack items, inspect |
| Esc, H, M, F11 | Pause, help, mute, full screen |

## Run, test, build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet run --project src/LanternDepths.Desktop
dotnet test
dotnet build -c Release
```

Extra options go after `--`:

```
dotnet run --project src/LanternDepths.Desktop -- --seed EMBER42     # start with a seed
dotnet run --project src/LanternDepths.Desktop -- --demo             # watch the bot play
dotnet run --project src/LanternDepths.Desktop -- --simulate 1000    # balance statistics, no window
dotnet run --project src/LanternDepths.Desktop -- --screenshot shot.png --seed EMBER42 --steps 60 --keys X
```

The save file is `LanternDepths/save.json` in the local application data folder.

## How it works

**Two halves.** `LanternDepths.Core` holds all the rules and knows nothing about MonoGame. A front end sends a `PlayerAction` to [`GameSession.Perform`](src/LanternDepths.Core/Session/GameSession.cs), the whole turn is resolved at once, and the result comes back as a list of [`GameEvent`](src/LanternDepths.Core/Session/GameEvent.cs)s. [`WorldView`](src/LanternDepths.Desktop/Rendering/WorldView.cs) replays those events on a short timeline, so animations never affect the rules. Core targets netstandard2.1 and C# 9, the level supported by recent Unity versions, so that another engine could host it. It has not been tried inside Unity.

**Dungeon generation** ([`DungeonGenerator`](src/LanternDepths.Core/World/DungeonGenerator.cs)). Binary space partitioning: each leaf gets a room and the two halves of every split are joined by a corridor, so the map is connected by construction. Pillars and braziers go only on cells whose eight neighbours are open floor, which means they cannot block a passage.

**Field of view** ([`FieldOfView`](src/LanternDepths.Core/Vision/FieldOfView.cs)). Symmetric shadowcasting with integer fractions for slopes. Because "A sees B" implies "B sees A", the player's own view also tells which monsters can see the player. A cell is visible when it has line of sight *and* light reaches it, from the lantern or from a brazier.

**Pathfinding.** Hunting monsters share one [`DistanceMap`](src/LanternDepths.Core/Pathfinding/DistanceMap.cs) (a "Dijkstra map") computed from the player and roll downhill. Multiplying it by -1.2 and relaxing it again gives a flee map that leads past the player to open space instead of into dead ends. [`AStar`](src/LanternDepths.Core/Pathfinding/AStar.cs) handles single destinations: click-to-travel and monsters searching a remembered position.

**Enemy AI** ([`MonsterBrain`](src/LanternDepths.Core/Ai/MonsterBrain.cs)). One state machine (asleep, wandering, hunting, searching, fleeing) for everyone, and one stateless [tactic class](src/LanternDepths.Core/Ai/HuntTactics.cs) per enemy for what hunting means.

**Determinism and saves.** A PCG32 [generator](src/LanternDepths.Core/Common/Rng.cs) with visible state drives everything. Each floor has a seed of its own, so its layout does not depend on how you played before. [`SaveCodec`](src/LanternDepths.Core/Saving/SaveCodec.cs) writes the generator state too: a resumed run continues exactly like the uninterrupted one, and a test checks this.

**Balancing.** [`AutoPlayer`](src/LanternDepths.Core/Simulation/AutoPlayer.cs) is a rule-based bot that uses only what is visible on screen. Monster numbers, oil and healing were tuned by reading its `--simulate` statistics, from 95-99% wins in the first versions down to about one in five. A test plays 300 runs and fails on a crash, a run that never ends, or a win rate outside a wide band.

**Lighting.** One light value per cell is eased towards its target every frame, written to a 48x32 texture, stretched with linear filtering and multiplied over the scene.

## Project structure

```
src/LanternDepths.Core       rules, generation, AI, saving, bot (no engine)
src/LanternDepths.Desktop    MonoGame window, rendering, input, sound synthesis
tests/LanternDepths.Tests    xUnit tests
.github/workflows/ci.yml     build and test on Ubuntu and Windows
```

Dependencies: MonoGame DesktopGL, System.Text.Json and, for tests, xUnit.

## License

[MIT](LICENSE)
