# Overmatch

**Operation Broken Crossing · v0.1.0-alpha.1**

An open-source real-time strategy game set in the 2030s. Build a base, secure supplies and command one of three factions in a solo skirmish or a two-player LAN match.

[**Download for macOS and Windows**](https://github.com/xeeeo/overmatch/releases/tag/v0.1.0-alpha.1) · [First match](docs/operations/broken-crossing/PLAY.md) · [LAN setup](docs/operations/broken-crossing/LAN.md) · [iPad development build](tools/ipad/README.md)

[![Coalition Bulwarks trading fire with Directorate armour at dusk on Broken Crossing](docs/screenshots/broken-crossing.png)](docs/screenshots/broken-crossing.png)

*The Coalition advances on the main bridge. The two narrower crossings allow a flanking attack past the village and depot.*

## Factions

| | Archetype | Identity |
|---|---|---|
| **Coalition** | high-tech, air power, drones | Precision, expensive, drone swarms, EW, orbital kinetic strike |
| **Directorate** | mass, armour, artillery | Hordes, heavy tanks, rocket artillery, cyber, propaganda, nukes |
| **Network** | insurgent, hybrid warfare | Cheap, stealth, tunnels, IEDs, FPV drones, salvage, no power needed |

## Screenshots

[![The two lead tanks reverse between friendly files on Broken Crossing](docs/screenshots/withdrawal.png)](docs/screenshots/withdrawal.png)

*The lead pair withdraws while the following tanks hold the firing line. These two captures use the scripted bridge encounter and the in-game renderer.*

### Factions and terrain

| Coalition · Twin Rivers | Directorate · Highlands |
| --- | --- |
| [![Coalition Motor Pool assembling a Bulwark beside the road on Twin Rivers](docs/screenshots/coalition-command.png)](docs/screenshots/coalition-command.png) | [![Network infantry attacking a burning Directorate Vehicle Plant on Highlands](docs/screenshots/directorate-base.png)](docs/screenshots/directorate-base.png) |
| A Bulwark MBT is in production at the Motor Pool. | Network infantry close in on a critically damaged Vehicle Plant. |
| **Network · Oil Rush** | **Twilight Frost · Eight commanders** |
| [![Network Arms Dealer and the surrounding desert base on Oil Rush](docs/screenshots/network-base.png)](docs/screenshots/network-base.png) | [![Snow-covered pines, oil derricks and the island town on Twilight Frost](docs/screenshots/twilight-frost.png)](docs/screenshots/twilight-frost.png) |
| The Arms Dealer researches Junk Repair as infantry gather nearby. | A view across the frozen river with fog of war and the HUD hidden. |

Click an image for the full 1920 × 1200 capture. [Screenshot details](docs/screenshots/README.md) · [Earlier roster and terrain studies](artifacts/art-pass/README.md)

## Status

**Experimental prerelease.** The desktop packages include two-player LAN play, a touch-enabled iPad guest is available to build with Xcode, and solo skirmishes support AI opponents. [Review outstanding issues](docs/operations/broken-crossing/OPEN.md).

- **Vehicle movement and visibility.** Armour leaves room for withdrawals. Explored structures remain on the map under fog. Occupancy badges, evacuation controls and strike warnings help you read a battle.

- **Three faction trees, 42 units, 30 faction buildings and eight maps.** [Broken Crossing](docs/operations/broken-crossing/) adds a two-player river town at dusk. Twilight Frost is a 192 × 192 battlefield for up to eight commanders: you and seven AI opponents. Choose from four AI difficulty tiers.
- **Build-anywhere bases and a working economy.** Harvest supplies, capture oil derricks, produce units, research upgrades and repair your forces. Builders repair buildings; barracks heal infantry, factories repair vehicles and airfields repair aircraft.
- **Faction tactics and escalation.** Garrisons, transports, tunnels, stealth and detection, veterancy, salvage, generals' promotions and powers, superweapons and battlefield hazards.
- **A complete skirmish loop.** Movement, combat, fog of war, victory and defeat, with a live command HUD, minimap, control groups and guard orders.
- **Sound and settings.** Synthesised effects, radio voices, an announcer, music and battle-damage effects; configurable display, interface scale, graphics, audio and camera controls.

[Development log and performance results](docs/operations/broken-crossing/LOG.md) · [Design](docs/design/) · [Roadmap](docs/roadmap.md)

## Building from source

Requirements:

- [Godot 4.7.2 (.NET build)](https://godotengine.org/download)
- [.NET SDK 10](https://dotnet.microsoft.com/download) (tests and tools target .NET 10; the game targets .NET 8)
- [Blender 5.2 LTS](https://www.blender.org/download/lts/) (only to regenerate models)

```bash
dotnet test sim.tests                     # simulation unit tests
dotnet build game/Overmatch.csproj        # compile the game assembly
godot-mono --headless --path game --import
godot-mono --path game                    # run the game (godot-mono is the Homebrew cask name; use your Godot .NET binary)
bash tools/art/build_roster.sh            # regenerate all models with Blender (optional)
godot-mono --headless --path game --export-release macOS   # export (see game/export_presets.cfg)
```

Visual smoke test: `godot-mono --path game -- --smoke=/tmp/out.png --speed=8 --ai=medium` skips the menu, runs a Medium AI for six game minutes at 8x, screenshots its base and quits. `--ai=<difficulty>` alone starts a match straight away.

## Controls

| | |
|---|---|
| Left-drag / click | select; Shift adds; double-click selects every unit of that type on screen |
| Right-click | move, attack, enter a building or transport, capture a tech building, harvest, help build, repair a damaged building with a builder, send aircraft home to an airfield, set a rally point |
| A then click | attack-move |
| G then click | guard an area: engage intruders, then return to post |
| S / X | stop / scatter |
| R / V | aircraft return to base / unload passengers |
| Q / W / E / I | select all combat units / all aircraft / matching units (E twice: everywhere) / next idle builder |
| Ctrl+0–9 / 0–9 | set / recall a control group; double-tap to jump; Shift adds it to the selection; Alt only looks. Units wear their group number |
| H | jump to headquarters |
| Space | jump to the last alert |
| Click anything not yours | inspect it |
| Arrow keys, screen edges, middle-drag | pan; [ and ] rotate; wheel, two-finger scroll or +/- zoom |
| Minimap | left-click to look, right-click to send the selection |
| M / F9 | music on/off / hide the interface; Esc pauses |

Settings (title screen or pause menu): window mode and size, interface size, 3D resolution, anti-aliasing, V-sync, five volume sliders, edge scrolling, scroll speed, group tags, and the full key list. Saved to `user://settings.cfg`.

Hover any build, unit, upgrade or power button to read what it costs, what it needs, and what it can attack (ground, air or both).

## Tools

```bash
dotnet run --project tools/harness -c Release -- --seeds 3          # AI-vs-AI balance matrix
dotnet run --project tools/harness -c Release -- --timeline coalition,network,plain
python3 tools/maps/build_maps.py        # regenerate the symmetric maps
python3 tools/audio/build_sfx.py        # synthesise sound effects (pure Python)
python3 tools/audio/build_voices.py     # voice lines; needs `brew install espeak-ng`
python3 tools/audio/build_music.py      # the ambient loop
```

## Repository layout

```
docs/design/       game design: pillars, factions, systems, data schema
sim/               Overmatch.Sim – engine-independent simulation (C#)
sim.tests/         xUnit tests for the sim
game/              Godot 4.7 project (presentation, input, UI)
tools/blender/     Python scripts that generate every model as glTF
tools/harness/     headless AI-vs-AI match runner
tools/maps/        map generator
tools/audio/       sound, voice and music generators
```

## Licence

Code is licensed under the [GNU GPL v3](LICENSE). Original art, audio and data are licensed under [CC BY 4.0](LICENSE-ASSETS). Third-party assets are listed with their licences in [CREDITS.md](CREDITS.md).

Overmatch is a fan project. It is not affiliated with or endorsed by Electronic Arts. Command & Conquer and Generals are trademarks of Electronic Arts Inc.
