# In-game screenshots

## Operation Broken Crossing

The [advance](broken-crossing.png) and [withdrawal](withdrawal.png) are unretouched 1920 × 1200 game viewport captures at ticks 94 and 256. The editor-only motion study stages twelve Bulwarks and six Vanguards with the map revealed. The two leading Bulwarks receive a move order back across the bridge at tick 150. Capture with a fresh output directory after building and importing the project.

```sh
out="$(mktemp -d)"
godot-mono --path game --windowed --resolution 1920x1200 --fixed-fps 30 -- --motion-study --convoy --withdraw --keep-window "--convoy-shots=$out/captures"
```

The [title screen](title.png) and [skirmish setup](setup.png) were captured from the extracted universal Mac prerelease on Apple silicon. Use `Overmatch.app/Contents/MacOS/Overmatch --windowed --resolution 1600x1000 -- --map=broken_crossing --menu-shot=/tmp/setup.png` to reproduce them.

## Factions and terrain

Captured on 30 December 2026 from [v0.1.0-alpha.1](https://github.com/xeeeo/overmatch/tree/8115803f13bb51dc2c4d8a651fb30777c17b8a76) with Godot 4.7.2 .NET, Forward+, 4× MSAA and full render scale. The images are unretouched 1920 × 1200 viewport captures.

A temporary editor driver ran Hard AI on both sides of each skirmish with standard starting resources and fog of war. It advanced the simulation at 20× between scenes, returned to normal speed before capture, then paused to select the production building and frame the view. The buildings, units, damage and queues came from the matches. For the eight-player Twilight Frost overview the driver revealed the map and hid the interface.

| Image | Simulation tick | In the frame |
| --- | ---: | --- |
| [Coalition on Twin Rivers](coalition-command.png) | 5432 | Motor Pool assembling a Bulwark MBT, with the command post and supply route in view. |
| [Directorate on Highlands](directorate-base.png) | 6412 | Network infantry attacking the Vehicle Plant, down to 315 of 2,800 hit points. |
| [Network on Oil Rush](network-base.png) | 3555 | The Arms Dealer researching Junk Repair beside the Command Cell. |
| [Twilight Frost](twilight-frost.png) | 116 | A clear view of the northern riverbank, island buildings and oil derricks. |

Original game artwork and screenshots are available under [CC BY 4.0](../../LICENSE-ASSETS). See [credits](../../CREDITS.md) for font attribution.
