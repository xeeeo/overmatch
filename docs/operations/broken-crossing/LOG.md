# Operation Broken Crossing development ledger

Work only on codex/operation-broken-crossing. Base 82fa6b791d02001cfd2233958292e47f22c10bb4 verified against origin/main and ls-remote on 30 December 2026. See git log for each milestone HEAD and the sibling Broken-Crossing-Review directory for run logs. No remote publication.

## M0 • baseline

Apple M5, 24 GB unified memory, macOS 26.6 arm64. Git 2.54, Python 3.14.3, .NET SDK 10.0.401 with runtime 10.0.12 (net8 game builds and runs without separate runtime), Godot 4.7.2 stable mono ed1daf0bf, matching templates, Blender 5.2.2 LTS and FFmpeg already installed. Set GODOT_BIN to godot-mono and BLENDER_BIN to blender. Run from this worktree.

    dotnet restore game/Overmatch.csproj
    dotnet test sim.tests -c Release
    dotnet build game/Overmatch.csproj
    godot-mono --headless --path game --import
    dotnet run --project tools/harness -c Release -- --maps twin_rivers --seeds 1 --minutes 10
    godot-mono --path game --resolution 1920x1080 -- --map=twin_rivers --faction=coalition --enemy=directorate --ai=medium --speed=8 --smoke="$OUT/baseline.png"

Sandbox restrictions initially blocked Blender, NuGet audit/restore and editor settings writes. Repeated on desktop. Cached NU1900 warnings. 117/117 tests, build and second import passed. Nine harness matches reached the ten-minute limit or near it (four paired timeouts reported per faction). Godot creates three previously untracked script UIDs on first import. Leave these out of feature commits. Smoke uses in-memory overrides and no settings saves.
Metal Forward+ smoke reached 6 minutes, picking and UI checks passed. Baseline shows a bare outer edge and flat, bright materials. Next build the fixed-tick capture loop.

## M1 • desktop capture

After 887135f, added a Debug-only linked driver. python3 tools/obc/run.py "$OUT/twin" --speed 8 uses the staged Twin Rivers manifest. Two 2030 runs (twin1, twin2), six 1080p post-draw shots and six digests each. Invalid ../bad ID rejected before play. Frame intervals measure consecutive FramePostDraw callbacks, including CPU work and presentation waits, with no measurement of GPU duration. Only benchmark mode excludes readbacks. Checkpoints hash ordered public entity, projectile, player, visibility and world data. System.Random private state, pending strikes, AI internals and navigation caches aren't exposed. Compare within the same architecture and build. Next install and verify all three routes.

## M2 • skirmish

After d31311f, installed the starter with greybox.py --install and compared bytes to the preview. tools/maps/check_maps.py regenerated twice including the six legacy generated layouts. Dry Plain is hand-authored and untouched. 125 tests passed including both directions on all decks. Inspected menu.png for the preview, description, two active slots and editable defaults. 11/27 tournament matches finished inside 20 minutes, 16 timed out. The 2030 timeline recorded gathering, production, attacks and Directorate victory at 16.9 min. No global balance changes. Next build the live fixture and retain six before images.

## M3 • live timeline

After fe00489, seeded four Bulwarks, Warden, Kestrel, two Vanguards and Typhoon, two pre-damaged Directorate supply depots and rank 3 with charged satellite and strike. The industrial yard moved north of the supplied house at 79,54 to avoid overlap. The Warden is the exposed wreck. Local fog, ordinary command queue, no AI in directed footage. F8 restores standard camera controls, normal speed and HUD and starts Medium Directorate AI. Cancel tests at 5, 64 and 84 s verify future orders stop. The first render (grey) lost the bridge depot too early at 28.1s. Raised its initial HP to 720 to catch the collapse at the inspection cut. Old rendering averaged 361 draws, peaked at 573 during 8x sampling. Aim below 900 draws for the dressed sequence, 16.7 ms total mean frame time. GPU-only timing unavailable. Next inspect the matched views, then build staged GLBs and river materials.
before at 1x passed all eight events. Shed 697, detection 901, battery and depot lost to strike 1316, tanks clear at 1558. Six PNGs retained. The flash reads like a sphere and the bridge has no structural edges yet.

## M4 • river and staged models

After 4482bc7, ran Blender 5.2.2 against tools/blender/build_crossing.py, validated staged GLBs (stage/audit.json) and Kestrel rotor, imported only six assets and inspected the turned-turret and Directorate galleries. Added static scenery grouped by 24-cell chunks, animated foliage, road wetness, lit windows, fog and boundary skirt. art1 was too bright with flat tree crowns and cloudy asphalt. art2 reduces haze and bloom, adds a broken verge and refines lamp pools. Peak 861 draws versus 813 before verge dressing (accelerated diagnostic only). Both iterations match M3 digests. Next remove the spherical orange explosions and add visible recoil and damage states.

## M5 • battle feedback

After 0209f45, added recoil, damped hull response and tread offsets, reversible depot damage, destruction shells, drifting pooled plumes, limited flashes, burn marks and two DSP effects through the existing Effects pool. weight and weight-low at 8x match all six before digests. Inspected the strike and shed inspection shots. Army test originally failed at 154 live mobile units. Extended flank platoons and shortened their patrols, then passed the full combat window test. Twilight Frost run on the earlier driver reached tick 12000 in 604.06 seconds with seven AI still active. Next run uncapped benchmarks and export isolation checks.

## M6 • verification tooling

After 2831099, ran six sequential uncapped benchmarks without video or screenshots. Clean extraction and additional parser and supply-to-tank tests passed (132 total). Actual menu signals deployed both factions. The real macOS and Windows release presets exported and assembly scans found no driver. Forced short headless quits warned about welcome and music audio streams in use on both maps. Found three missed shot times by validating the frame metadata instead of trusting the six PNGs. One early Twin Rivers run, art2 and before are diagnostic only. Pause world stepping while awaiting post-draw and fail on tick mismatch. Rebuild 4482bc7 with only this capture fix to replace before. The compare.py gate checks actual tick, files, command log and digests. Next verify recorded play, transitions and export on host.

A headless launch reported a 64 × 64 dummy viewport. The driver correctly rejected it but tried to disconnect a draw hook before registration. Guard the cleanup by the recording clock. The headless gallery, which needs no capture surface, loaded coalition/bulwark.glb successfully with the staged variant removed.

F8 handoff worked at 5, 64 and 84 seconds. First orders check correctly failed when the normal HUD blocked the projected destination. Switched to visible targets and added explicit click preconditions. The player run selected Bulwark #25 and verified destinations (56,51) at tick 342 and (66,47) at tick 402. Directed film completed with sound. Frame timestamps revealed dropouts during viewport recording, so also capture fixed-step gameplay with Godot's movie writer for smooth inspection.
