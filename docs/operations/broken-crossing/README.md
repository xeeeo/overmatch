# Operation Broken Crossing

[Outstanding issues and verification](OPEN.md) · [Performance and test history](LOG.md) · [LAN tests](LAN.md)

A two-player river town on the existing annihilation rules. The eight-cell motorway is direct and exposed. The narrower bridges north and south let armour bypass the town. The road is passable, including the dressed deck. The river remains impassable to tanks.

## Install and play

[Download and start a match](PLAY.md) · [Build and sign for iPad](../../../tools/ipad/README.md)

| Main menu | Skirmish setup |
| --- | --- |
| [![Title screen with LAN Skirmish](../../screenshots/title.png)](../../screenshots/title.png) | [![Skirmish settings and map selection](../../screenshots/setup.png)](../../screenshots/setup.png) |

## Development environment

From the repository root, use Git, .NET 10 SDK, Python 3.10+ and the Godot 4.7.2 stable **.NET** desktop editor with Forward+. Keep the net8.0 target. On macOS the app executable is normally in Godot_mono.app/Contents/MacOS. The shell commands below assume godot-mono is on PATH.

```bash
export GODOT_BIN="$(command -v godot-mono)"
dotnet restore game/Overmatch.csproj
dotnet build game/Overmatch.csproj
"$GODOT_BIN" --headless --path game --import
dotnet test sim.tests -c Release
python3 tools/maps/check_maps.py
"$GODOT_BIN" --path game -- --map=broken_crossing --ai=medium --faction=coalition --enemy=directorate
```

For the menu, launch without arguments after game. Choose Skirmish, Operation Broken Crossing (2), your faction and Deploy. The two opposing bases each start with HQ and builder. Build power, a supply centre and a motor pool for Coalition. Train a Cargo Tiltrotor and a Bulwark. Left-click or box-select, then right-click to move or attack. A then click attacks along a route. S stops. Arrow keys pan. Brackets rotate. Use wheel or pinch to zoom, F9 for HUD, Escape for pause and settings. MSAA off at match start uses lighter dressing and disables ambient occlusion and glow. Settings control Effects, Voice and Interface independently.

## Directed engineering run

```bash
OUT="$(mktemp -d)"
python3 tools/obc/run.py "$OUT/high"
python3 tools/obc/run.py "$OUT/low" --manifest tools/obc/low.json
diff "$OUT"/{high,low}/result/checkpoints.jsonl
```

The demo lasts 90 simulation seconds. The first shot is in the village, then the ambush, inspection of the collapsed building, recon, precision strike and the road after the battle. **F8 takes command** at any point, cancelling future orders and camera cuts, enabling the opposing AI and marking the run manual. For a long interactive session use the direct command below to avoid the wrapper timeout. Choose a new absolute output path on each run.

```bash
"$GODOT_BIN" --path game --resolution 1920x1080 -- --obc-run="$PWD/tools/obc/run.json" --obc-out="$OUT/direct"
```

Only the editor build links the driver. The wrapper records revision and exit status in launch.json, engine output in console.log and results under result/. Direct invocation writes to the requested directory and uses OBC_REVISION if set. Keep manifests outside game/data. The seed and seconds are integers. Checks use the actual World.TicksPerSecond. A capture waits for FramePostDraw. Gameplay comparison excludes wall time, camera and cosmetics. See [the ledger](LOG.md) for digest gaps and fixture changes. Only the showcase has starting powers, hand-picked HP, staged units or automated orders.

## Measurement and checks

Run one process at a time. Use 1×, 1920×1080 native, 2× MSAA with V-sync off for benchmarks. Warm up once before measuring. The battle samples 15–85 s with the camera at normal distance. Army samples 15–76 s for margin over 60 s. Visible count is live mobile view origins within the frustum after player visibility. Draw calls, primitives, rendered objects and static bytes are engine monitors. RenderingServer.FramePostDraw intervals are CPU-side elapsed times. They do not establish GPU time or physical refresh rate. The eight-commander test has a separate 600 s clock.

