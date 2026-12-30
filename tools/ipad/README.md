# Overmatch on iPad Pro

This branch builds an iPad-only Release app. A locally signed build was installed and launched on an iPad Pro. Hardware gesture coverage, audio, sustained GPU performance and thermal behaviour still need testing. The Mac preview exercises the same C# game, rendering method and controls. The simulator slice in the local Godot 4.7.2 Mono export template was x86_64 only according to lipo, despite its directory name. Xcode could link the device target. The installed ARM64-only simulator runtime needs a compatible engine template.

## Rebuild on macOS

From the worktree root, use the full Xcode developer directory, iPhoneOS SDK, .NET 10 SDK and Godot 4.7.2 .NET editor with its matching export templates. The first export restores NativeAOT runtime packages via NuGet. Tested with Xcode 27.2 and .NET 10.0.401. No global .NET workload installation was needed here.

```sh
export GODOT_BIN="$(command -v godot-mono)"
out="$(mktemp -d)/ipad"
bash tools/ipad/build.sh "$out"
open "$out/project/Overmatch.xcodeproj"
```

The script reads committed HEAD into a new folder. Use a fresh destination outside the game. Keep the project folder together. It contains the .pck, engine and native C# framework. The unsigned app is in Derived/Build/Products/Release-iphoneos. The generated project clears the preset's required placeholder team, removes empty privacy prompts and supports both landscape orientations. It uses an iPad target and iOS 16 deployment floor with the template's A12 minimum performance flag.

## Mac host and iPad guest

Connect both devices to the same trusted Wi-Fi network. Launch **LAN Skirmish** on the Mac, choose its Wi-Fi address and create a lobby. On iPad choose **LAN Skirmish**, paste the complete invitation, then tap **Join Lobby**. Grant Local Network access when prompted. If the first attempt times out during the permission prompt, tap **Join Lobby** again. The Mac chooses the map. Each player chooses a faction, then taps **Ready**. Choose **Deploy** on the Mac. Keep both games in the foreground. Match rules and disconnect behaviour are in the [LAN guide](../../docs/operations/broken-crossing/LAN.md).

For development with an existing compatible signing identity and provisioning profile, unlock the paired iPad, connect it by USB, enable Developer Mode, then run the following after the build above. Supply your own team and device values. The install script asks Xcode to use local signing assets and does not request provisioning updates.

```sh
export DEVELOPMENT_TEAM='YOUR_TEAM_ID'
device='YOUR_IPAD_NAME'
bash tools/ipad/install.sh "$out" "$device"
dotnet build game/Overmatch.csproj
"$GODOT_BIN" --headless --path game --import
python3 tools/ipad/pair.py "$device" --interface en0
```

The helper opens a Mac lobby and launches the installed app with a prefilled invitation. Close the iPad game before launching the helper. USB delivers the invitation. Gameplay still uses the selected LAN interface. Use the adapter connected to the shared network. The helper uses a private temporary directory and deletes the invitation file before starting the iPad process. Pass `--console` for device console output during development.

If **Contacting** times out, check both devices have reachable local addresses, Local Network permission, firewall access for the Mac host, and a network that permits peer traffic. Verify the adapter if multiple addresses are shown. Certificate verification and version checks happen after TCP connects. A lobby invitation expires in ten minutes or on successful join.

## First device test

1. In the generated project select the Overmatch target. In Signing & Capabilities choose your development team. Choose a unique development bundle ID if the default is unavailable. No team, certificate or provisioning profile is included.
2. In Edit Scheme set Run to **Release** to match the exported libraries. Select the attached iPad as the run destination. Complete any device trust and Developer Mode prompts on the device, then run from Xcode. An unsigned app cannot be installed directly.
3. Try Skirmish → Operation Broken Crossing → Deploy. Tap the dozer, choose Power Plant, drag onto valid ground and release. Check the cash change and builder route. Cancel a second placement. Pinch and pan while units are selected, then test the minimap and return to the menu. Check both landscape directions, the home indicator and safe margins.
4. The initial preset uses Mobile rendering, 75% 3D resolution, full-size automatic interface and MSAA off. Enable the FPS counter under Settings. Record model, iPadOS, battery mode, resolution, and cold versus ten-minute behaviour before selecting a default for shipping. Check background/resume, memory, heat and audio. Small production controls, card help and touch ergonomics need an on-device review.

## Desktop preview and input check

```sh
dotnet build game
godot-mono --headless --path game --import
godot-mono --path game --rendering-method mobile --resolution 1366x1024 -- --tablet --map=broken_crossing --ai=medium --enemy=directorate
```

For the automated check use the editor build. The preview ignores saved desktop settings and never writes them.

```sh
for size in 1366x1024 1210x834; do
    shots="$(mktemp -d)"
    godot-mono --path game --rendering-method mobile --resolution "$size" --quit-after 320 -- \
        --tablet --map=broken_crossing --ai=medium --enemy=directorate --touch-test="$shots" >"$shots/run.log" 2>&1 || exit 1
    grep 'TABLET PASS' "$shots/run.log" || exit 1
    echo "$shots"
done
```

Tap a friendly unit to select. Tap the ground or an enemy to give the current selection an order. Hold for 400 ms and release on a friendly target to repair or assist. Double tap to select matching units. Drag a box to select, or drag with two fingers to pan. Pinch to zoom. CLEAR drops selection. CANCEL dismisses a pending order. ARMY selects combat units. Ordinary mouse and keyboard commands remain available.

See Godot's [iOS export notes](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_ios.html) for C# export limitations. The experiment keeps the desktop simulation and data files. The generated JSON context covers the shipped definition types and armour. Godot binding trim warnings and the optional desktop art benchmark's reflection-based report writer are still present during NativeAOT publication.

## Measuring a development match

Add `--metrics` to the paired launch command to log frame intervals on each device. The game overwrites its own `user://overmatch-lan.csv` at the start of an instrumented LAN match. No performance records are sent to the other player. Each row covers roughly five seconds, reporting elapsed wall time, frames per second, 95th percentile and worst frame interval, simulation ticks per second, unit and structure counts for that seat, and projectiles. Counts are sampled at the end of the interval. Units inside structures, unseen enemies and remembered buildings are excluded. These are frame intervals on the main thread, not GPU timings.

Copy the iPad measurements to a new file after the trial.

```sh
xcrun devicectl device copy from --device "$device" --domain-type appDataContainer \
    --domain-identifier net.xeeeo.overmatch --source Documents/overmatch-lan.csv \
    --destination "$out/ipad-lan.csv"
```

## Battlefield controls

Tap a friendly garrison or its count, then choose **Evacuate**. Hold on the building with infantry selected to reinforce it. The count is private to your side.

For targeted support powers and superweapons, drag on the battlefield to aim and release to confirm. Lift over the HUD to abandon that gesture, then tap **Cancel** to leave targeting mode. The outer line includes blast damage. The dashed line shows shell scatter. Radar and battlefield rings stay visible until the final impact.
