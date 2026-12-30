# In-game screenshots

## Operation Broken Crossing

The [advance](broken-crossing.png) and [withdrawal](withdrawal.png) are unretouched 1920 × 1200 game viewport captures at ticks 94 and 256. The editor-only motion study stages twelve Bulwarks and six Vanguards with the map revealed. The two leading Bulwarks receive a move order back across the bridge at tick 150. Capture with a fresh output directory after building and importing the project.

```sh
out="$(mktemp -d)"
godot-mono --path game --windowed --resolution 1920x1200 --fixed-fps 30 -- --motion-study --convoy --withdraw --keep-window "--convoy-shots=$out/captures"
```

The [title screen](title.png) and [skirmish setup](setup.png) were captured from the extracted universal Mac prerelease on Apple silicon. Use `Overmatch.app/Contents/MacOS/Overmatch --windowed --resolution 1600x1000 -- --map=broken_crossing --menu-shot=/tmp/setup.png` to reproduce them.

## Earlier faction and terrain gallery

Captured on 17 October 2026 from game revision [`2f9db9d`](https://github.com/xeeeo/overmatch/commit/2f9db9d), using Godot 4.7.2 .NET and the production game renderer at 1920 × 1200 with 4× MSAA.

The faction images come from running skirmishes with the normal Hard AI controlling both sides, standard starting resources and normal game rules. A temporary capture driver selected buildings, moved the regular RTS camera and saved the viewport. It did not spawn extra forces or construct a separate display scene. Matches ran at 8× speed and briefly paused for capture. The HUD, models, terrain, production queues and effects are those used in the playable game.

| Image | Scene |
| --- | --- |
| [Coalition command](coalition-command.png) | Twin Rivers, 4:30: Motor Pool assembling a Bulwark MBT, base construction and airborne supply collection. |
| [Directorate base](directorate-base.png) | Highlands, 4:30: Vehicle Plant researching Uranium Shells, with the industrial base and a Network attack in view. |
| [Network base](network-base.png) | Oil Rush, 2:30: Network structures, a Marauder and infantry, with the Arms Dealer selected. |
| [Twilight Frost](twilight-frost.png) | The island town and river crossings through the in-game camera. The HUD and fog of war are hidden for this terrain overview. |

All PNGs are direct, unretouched viewport captures. Original game assets and these screenshots follow the repository's [CC BY 4.0 asset licence](../../LICENSE-ASSETS).