```bash
for scene in battle army; do
  for i in 1 2 3; do
    python3 tools/obc/run.py "$OUT/$scene-$i" --manifest "tools/obc/$scene.json" --timeout 240
    python3 tools/obc/frames.py "$OUT/$scene-$i/result/frames.csv"
  done
done
python3 tools/obc/run.py "$OUT/frost" --manifest tools/obc/frost.json --timeout 850
"$GODOT_BIN" --headless --path game --script "$PWD/tools/obc/menu_test.gd"
for check in early mid late cycles; do
  python3 tools/obc/run.py "$OUT/$check" --check "$check" --speed 8 --timeout 300
done
```

The control probes inject F8, verify normal camera and HUD and let the simulation continue. The cycles check returns to the menu ten times. These checks use a fixed frame step for throughput. They cannot measure performance. For real-time capture install FFmpeg with libx264 and AAC. Allow 2 GB for JPEG frames and the game's audio mix. The recorder uses only the game viewport and Master bus. Music is muted. The orders check uses automated player input, taking over and issuing two context orders to a selected Bulwark. It is excluded from state comparisons.

```bash
python3 tools/obc/run.py "$OUT/film" --check film --timeout 300
python3 tools/obc/run.py "$OUT/orders" --check orders
```

## Regenerate

The committed GLBs and WAVs work without authoring tools. Stage just the crossing kit with Blender 5.2 LTS. Inspect audit.json, then copy the nine models and import again. The gallery accepts --gallery-crossing in the editor. TeamColour and the +X barrel, Turret, Recoil and Tracks nodes must survive import. Missing variants fall back to the standard roster. Use the maps checker to avoid rewriting the other maps.

```bash
export BLENDER_BIN="$(command -v blender)"
"$BLENDER_BIN" --background --factory-startup --python-exit-code 1 --python tools/blender/build_crossing.py -- "$OUT/stage"
cp "$OUT"/stage/*.glb game/assets/models/crossing/
python3 -B tools/audio/build_sfx.py crossing_gun crossing_hit
python3 -B -c 'import tools.maps.build_maps as maps; maps.broken_crossing()'
"$GODOT_BIN" --headless --path game --import
"$GODOT_BIN" --path game --resolution 1920x1200 res://art_review/art_gallery.tscn -- --gallery-crossing --gallery-turned --gallery-capture="$OUT/gallery.png"
```

## Troubleshooting and packaging

Use matching mono templates for the real Windows and macOS presets. macOS ad-hoc signing needs Xcode command line tools. Keep export outputs out of Git.

```bash
mkdir -p build/macos build/windows
"$GODOT_BIN" --headless --path game --export-release macOS
"$GODOT_BIN" --headless --path game --export-release Windows
python3 tools/obc/check_exports.py
```

A timeout exits 124. Check console.log and launch.json, verify a working desktop Metal or Vulkan device, and try a fresh directory. A missing run report indicates interrupted play or startup failure. If assets are absent, run the import again and look for errors. Confirm dotnet --version selects 10 and the editor version includes mono. Keep local preferences out of review commits. For rollback, open the original worktree. This branch requires no changes to main.

## Comparing runs and repeating the presentation test

Run these checks from the feature worktree. The lifecycle test uses a disposable copy to exercise Godot nodes with actual simulation events. It stages damage, a destruction and a hidden death to isolate presentation. It never runs inside the showcase. Use a new scratch directory for each invocation. It needs a few GB if recording a movie.

```bash
python3 tools/obc/compare.py "$OUT/high" "$OUT/low" "$OUT/battle-1" "$OUT/battle-2" "$OUT/battle-3"
python3 tools/obc/compare.py "$OUT/army-1" "$OUT/army-2" "$OUT/army-3"
export OBC_REVISION="$(git rev-parse HEAD)"
STAGE="$(mktemp -d)"
git archive HEAD | tar -x -C "$STAGE"
(
  cd "$STAGE" || exit 1
  set -e
  cp tools/obc/tests/Lifecycle.cs tools/obc/tests/lifecycle.tscn game/
  printf '[display]\nwindow/size/viewport_width=1920\nwindow/size/viewport_height=1080\n' > game/override.cfg
  dotnet build game/Overmatch.csproj
  "$GODOT_BIN" --headless --path game --import
  "$GODOT_BIN" --headless --path game --quit-after 10 res://lifecycle.tscn
)
```

Look for 59 PASS lines through the seven additional battlefield checks. The local override sets the movie writer's native resolution. The following optional 30 fps recording uses fixed frame intervals for inspection. Use the live orders check for responsiveness and the uninterrupted benchmark CSVs for timings.

```bash
(
  cd "$STAGE" || exit 1
  set -e
  "$GODOT_BIN" --path game --resolution 1920x1080 --write-movie "$PWD/native.avi" --fixed-fps 30 --quit-after 3300 -- --obc-run="$PWD/tools/obc/run.json" --obc-out="$PWD/result"
  ffmpeg -i native.avi -c:v libx264 -preset veryfast -crf 17 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart gameplay.mp4
)
```

## Local review summary

Adds a skirmish map with three armoured routes, a seed-2030 development scenario, local capture and performance tools, original models, procedural materials, animation and effects. See [LOG.md](LOG.md) for measurements and open issues. The full review folder and Git bundle stay outside the project. Review the range with `git log --oneline 82fa6b7..HEAD`.

## Third visual pass

Three spans share the original road and fog coordinates. The water surface sits 1.83 cells below them. A camera aimed at (64, 43) in inspection mode at second 26 looks up the girder line. The eleven additional angles are in tools/obc/details.json. Reproduce them with `python3 tools/obc/run.py "$OUT/details" --manifest tools/obc/details.json --speed 4` after setting OUT as above. All cameras use player visibility.

The mesh scale and visible wreck clearance apply on this map only. Salvage has a separate lifetime. To compare the formation solver with the original heap search, set the test world's Fields.BuildWorkers to 1 before issuing orders. Run the direct equivalence checks with `dotnet test sim.tests -c Release --filter FullyQualifiedName~Batch`. No benchmark-only movement rules are enabled.

## Roster and battlefield review

After building and importing, use a fresh output folder. The [art guide](../../../game/art_review/README.md) covers the frozen reviewer, turned turrets and matched RTS scale. In the running showcase, F8 always hands over control.

```sh
OUT="$(mktemp -d)"
python3 tools/art/capture_roster.py "$OUT/art"
python3 tools/obc/skirmishes.py "$OUT/maps"
python3 tools/obc/skirmishes.py "$OUT/maps-low" --low
python3 tools/obc/run.py "$OUT/column" --manifest tools/obc/column.json --check film --timeout 300
```

The map checks launch regular matches in the editor driver for the seven maps outside Broken Crossing. They capture a 4-second command view and 10-second base inspection at 4× speed. The default Twin Rivers protocol remains available. To reproduce ordinary two-player gameplay on any map use its id in the Install and play command. The Twilight Frost fixture uses one local player and seven AI.

The optional **column** showcase uses the same opening units and rules with different orders. Each tank receives a separate move command along the road, then staggered attack-move destinations and the lead pair attacks the shed. The original run.json and battle.json remain the comparison pair. Compare column.json only with other runs of that manifest. For live takeover without recording, substitute column.json in the interactive driver command above.

To regenerate the other 41 mobile models with Blender 5.2 LTS, run the following and inspect the staged faction folders before copying. The active Bulwark comes from the crossing kit.

```sh
"$BLENDER_BIN" -b --factory-startup --python-exit-code 1 -P tools/blender/build_roster.py -- "$OUT/roster"
python3 -B tools/art/audit_models.py --output "$OUT/imported-model-audit.json"
```

The audit reads the checked-out GLBs. The Blender script accepts optional unit names after the staging directory.

## Follow-on experiments

- [Playable two-player LAN skirmish and test commands](LAN.md)
- [Private multiplayer design, loopback commands and two-player debrief](../../design/04-multiplayer.md)
- [Unsigned iPad project, tablet controls and desktop gesture check](../../../tools/ipad/README.md)
