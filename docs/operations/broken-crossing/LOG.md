# Operation Broken Crossing development ledger

Development started on `codex/operation-broken-crossing`. Base 82fa6b791d02001cfd2233958292e47f22c10bb4 verified against origin/main and ls-remote on 30 December 2026. The [desktop prerelease](https://github.com/xeeeo/overmatch/releases/tag/v0.1.0-alpha.1) was built from 8115803. See [the review list](OPEN.md) for remaining checks.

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

## Review • 30 December 2026

Code through 6c0b8d6, standalone node test and instructions at 0f2c285. A fresh archive built without warnings, imported, passed 132/132 .NET tests and all 12 lifecycle assertions. The latter check repair, death, rebuilding, sale, fog re-entry and salvage against live Godot nodes with isolated damage fixtures. Twin Rivers reproduced the control table and completed the six-minute graphical smoke test. Ten menu returns each settled at 39 nodes and zero orphans. Both release presets exported with no driver in the game assemblies. Metal release launched with the development options ignored. Windows runtime remains untested.

The corrected M3 capture and both 1080p showcase captures match all command and checkpoint files at ticks 100, 460, 700, 980, 1320, 1700. Low, high, ten cycles and three battle benchmarks agree. Army runs agree at their single checkpoint and across the order stream. Use the fixed-step clip for inspection. The live recorder sometimes stalls as long as 7.91 s. The live handoff clip uses automated inputs, with 276 ms maximum capture interval. Some direct exits logged resources in use at shutdown.

On Medium, 11 of 27 matches completed within 20 minutes. At 45 minutes 22 completed, including all six Coalition–Directorate games. The five timeouts involve Network. The Directorate vs Network seed 1 timeline has two idle harvesters but no Network base or army at minute 44. This calls for AI cleanup investigation before extrapolating balance. No global rules changed. Replay with `dotnet run --project tools/harness -c Release -- --timeline directorate,network,broken_crossing,1 --minutes 45`.

### Performance

Six 1× runs at 2831099, windowed native 1920 × 1080, Metal Forward+, high 2× MSAA on the M5 above. Post-draw CPU wall time with V-sync and cap off, no readback. Seconds 15–85 for battle and 15–76 for army. The earlier M1 Frost stress test is separate. Some background builds overlapped the series. No comparable cold-start or GPU-only timer.

|Run|Frames|Wall s|Mean FPS|p50 ms|p95 ms|p99 ms|Peak ms|>50 ms|Active|Visible|Draws|Objects|MiB¹|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|battle1|15259|71.00|214.93|4.42|4.88|11.08|1079.78|1|7–11|0–7|602–780|1888–2092|64.5–66.3|
|battle2|12766|70.23|181.78|4.85|7.13|8.24|334.14|1|7–11|0–7|602–782|1888–2094|64.2–66.0|
|battle3|11709|70.05|167.15|5.58|7.41|8.22|55.08|1|7–11|0–7|602–778|1888–2090|64.2–65.9|
|army1|10270|61.40|167.27|5.61|6.78|13.56|336.38|3|257–299|16–61|1190–5063|6078–11330|84.5–88.0|
|army2|8887|61.33|144.90|6.66|7.94|14.60|316.56|3|257–299|16–61|1190–5063|6078–11330|84.8–88.6|
|army3|7734|61.45|125.86|7.27|11.86|16.50|363.26|3|257–299|16–61|1190–5063|6078–11329|84.4–88.5|
|frost|76513|603.94|126.69|6.87|16.89|28.43|1019.03|44|8–227|0–33|182–794|1313–2415|61.9–126.4|

¹ Godot static memory, excluding GPU allocations. The object column counts rendered objects. Detailed ranges, including primitives and AI counts, and hitch ticks are in measurements.json.

Each measured battle and army run cleared the 60 FPS mean and 20 ms p95 targets. Outliers remain important. All army runs hitch at the mass-order ticks 481, 721, 961. Separate simulation profiling found 60, 48, 11 flow fields built on those ticks. Battle hitches occurred at different ticks and have no confirmed cause. Keep navigation and world timing unchanged pending a separate profiling pass. Frost reached 600 simulation seconds with seven active opponents, 44 hitches and no interactive response measurement.

Review the paired images and footage in the external review folder. The result is stylised. Water glints are procedural, the crowns and edges remain angular, track motion cycles a mesh offset and there is no dedicated rotor wash. The near house partly obscures the strike from the specified pose. Subjective sound balance and art approval remain open. Next local check from the feature root is `python3 tools/obc/run.py "$(mktemp -d)/showcase"`. Press F8 for an interactive inspection. No branch has been merged or published.

## Second visual pass • combustion and visibility

Starting at bcabd36, compared the previous native captures to v1 at 8×. The damage code still emitted sphere particles. Replaced those on this map and the stacked death flashes with bounded depth-clipped 3D density integration, fed by a repeatable 32³ noise texture. Active plumes follow damage, repair, death, sight and replacement. Removed the torus on this map. Kept small transients and scorches. Fog now feathers onto terrain with a 12-sample spatial filter. Entity sight, simulation radii and minimap stay unchanged. v1 matched all six state digests. The first backlight blew out the wet road and flames. Rotate the key, cool the smoke and reduce flame energy for the next captures. Fast captures exaggerate persistence relative to combat.

## Second visual pass • landscape and models

v2 replaced spherical foliage with shared leaf and grass geometry, branch structure and animated wind. Added bridge lights, dormers, window details, plant boxes, a factory ladder, skirts and turret fittings. Blender's first expanded Bulwark was 5252 triangles. Simplifying hidden tread faces and wheel cylinders brought the audited whole model to 4860 against a new 5000 full-model cap. v3 moved a tree out of the artillery sightline and introduced slate, stone, vehicle wear, charred metal, puddles and view-dependent road glints. v4 toned down the mottling, added lantern housings and additive glow, flowers, a loading apron and banded wooden supply crates. The same six digests and all orders still match bcabd36 on all four runs. Keep the fog overlay separate from all detection, AI and unit rules.

## Formation spikes

The earlier army profile identified 60, 48 and 11 whole-grid searches on ticks 481, 721 and 961. Prepare independent field misses in bounded parallel batches before movement. All workers finish before target lookup or mutation. Grid reads only, same Dijkstra method, serial entity traversal and LRU insertion. Leave small groups and the large-map cell budget alone. A 72-tank differential test passed at every tick through four orders and a grid edit. Use Fields.BuildWorkers=1 for serial diagnosis. Next verify real-time behaviour against the original army and command streams.

## Stalled matches

Network harvesters are also builders and can keep a side alive. A non-harassing AI ran out of building targets, leaving two idle workers. Added a fallback after first-wave time when no target structure remains. Idle forces attack-move to known supply sites, respecting sight for acquisition. This can affect late AI behaviour on any map with supply piles. No reveal, forced victory, stat or faction edits. The isolated hidden-worker test passed. The same 27 Medium matches at 45 minutes went from 22 to 23 finishes. Directorate vs Network seed 1 now ends at 28.2 minutes. The other four timeouts are still open.

## Fog cost and capture

v4 battle1 and battle2 averaged 122.35 and 118.02 FPS. v5 computes a separable 9×9 shroud mask on vision updates, retains the exact mask in red, and substitutes a simple crown only for the shadow pass. Smaller batches reduce off-screen geometry. Dense grasses and finer tree silhouettes remain in the colour pass. Inspected the ambush and collapse at native resolution. The damage and road remain legible through the fog edge. The recorder hands a single copied image at a time to a JPEG worker, avoids post-stall bursts and lets the mixer drain before the automated recording exits. Next run a live recording and final uncapped samples.

## Second pass verification • c68b77a

134 tests passed. The separate Godot lifecycle check now includes six new assertions for smoke, flame, pooling, visibility and extinguishing. All 18 passed. Both prior high and low and all camera iterations matched the reference at each tick. Using the same Metal setup described above, the following iteration series records the change in performance. Battle1 is 93b9aef. Battle2 and the first two army runs use 04edf71. Battle3 and army3 are the final c68b77a gameplay build. Some CPU tests overlapped early samples.

|Run|Frames|Wall s|Mean FPS|p50 ms|p95 ms|p99 ms|Peak ms|>50 ms|Active|Visible|Draws|Objects|MiB¹|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|battle1|8571|70.06|122.35|8.28|9.13|10.23|36.00|0|7–11|0–7|369–526|1471–1717|65.9–67.3|
|battle2|8268|70.05|118.02|8.42|9.48|15.24|48.47|0|7–11|0–7|369–526|1471–1717|65.9–67.3|
|battle3|9308|70.05|132.87|7.42|8.30|10.26|36.13|0|7–11|0–7|394–580|1496–1771|66.8–68.1|
|army1|6387|61.05|104.62|9.09|10.73|12.35|121.47|3|257–299|16–61|578–954|2396–5921|83.5–87.9|
|army2|5696|61.05|93.30|10.42|11.93|14.69|109.81|3|257–299|16–61|578–958|2396–5923|83.1–87.5|
|army3|5952|61.04|97.50|9.85|11.75|13.02|111.16|3|257–299|16–61|632–1010|2450–5977|84.0–88.7|

¹ Godot static memory, excluding GPU allocations. The object column counts rendered objects. Detailed ranges, including primitives and AI counts, and hitch ticks are in measurements.json.

The final pairs stay over 60 FPS and under 20 ms p95. Average throughput is lower than in the first visual milestone. The army peaks at ticks 481, 721, 961 came down to 68.59, 111.16 and 67.37 ms in army3. All 90 seconds of combat events are identical to the original run. In the real-time clip the remaining six 0.24–0.44 s gaps all corresponded to PNG checkpoint writes. Keep readback on the exact tick and hand the detached image to a bounded background writer. Await the write before declaring success.

Recorder 21a45bc completed the 1× scenario with 2,681 input frames and a maximum gap of 72.4 ms. All six checkpoint ticks and the complete event log matched the first pass. In the takeover run, 887 frames had a maximum gap of 65.2 ms. Selecting 25 units and sending orders at ticks 341 and 401 changed the observed destinations at ticks 342 and 402. Both runs completed without engine warnings. Blocking the first PNG destination produced a failed run with the correct filename and exit code 1. Both release presets from the clean c68b77a archive passed assembly isolation checks. Windows runtime behaviour is unverified.

Open Broken-Crossing-Review/second/compare.html in the local review folder for the six paired shots, development iterations, low preset, real-time footage and measurements.

## Third pass • 30 December 2026

Compare with 973d982. Keep this a scene test. Retain the handover's map cells, orders, camera positions and sight radii. First benchmark invalidated by a viewport resize. On repeat, half-cell scheduling buckets plus a shared navigation graph cut the previous 111 ms maximum to 76.4 ms but still left two >50 ms spikes. Advancing each Dijkstra search only as far as the sampled cells reduced the worst frame to 40.3 ms in the next diagnostic run with new bridge geometry and wreck handling. Event logs were byte-identical. Motion still runs serially. A grid snapshot retains five bytes per cell in the revised implementation. Pending searches retain their original topology after construction. The original complete heap solver remains the single-worker reference. All 135 tests passed including direct comparison of all costs and directions on randomized terrain for every locomotor and the 72-unit order test. Final timings follow separately.

v1 • Cut the channel 1.83 cells below the playable plane. Six bearings on the two banks plus intermediate pier pairs, ribbed girders, beams, parapets and coping model the three crossings. Keep the existing ground mask and camera. At 23 s the live Bulwarks now have separate silhouettes. I fitted the hull to its contact diameter and retire a visible wreck on vehicle overrun, retaining any scorch and salvage. No movement, targeting or armour edits. The first render exposed a row of boulders breaking through the asphalt at each seam. Exclude both the deck and a small margin from riprap placement.

v2 • Staged three original GLBs in Blender. The 2,120-triangle inn has a projecting upper floor and awnings, the 1,136-triangle lodge has shutters and a pitched dormer and the 1,908-triangle mill has a sawtooth roof and kiln stack. All fit the original selection footprints. Recon still exposes the battery between buildings. Both captures matched all six previous checkpoints and orders.

v3–v4 • Separate the fast fuel jets from slower advected smoke, roll smaller eddies through larger ones, shade cooler edges and scatter warm light at the base. A soft boundary avoids clipping windblown smoke into a rectangular edge. A pool of up to three unshadowed lights brightens nearby armour and wet ground on high. Flame, smoke and flash lifetimes are still cosmetic. Switched to 26 samples on high and 12 on low. Added secondary forks, three-leaf sprays with lobed edges, rock facets and wet waterlines. Added walks, gateposts and low walls. In the supplementary camera study the foreground tree hides the leader at 18 seconds and the utility wires have small breaks at the joints. The flagstones look too clean.

v5 • Fitted each wire to the exact endpoints of the sag curve, moved the poles off the paths, weathered the stone courses, narrowed the paving and cut back the nearest canopy. The extra eleven views in details.json inspect the same command stream with different cameras. Both camera studies and all five iterations kept the same combat events. The view from the river still compresses silhouettes at first contact. Vehicle contact resolution, arrival slots and the scenario remain unchanged. Other factions' old models remain conspicuous at inspection zoom.

The new lifecycle test initially tried to use a Technical both for wreck clearance and for later collection. Its salvage radius is larger than the wreck clearance radius, so the crate was already collected. Corrected the fixture by sending a non-salvaging Dozer through first. The separate Technical now demonstrates collection afterwards. The disposable game tree passed all 31 assertions, including the five imported garrison variants, all decks, firelight retirement and both salvage transitions.

After v5 the three 257–299-unit runs peaked at 29.99, 31.68 and 28.73 ms with no frames over 50 ms. The smaller 1× battle revealed a different stall. All three peaked on the last four-tank order at tick 1541 (44.02, 65.57, 43.56 ms). With fewer than eight misses in a small match, no graph had been prepared and four whole-grid heap searches still ran on one frame. Use the same shared snapshot for individual misses on small maps, with no parallel dispatch for small groups. Keep the large-grid budget and single-worker reference. Expanded direct equivalence testing to a four-tank group. All 136 tests passed. The first series is retained separately for comparison.

Final third-pass timing on 2b2d46d (same Metal settings, separate warm-up, three alternating samples per workload). No frames over 50 ms across the six measured windows. The intervals covering the last four-tank order fell to 12.80, 13.62 and 13.92 ms. Every order and event log matched the previous pass in equivalent scenarios. The lowest observed mean was 71.51 FPS. The previous pass had higher throughput, and the consecutive repeats varied even with the same scene. Exact causes of that drift have not been isolated. Both release exports passed development-code isolation and the clean headless fixture passed all 31 assertions. The prior 973d982 source was built separately for the eleven extra views. Footage predates the last solver-only change. Hold this revision as a comparison point for the broader roster and maps.
|Run|Frames|Wall s|Mean FPS|p50 ms|p95 ms|p99 ms|Peak ms|>50 ms|Active|Visible|Draws|Objects|MiB¹|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|battle1|7643|70.05|109.11|9.01|10.68|11.25|37.51|0|7–11|0–7|363–651|1456–1815|68.4–69.8|
|battle2|6500|70.05|92.79|10.39|13.08|13.90|38.59|0|7–11|0–7|363–651|1456–1815|68.8–70.2|
|battle3|6213|70.06|88.68|11.42|12.41|13.53|28.81|0|7–11|0–7|363–651|1456–1815|68.8–70.1|
|army1|5261|61.06|86.16|11.35|13.30|15.47|33.64|0|257–299|16–61|703–986|2494–4027|85.6–90.1|
|army2|4366|61.06|71.51|13.90|15.58|17.72|31.12|0|257–299|16–61|703–982|2494–4023|85.7–91.3|
|army3|4705|61.06|77.06|12.79|14.51|15.52|31.92|0|257–299|16–61|703–982|2494–4023|85.7–91.3|

¹ Godot static memory, excluding GPU allocations. The object column counts rendered objects. Detailed ranges, including primitives and AI counts, and hitch ticks are in measurements.json.


### Roster expansion • unit geometry and surfaces

- Rebuilt 41 unit GLBs through the faction generators. The 42nd unit uses the existing articulated crossing Bulwark across maps, including the gallery and benchmark. Retained team material overrides, the authored pivots and the sim footprints. Kestrel’s tail rotor turns in its vertical plane. All rotors use elapsed time.
- Rendered three material studies, then full detail and turned galleries. Moved and softened the plate scoring after the helmet grid stood out. Added physical cab trim, stowage, lights, canopy frames, intakes, infantry kit and launcher details. Several models share family parts. These are incremental improvements across the catalogue.
- Regenerate with `blender -b --factory-startup --python-exit-code 1 -P tools/blender/build_roster.py -- /tmp/roster`. Compare that tree with game/assets/models before copying. The existing audit found 85 GLBs, 197,278 triangles, zero errors and zero bounds notes. A separate comparison against b0cd321 for the staged 41 found zero errors or bounds notes.
- Native Apple M5, Forward+ 1600×1000 4× MSAA, 120 units and 12 buildings, 60 warmup and 180 sampled frames. One short art-only sample went from 519.75 FPS and 2.794 ms wall p95 to 519.02 FPS and 2.464 ms. Match costs measured separately.

### Battlefield expansion • terrain and map review

- Captured all eight maps before editing and again with the new terrain. A high frequency repeating pattern was visible in grass and snow. Changed the noise function, added domain distortion, varied the ridge profiles and applied stratified rock with frost by slope. The third sweep included five maps. A fourth study checked lamp pools and ice, followed by two fog checks.
- The seven ordinary maps share terrain-aware verge clumps, conifers or deciduous cover, water-side riprap and lights, settlement variants, warm pools, crates and a sun/sky palette per map. Merged road widths come from the resolved grid, with worn paint, rain, shoulder and tread treatment. Crossing keeps its recessed river and bridge mesh. High quality uses the feathered presentation mask across maps. Simulation vision is unchanged.
- Added F7 and F8 in the isolated terrain fixture, centred the two added cameras, spaced the three static review units and shared production lighting with the fixture. Added tools/art/capture_roster.py. The two new camera positions differ from the initial sweep. Review fixtures are frozen and normally reveal terrain.

### Battlefield expansion • damage effects

- Migrated the seven ordinary maps from spherical damage particles to the same capped 3D smoke and flame volumes, debris, flashes and scorch pools. Retained the incoming superweapon cue as a ground ring. Scaled muzzle offsets by hull radius and kept the distinctive depot ruin local to Broken Crossing.
- Extended the Godot lifecycle fixture by 28 checks. Each additional map instantiates an articulated Bulwark and checks hidden, visible and repaired damage. Dry Plain also exercises the smaller low-quality pool. All 59 checks passed, along with 136 Release simulation tests. The test scene is external to the runtime project.

### Development driver • column study and map coverage

- Preserved the standard showcase commands, exposed a separate column.json and extended the editor-only manifest list to all eight map IDs. skirmishes.py runs the ordinary seven at 4×. All fourteen quality checks completed with two matching checkpoints and identical event logs per map. Several initial short runs retained an AudioStreamWAV when the process quit. Letting the mixer finish after freeing the match removed the warning on repeat. The movie writer now accounts for the wait before the first image.
- The first convoy trial missed the shed timing. Swept straight and staggered legal destinations, then centred waypoints to avoid turning sideways near the goal. Four-cell spacing on the opening road, with a three-cell lateral stagger for the attack, kept all eight beats. At 5, 23, 35 and 85 seconds the nearest Bulwark centres were 4.00, 2.20, 3.58 and 5.00 cells apart. In the group-order control they were 2.64, 2.20, 2.20 and 2.20. The column still compresses during contact. No special spacing applies to ordinary skirmish orders. The shed collapsed at 42.75 seconds in the new fixture.
- Full-match timings below use 451c34f. Subsequent driver changes affect the development tools only. The original showcase still matched the recorded six checkpoints and all commands and events after adding the column.

### Validation • roster, maps and convoy

The timed revision was 451c34f with the driver then in place. The final recordings use 90faa0e. Standard battle results are from seconds 15–85. Army results are from seconds 15–76. The 1× Apple M5 runs use 1920 × 1080 Metal Forward+, High and 2× MSAA, V-sync off and no recording or image readback. The stopwatch measures intervals at FramePostDraw, including the development harness. It cannot attribute a peak to the GPU or to shader compilation.

|Run|Frames|Wall s|Mean FPS|p50 ms|p95 ms|p99 ms|Peak ms|>50 ms|Active|Visible|Draws|Objects|MiB¹|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|battle1|8140|70.05|116.20|8.70|9.60|10.72|33.47|0|7–11|0–7|365–652|1463–1816|68.4–69.7|
|battle2|7213|70.05|102.97|9.84|10.68|10.90|39.42|0|7–11|0–7|365–652|1463–1816|68.4–69.7|
|battle3|6981|70.06|99.64|10.00|11.10|12.39|39.79|0|7–11|0–7|365–652|1463–1816|68.4–69.7|
|army1|6319|61.05|103.50|9.55|10.11|10.49|34.97|0|257–299|16–61|704–985|2495–4026|85.6–90.3|
|army2|5651|61.06|92.55|10.70|11.47|12.25|24.44|0|257–299|16–61|704–983|2495–4024|86.2–90.1|
|army3|5397|61.06|88.39|11.23|11.97|12.23|32.81|0|257–299|16–61|704–983|2495–4024|86.2–89.9|
|frost|76663|599.74|127.83|7.36|8.65|26.35|65.22|2|8–227|0–33|334–728|1445–2166|80.4–103.1|

¹ Godot static memory, excluding GPU allocations. The object column counts rendered objects. Detailed ranges, including primitives and AI counts, and hitch ticks are in measurements.json.

All six two-player runs met 60 FPS mean and 20 ms p95. The army peaks align with the checkpoint at tick 460. The observed correlation does not establish the cause. All seven Frost opponents remained active through tick 12,000, with 600.14 seconds wall time. The first interval starts after presentation, so the CSV spans 599.74 seconds. Frost had two frames above 50 ms, at ticks 18 and 100. The remaining peak after five seconds was 40.31 ms. Its camera stayed at the local base.

The original order sequence, authority checkpoints and events matched on the previous and expanded builds. The same held for army, Twin Rivers, Frost and the eleven detail cameras. Comparing the column with its own 4× accelerated study matched all 13 checkpoints. The corrected F8 recording selected tank 25 at tick 326 and applied the two requested destinations at ticks 342 and 402. The manual session ran through tick 601. The paired high and low base openings cover the first 12 seconds of the other seven maps.

The first gameplay recording had a half-second stream duration mismatch. The editor writer now covers the wait for the initial rendered frame with that first image. Only newly recorded clips are in the package. See the external roster review for native PNGs, before and after views, logs, videos and timing CSVs.

A clean archive of 90faa0e built and imported, exported for Windows x86-64 and macOS arm64 and x86-64, and passed the driver exclusion check in all three release assemblies. The isolated lifecycle scene passed all 59 assertions again. No Windows gameplay run was performed. The H.264 and AAC tracks in all three clips differ by less than 0.04 seconds in reported duration.

## iPad feasibility and manifest regression

The Mac has Xcode 27.2, the iPhoneOS SDK and Godot 4.7.2 Mono templates. Its .NET workload list was empty. Godot's own NativeAOT path restored the RID packs and produced a native arm64 library without a system workload installation. Replaced runtime JSON reflection with generated metadata for the eight definition families and armour. Exported an iPad-only project and built it unsigned with xcodebuild. No device install or signing. The initial test run found a stale rejection of Plain after expanding the manifest list. The test now accepts Plain, checks its actual boundary and rejects an unknown map. All 136 Release tests passed after this correction.

### Touch and native export

Added tablet-only gesture routing and controls with explicit cancellation and a mobile rendering preset. Tested via Godot Mobile on the M5 at 1366 × 1024, with injected screen events and the emulated mouse pair for the HUD card. The first movement test aimed into the lower console after zooming. Moved both test points into the playing field and now check both against the actual UI. Verified selecting the dozer, cancellation, pinch and pan without orders, drag selection, movement, power plant card and drag placement, and pause. No physical touch or iPad frame measurements. The installed template labels its simulator slice universal but lipo found x86_64 only in both debug and release libgodot.a. The ARM64-only iOS 27 runtime cannot link this combination. The device library is arm64.

The release build from f0fe342 passed the device family, landscape, native entry point, framework linkage, ICU data and pack checks. An additional 1210 × 834 desktop preview passed the same touch checks as 1366 × 1024. The standalone desktop menu smoke test exited while the mixer retained the ambient and welcome streams. After freeing the fixture and allowing the same 180 ms teardown interval used by the scenario driver, both factions deployed without verbose leak diagnostics. Added the Godot-generated UID for TouchOrders. See [iPad notes](../../../tools/ipad/README.md).

## Multiplayer design experiment

Kept the experiment out of the shipping game. See [network design and reproduction](../../design/04-multiplayer.md). Two TCP clients received separate views of the same 240-tick Broken Crossing fight. Both normal and delayed runs matched their own final host replay digest. A 180 ms delay to one input changed its execution tick from 1 to 4. The other seat stayed at tick 1. Neither trial is a WAN benchmark. The review generator verified all 484 received perspectives. Six new regression tests cover visibility, stealth, slot binding, invalid input, rate limits, fog round-trip and framing. All 142 Release tests passed. Private lobby, human controls, network rendering and physical device testing remain open.

## LAN transport and player views

Added an isolated, invitation-based TCP link using SslStream, per-session certificates, bounded queues and a private IPv4 bind address. Added a filtered presentation snapshot and separate World replica that rejects Step and Submit. Preserved the original simulation command types with an explicit wire allowlist and slot checks. A two-peer loopback test refused mismatched content, admitted the next guest, and exchanged a command and a snapshot with a rejection event. All 144 Release tests passed. At this point the connection is independent of the game UI.

### Desktop lobby and match integration

Connected the title screen, private invitation, battlefield schematic, faction selectors and ready state to the LAN link. A readiness reset in the first paired test required waiting for the guest's actual acknowledged selection. The next run deployed two human slots without AI. Two separate Forward+ processes connected on loopback, selected their respective HQs, queued and cancelled builders for a full refund, selected and moved their own builders, placed a Power Plant and a Reactor, checked build progress, left the menu open while time advanced, and tested host departure. The guest reached the link-closed overlay. Both processes exited successfully with 34 host and 32 guest pass markers, including final completion markers. The host owns the only ticking World. Both clients render seat-specific projections.

### Alternate battlefield and outcomes

Added confirmed surrender for a two-player match and made the authority decide the winner. The guest received a defeat and the host received a victory in the paired alternate test. Used Dry Plain with Network and Coalition on this Mac's private IPv4 interface. The driver needed to release an obsolete map selector after the lobby rebuilt, and keep a movement click above the guest's console. Both sides then built through completion, reached the result overlay at the same winner and returned to the main menu with 40 pass markers each. This exercised two game processes on one computer. A second physical machine has not been tested.

### LAN release checks and handoff

Verified opening headquarters production, cash, occupancy, seat ownership and concealed opponents across all 72 map and faction combinations. Added reveal and loss of stealth contacts plus an attack-move fight through annihilation with both replicas receiving combat events, loss counts and the same winner. All 147 Release tests and 59 Godot fixture checks passed. The final paired Broken Crossing run passed 36 host and 34 guest checks.

Exported macOS universal and Windows x64 from ab3d4ad. Both passed the export layout checks. The Mac app passed deep signature verification. Two headless Mac QA exports with a scripted startup scene joined and advanced both clocks past two seconds. Their ARM64 game and simulation assemblies matched the normal Mac export byte for byte. A forced headless exit of the title screen retained two audio streams in verbose diagnostics. Normal paired shutdown was clean.

See [LAN setup and test commands](LAN.md). Physical two-computer play, Windows execution and large-army network performance remain unverified. The iPad build remains separate.

### iPad LAN guest

Enabled LAN Skirmish in the tablet menu with a dedicated join screen and an explicit Paste action. A development launch can supply a one-time invitation through the process environment. The player confirms Join. Added the local network usage description to the iPad project generator and retained the existing desktop authority, packet format and touch controls. Desktop compile passed with no warnings. Xcode sees a paired iPad over USB with Developer Mode and a matching existing profile.

### Wired launch and first device diagnosis

Built fa8aaa5 for ARM64. The existing wildcard profile is Xcode-managed, so automatic local signing succeeded after manual selection failed. Verified the signature, installed via USB and confirmed the invitation appeared on a physical iPad Pro. The first Wi-Fi attempt timed out. Added explicit IPv4 sockets, separate connection and verification deadlines, visible connection phases and tablet interface addresses.

Added the paired launch helper and tablet test mode. The initial two-window capture stalled while obscured. Forced drawing and locating the real production and refund buttons fixed occlusion and resizing assumptions. The headless paired test with tablet gestures passed both seats, including host departure. All 147 Release tests passed.

### Physical LAN trial and startup pacing

Both players joined over Wi-Fi and marked ready on Broken Crossing. A deployment reached the physical iPad, then closed with an invalid-data message around one second. That message also covered a full receive queue, which could happen while the iPad draws the battlefield for the first time.

Protocol 2 waits when the host is 12 ticks ahead of the last frame the guest applied. The guest acknowledges on the main thread. The host discards elapsed wall time while waiting and resumes with the next simulation tick. Separately identified queue overflow in the connection UI. A 4.5-second injected presentation stall held the host at tick 14 and resumed the game through production, movement, construction and host departure (35 host and 32 guest checks). All 148 Release tests passed. The Dry Plain tablet test now centres the camera if its construction point falls behind the HUD.

### Verified Mac to iPad play

Signed and installed d29099a with the existing local Xcode profile. Used the paired launch helper to start a Mac host and prefill the invitation over USB. Gameplay ran over the Wi-Fi LAN on Broken Crossing, Coalition against Directorate. The host received guest presentation acknowledgements through tick 1202. Physical iPad captures at 00:07, 00:22 and 01:05 show a selected builder, reactor construction, vehicle production, completed reactors and barracks research. The new run passed the prior disconnect point. The first failure's precise cause was not instrumented in that build.

The Mac game's TCP counters over 15 one-second intervals increased by 495,789 bytes sent and 10,933 received (about 33.1 and 0.73 kB/s). The retransmit counter increased by 39,096 bytes. This is one opening economy sample, not a throughput limit or a packet-loss estimate. Large battles, thermal behaviour, Windows execution and a full physical match to victory remain to be checked. This device supported screenshots but declined the developer screen recording command.

The same protocol passed the desktop host departure run, Dry Plain tablet guest through guest surrender, the injected stall run, 148 Release tests and 59 lifecycle checks. Mac universal and Windows x64 exports passed layout and ZIP checks. The Mac app passed deep signature verification.

### Mid-match visibility comparison

At 14:48 both physical devices showed the same west approach. The iPad had 17 Directorate units selected. The Mac showed the empty plots under explored fog and no red contacts. The blue force was still near its base. Being on the home bank confers no sight in the simulation. Losing the buildings was a separate issue. LAN replicas discarded structures as soon as the host stopped sending them.

Kept the last local sighting of explored non-stealth structures for the battlefield and radar. The cache is outside live entities, picking, targeting and placement occupancy. It expires on renewed sight and never receives hidden updates. The focused test verified frozen HP, hidden demolition, re-scouting and mobile contact removal. Game build passed. No change to the active processes.

### Occupied civilian buildings

An occupied civilian building now has a combat side until the last occupant exits or dies. Its legal owner remains neutral. Direct orders and automatic fire recognise enemy garrisons, friendly troops cannot be targeted and opposing infantry cannot walk in. An inspected friendly garrison offers evacuation. Only the side holding a visible building is added to the LAN snapshot. Enemy occupant identities remain concealed. This requires matching protocol 3 clients in the next test. All 151 Release tests passed including direct and automatic targeting and evacuation.

### Interrupted construction

A selected builder now prioritises a tapped, clicked or right-clicked friendly foundation for assistance. Clear selection first to inspect or cancel the foundation. An assist discards stale chase and movement state. Both sides of a headless Dry Plain LAN match stopped work, confirmed a pause, resumed the same site without a second payment and built through completion. Guest surrender resolved with 39 host and 42 tablet guest pass markers. All 151 Release tests passed.

### Opt-in frame measurements

The running Mac and tablet confirmed the same clock in paired captures at 14:48, 16:42 and 19:29. The existing game can report tick confirmations but cannot recover past iPad frame timings. Added local per-device timing, sight-limited counts and tick-rate samples behind the development launcher's --metrics switch. In a separate headless trial the guest measured a 4513 ms worst frame for a 4500 ms injected stall. Both peers resumed, passed construction interruption checks and finished the departure test.

### Bridge visibility regression

Increased the weight of exact visibility in the river fog shader without changing sight ranges, stealth or combat balance. In a separate scripted skirmish a Bulwark spotted an enemy Vanguard and attacked an occupied house via the viewport. Withdrawal removed the enemy tank, health bar and live occupancy marker, while retaining the non-targetable building. Hidden demolition was not exposed until the scout returned. The regression passed headlessly and with a rendered Metal host and tablet-mode guest. Captures are in the local review folder under ipad-lan/watch/render1.

### Frame timing during a guest pause

The first metrics trial counted a host simulation wait as a four-second render hitch. Moved sampling outside the network update so a paused simulation still counts every host process frame. In the repeated headless loopback trial the guest recorded a 4,550 ms interval for a 4,500 ms injected pause. The host recorded 293 frames over 5.03 seconds, 97 ms worst interval and 4.37 simulation ticks per second during the slowdown. The host and guest passed 40 and 37 checks respectively. These are diagnostic test results, not physical iPad performance numbers.

### Physical LAN comparison and staged retest

Four Mac and iPad Pro screenshot pairs showed the same displayed match second. At 14:48 the iPad had 17 units selected on the western approach outside current blue sight. The explored road looked too clear on the Mac, and the missing neutral houses made the difference more confusing. At 16:42, 19:29 and 23:50 the shared encounters lined up, including a 16-unit selection in the attack on the west base. These selections do not establish the total unit count.

The physical match used protocol 2. The Mac logged six waits in three groups near 06:34, 12:40 and 19:27. The iPad subsequently confirmed tick 30,400 (25:20). The Mac host exited with status 0 and no logged link closure. Outbound Mac TCP traffic averaged 83.8 kB/s between 17:53:07 and 18:06:42 local time, peaking at 111.9 kB/s over a sampled interval of about nine seconds. No iPad frame timings were available to determine what caused the waits. Paired screens and samples are in the local review folder under ipad-lan/watch/Match-review.html.

Revision 4b5afe1 produced the matching protocol 3 desktop packages in ipad-lan/v3-ready and signed iPad app in ipad-lan/device5. Both Apple signatures verified. All 151 simulation tests, 59 lifecycle checks and 44 host and 38 tablet guest visibility checks passed. The staged revision still needs a physical retest with --metrics on both devices. It was not installed over the ongoing match.

### Friendly garrisons on desktop and touch

A neutral house has no owner-only LAN record. Reconstruct its friendly roster from the local soldiers’ container IDs on every received frame. A badge now reports the count and capacity, including for owned bunkers and transports. Tunnels show the shared pool. Inspect the occupied house and use the Evacuate command card or V. On touch, tap to inspect or hold with infantry selected to send more in. Opponents see the garrison flag without a passenger count.

All 151 Release tests passed. The paired visibility trial passed 46 host and 42 tablet guest checks. The guest tapped a house with another unit selected, found two occupants and used the evacuation card. Both simulations confirmed both soldiers outside.

### Strike targeting and simultaneous warnings

Replaced the fixed three-cell superweapon effect with map-projected power previews, visible radar rings and countdowns. The renderer uses the simulation’s impact tick calculation and each power’s actual radius. Friendly support orders stay private. Superweapon launches use the existing public warning. Touch previews track one finger until release. A second finger cancels aiming for that gesture. The garrison badge is also a picking target.

The first rendered barrage and orbital strike at the same point obscured each other’s labels. A second pass exposed a zero-width overlay control. Using the viewport width and stacking labels clear of the impact point corrected both. The third Metal tablet-mode guest and headless host passed 62 and 53 checks. After adding an explicit wait for the test uplink to reach the host view, the two mouse clients passed 55 host and 51 guest checks. All 151 Release simulation tests passed. No changes to strike damage, timing, gameplay sight or wire protocol. Physical tablet verification is pending.

### Tablet graphics baseline

Added an opt-in offline profile comparison for the signed iPad app and the editor. The fixed Broken Crossing view has 24 tanks, a helicopter, two starting forces and the same camera. Compare a static position, an inspection shot and 5.5 seconds of combat. Frame measurements exclude screenshots and scene loading. A first high-resolution Mac check advanced all 110 combat ticks. The trial is isolated from LAN and saves no preferences.

### Contact and selection pass

The mobile renderer lacks the Forward+ screen-space ambient occlusion pass. Added one shared ground-contact batch using the visible views and their interpolated poses. No hidden enemies or passenger positions are submitted. The badge for a selected unit now uses a derivative-filtered stroke on a shared plane. It no longer casts a torus shadow. Fixed selection made before the first view was created. At 2732 × 1994 the Mac Metal mobile preview drew 167 calls in the 90% bridge pass, including one selected ring and one shadow batch, up from 165 without either. The physical iPad accepted the test build but required unlock for launch.

### Tablet presets and surface filtering

Separated tablet scenery quality from the anti-aliasing setting. Added Performance (75%, no MSAA), Balanced (90%, 2× MSAA) and Quality (100%, 2× MSAA). Keep existing custom resolution and MSAA choices. The Balanced pass preserves the bridge spots, gardens and tree locations, reducing the number of small leaves per tuft and limiting simultaneous fire lights and volume samples. Filtered high-frequency paint, leaf, water, armour and roof details according to projected pixel size. The tablet controls test passed 18 checks including all three preset switches.

The original on-device comparison on the 12.9-inch iPad Pro at 2732 × 2048 averaged 119.41 FPS at the old settings, 76.35 FPS at 90% with high scenery and 70.52 FPS at 100% with high scenery. These are short tests before the new foliage and lighting budgets. An isolated 150 ms frame was observed on the first 2× MSAA low-detail combat run. Added an offline stress mode that sends 64 infantry across the bridge after the initial armoured clash. Keep captures separate from timing and repeat before drawing conclusions about sustained performance.

### Physical iPad Pro graphics decision

Installed and ran 9a9a91e on the sixth-generation 12.9-inch iPad Pro. The 2732 × 2048 captures show cleaner railings, barrels and selection outlines, warmer bridge light on armour, denser vegetation and clearer track contact. Compared with the previous 75% build, Balanced renders 44% more 3D pixels before anti-aliasing. Quality looks sharper at native resolution but lost more speed during combat. Kept Balanced as the default on the tested class of device.

| Preset | Armour FPS | 64 reinforcements FPS | Late crossing FPS | Late p95 ms | Worst frame across combat ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Performance | 118.87 | 119.19 | 119.43 | 8.68 | 41.58 |
| Balanced | 82.41 | 77.94 | 72.92 | 19.55 | 38.16 |
| Quality | 64.55 | 55.96 | 53.41 | 24.99 | 26.96 |

Each profile was measured once in that order. The 5.5, 8 and 12 second windows exclude framebuffer readback. The active simulation advanced at about 20 Hz. These are local frame intervals. The tests did not measure battery use, sustained thermal throttling or LAN latency. A Mac preview overlapped a separate graphics test, so it was excluded and repeated in isolation. The three isolated mobile-renderer runs on Mac averaged 59.95–59.96 FPS at a 60 FPS cap. All 151 simulation tests passed. The host and tablet-mode guest passed the visibility and targeting checks. The local comparison is in ipad-lan/graphics/Comparison.html with both raw device CSVs and the Forward+ reference.

## 2026-12-30 · Balanced LAN endurance and motion review

Ran build e3739af on a rendered M5 Mac host and M2 iPad Pro guest for 40 simulation minutes. The test used repeated attack moves at the middle bridge, scripted replacement waves and normal visibility. Reproduction is in [LAN.md](LAN.md#balanced-endurance-run). Both seats finished on tick 48,001 after 2,406 seconds. The Mac received 473 guest orders. No disconnect or rejoin occurred. Mean simulation rate was 19.95 Hz.

| Match minutes | Mean live units | iPad FPS | Mac FPS | Host waits | Held ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| 0–5 | 23.0 | 65.04 | 33.68 | 1 | 29.51 |
| 5–10 | 60.9 | 50.96 | 25.17 | 2 | 98.58 |
| 10–15 | 110.0 | 53.79 | 23.02 | 2 | 130.75 |
| 15–20 | 168.2 | 53.20 | 23.31 | 0 | 0 |
| 20–25 | 166.8 | 53.54 | 23.87 | 0 | 0 |
| 25–30 | 117.2 | 55.80 | 24.33 | 1 | 178.49 |
| 30–35 | 59.9 | 56.69 | 23.86 | 1 | 41.22 |
| 35–40 | 21.9 | 58.08 | 24.68 | 3 | 5,363.01 |

The iPad ran at 2732 × 2048, scale 0.90 and 2× MSAA. All 481 sampled thermal states were nominal. The ten-minute peak averaged 53.37 FPS, with a sampled maximum of 192 live units. The Mac rendered Forward+ at 3420 × 2146, averaging 25.22 FPS overall. The Mac moved to mains power near minute ten. Developer log collection moved from USB to Wi-Fi. One missed copy recovered in full on the next transfer. A short Blender run overlapped a wait around 7.5 minutes.

At 38:25 the iPad frame intervals included 1.90 and 3.59 seconds. The host continued drawing and held simulation at the presentation limit. The iPad returned to 60 FPS in the next window. Battery was reported low near this time. The cause remains undetermined. The 10 holds totalled 5.84 seconds. None occurred in the heaviest phase. Local measurements and graphs are in ipad-lan/soak/balanced/Review.html.

### Infantry, tracks and ordnance

Added single-mesh skinned models for all 12 moving infantry types. The Blender generators weight the original parts, including tools and each member of the five-person mob. Foot placement follows distance travelled. Vehicles pitch on acceleration and recoil. A bounded batch draws tyre and tread marks with lighter marks on roads. Weapon effects use short moving cores, muzzle gas, transient illumination, rocket exhaust and ballistic sparks. Simulation and LAN rules remain unchanged.

Run the desktop motion study after building the editor assembly and importing the assets. Use a fresh movie path. The study changes camera distance at 8.5 seconds.

```sh
dotnet build game/Overmatch.csproj
godot-mono --headless --path game --import
godot-mono --path game --fixed-fps 30 --write-movie /tmp/overmatch-motion.avi -- --motion-study
```

The original and updated render each reached 240 ticks, 66 shots and eight survivors. The local side-by-side movie is ipad-lan/motion/Compare.mp4. The model audit passed 85 assets. All 151 simulation tests passed, as did the paired headless checks for fog, garrisons, targeting and recovery after a forced stall.

Two short Mac-only LAN trials used a headless host and the mobile renderer at 1366 × 1024 capped at 60 FPS. The baseline and updated guests averaged 58.46 and 58.19 FPS respectively. Both reached 60 FPS at peak and both encountered a roughly 1.04-second hitch earlier. Updated first-window worst frame was 184 ms. The headless host reported resources remaining during shutdown in both versions. The physical endurance run predates the motion changes. Thermal and performance results still need repeating on the new device build.

### 30 December · Bridge traffic and contact weight

Vehicles now form two files on straight water-bounded road decks, slow before contact and keep to opposite sides for oncoming friendly traffic. Infantry use the shoulders when armour is present. Contact resistance comes from armour class, locomotion and size. Infantry cannot displace a vehicle. Lighter traffic gets out of the way of parked heavy armour. These are game weights, not measured masses. Only the host simulates movement in LAN.

Run `dotnet test sim.tests -c Release --filter FullyQualifiedName~TrafficTests`. All 18 traffic cases passed, including two-way heavy tanks, parked obstructions, foot traffic and four 12-Bulwark crossings. The full suite passed 169 tests. The narrow-deck maximum centre offset dropped from 2.69 to 1.30 cells. The tradeoff is clearance at ticks 179–210 versus 136–137 previously, measured from issuing the formation order until all centres pass the far bank by one cell. The detector covers straight orthogonal spans with water on both sides. Irregular crossings use ordinary flow fields.

Append `--convoy` after `--motion-study` in the movie command above to replay the 14-second attack. This combat fixture is separate from the unobstructed clearance tests.

### 30 December · Muzzle position and shell flight

Bulwark, Vanguard and Colossus flashes use the model bore and turret pivot. A bounded cache carries the offset from an observed launch into the visible projectile segment and fades it to zero by impact. Aim, timing, damage and visibility stay with the simulation. Heavy muzzle gases now move downrange and out from the brake, impact sparks start above the hull and a pooled light picks up the wet road.

Compared a further two 280-tick convoy movies. The first pass had a white streak when opposing shells passed. Shortened and warmed their tails in the second pass. Both took one blue casualty versus none in the earlier three-abreast attack, reflecting the different engagement after lane formation. The before and after footage is in ipad-lan/traffic/Convoy.mp4.

### 30 December · LAN rendering and hitch investigation

The optional local LAN metrics now break down frames over 50 ms into game/network update, entity views, effects, remaining scene processing, draw and time before the next update. Times are milliseconds. GC pause time overlaps those intervals. Pipeline counters are deltas from the prior frame. The CSV samples the interval between network updates, which can differ slightly from the whole process interval in the log.

The initial two guest traces spent 1021.58 and 1020.89 ms inside drawing during the long stalls. A separate native sample caught the Metal driver building a render pipeline on the main thread during a 600 ms hitch. Graphical LAN matches now draw representative vehicles, a skinned soldier, wreck material, trails, ordnance, combustion and smoke behind a loading screen before signalling readiness. Three draws are requested with a three-second escape for a minimised window. The headless path bypasses preparation. The match protocol and visibility data are unchanged.

From the worktree, run each command separately with a fresh output directory. The Mac-only benchmark uses loopback, the ordinary lobby and a 40-second combat ramp. Set GODOT_BIN to the Godot .NET executable if godot-mono is outside PATH. The desktop host honours saved display settings. The mobile preview runs through the Mac Godot application.

```sh
dotnet build game/Overmatch.csproj
godot-mono --headless --path game --import
python3 tools/obc/lan_bench.py /tmp/obc-mobile
python3 tools/obc/lan_bench.py /tmp/obc-desktop --host-only
python3 tools/obc/lan_bench.py /tmp/obc-both --desktop
python3 tools/obc/lan_test.py /tmp/obc-lan-controls --headless --tablet --visibility --targets
python3 tools/obc/lan_test.py /tmp/obc-lan-hold --headless --tablet --stall
```

Apple M5, 60 FPS cap, Godot .NET 4.7.2, two local processes. All three final pairs reached tick 801 with zero host holds. Units are the highest sampled live total in five-second windows. The movement changes affect casualties and how many enemies are visible.

| Rendered seat | Resolution | Units | Preparation ms | FPS | Worst ms | Frames >50 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Mobile preview only | 1366 × 1024 | 178 | 371 | 59.99 | 32.38 | 0 |
| Desktop only | 3420 × 2146 | 192 | 119 | 35.32 | 51.25 | 1 |
| Desktop with preview | 3420 × 2146 | 179 | 255 | 30.87 | 204.41 | 2 |
| Preview with desktop | 1366 × 1024 | 179 | 348 | 60.04 | 40.77 | 0 |

The second-long draw stalls did not recur in these repeats. Hot caches also gave some clean runs before preparation. An intermediate guest still had a 384 ms hitch. In the dual render the desktop host spent 191 ms in drawing at tick 406 with zero recorded draw, mesh or specialization compilations and no managed GC pause. The exact source of these residual waits is open. This does not establish the cause of the physical iPad stalls.

Headless gameplay checks passed for visibility, garrisons, construction, strikes and forced guest delay. The headless soak processes still report retained Godot resources at shutdown after completing the match. Both graphical processes exited cleanly in the dual test. The local report, movies, logs and CSVs are in ipad-lan/traffic/Review.html.

### 30 December · Mac draw stall investigation

Added opt-in [local frame sampling and convoy tests](LAN.md#mac-frame-time-tests). Ordinary matches do not start a sampler. The thermal column now uses NSProcessInfo on macOS as well as iOS. The Godot GPU profiler returned zero on this Metal setup, so timings below use actual frame intervals and native main-thread samples.

Two rendered processes, Apple M5. With the desktop host in Forward+ and the mobile preview on the same Mac, an instrumented recurrence gave the following evidence.

| Host tick | Process interval ms | Inside draw ms | Main-thread sample |
| --- | ---: | ---: | --- |
| 446 | 614.68 | 605.08 | 374 of 782 samples in CAMetalLayer nextDrawable |
| 499 | 989.58 | 973.21 | 648 of 799 samples in CAMetalLayer nextDrawable, waiting on a timed semaphore |
| 506 | 327.98 | 323.34 | IOSurface shared-event wait during the sampling window |

Each sample covers one second starting after the gap was detected, so it includes work after the stall. At tick 499 the host's update phase took 3.22 ms and entity sync took 1.18 ms. No managed GC pause, draw, mesh or specialization pipeline increment was logged in those three frames. The guest also had a 388 ms interval at tick 451. No host presentation holds occurred. This isolates a second kind of stall in the display/GPU path. It does not determine whether GPU completion, the compositor or another scheduling issue delayed the buffer. The earlier iPad gaps have no corresponding native trace.

One dual run with host VSync off and the existing 60 FPS cap had no long stalls. Another run with VSync on was clean too. VSync remains unchanged. A separate render thread gave 18 empty-texture errors in the test, so the game keeps its original rendering thread mode. A late dual run with both processes reporting fair thermal state averaged only 23.19 FPS on the host, worst 101.35 ms, with 124 intervals over 50 ms. This contention case is a separate workload from a single rendered host.

### 30 December · Native Mac rendering pass

Branched the Broken Crossing material by terrain triangle and layer coverage. Dry terrain no longer computes river motion, and water skips the meadow and asphalt layers. Fog skips fully clear fragments. Smoke and fire reject completely occluded rays and empty samples without changing the number of steps or noise textures. Indexed shared leaf vertices. Smaller scenery batches on desktop Metal cull more offscreen geometry, at a cost of extra draw calls. The original tablet batch dimensions remain. An unlit depth mask behind the opaque lower console avoids shading the hidden scene on Mac. It follows viewport size and HUD visibility and leaves 48 design pixels for filtering near the edge.

A frozen bridge with 24 tanks took 25.23 ms median before these changes. Temporarily disabling SSAO, scenery, or terrain separately gave 20.16, 20.37 and 20.76 ms. Costs interact and cannot be added. With the effects restored, intermediate terrain and foliage changes measured 22.34 ms and the console mask reduced it further to 20.58 ms. A MetalFX temporal experiment at 80% input measured 16.69 ms, but the river and tank outlines lost definition. No changes to user preferences, output resolution, global quality, VSync, shadow settings or anti-aliasing shipped.

The following test compared a34efbd and the updated renderer using identical timing code. Each launched a fresh process on the M5, fullscreen, native 3420 × 2146, Forward+, 4× MSAA, 60 FPS cap. Same camera, 280 ticks, eleven surviving Bulwarks and fair thermal state at the end of all four runs. Frame times exclude the first second. Run order reversed in the second pair.

| Run | Mean FPS | Median ms | P95 ms | Worst ms |
| --- | ---: | ---: | ---: | ---: |
| Baseline 1 | 36.75 | 27.07 | 29.38 | 33.19 |
| Updated 1 | 45.18 | 21.90 | 23.48 | 27.96 |
| Updated 2 | 46.23 | 21.61 | 23.71 | 26.00 |
| Baseline 2 | 35.76 | 27.45 | 31.59 | 35.56 |

Mean of the two run rates improved by 26.1%. Separate fixed 30 FPS captures of ticks 49, 94, 199 and 256 compared at full resolution gave RGB SSIM 0.999998, 0.999998, 0.999998 and 0.999993. Close crops retain the water highlights, parapet, tank edges, vegetation and fire. The convoy reveals the map, so these photographs cannot certify fog boundaries in a live game.

Final desktop LAN host and headless guest reached tick 801, peaking at 192 sampled units, no holds. Host averaged 43.14 FPS with worst interval 36.29 ms and no frame over 50 ms. A 40-second run cannot establish the rare drawable waits are fixed. Reproduction and test commands are in [LAN.md](LAN.md#mac-frame-time-tests). The local interactive review is mac-frame-time/Review.html in the review folder.

### 30 December · Headless playback cleanup

A verbose run identified a retained WAV playback and ambient loop in the headless seat. AudioManager now skips stream loading only on the headless display driver. Rendered sound and user preferences are unchanged. Reran both combinations of a headless seat and a graphical seat. All four processes finished at tick 801 with no resource warnings. The final mobile preview on the Mac reached 60.03 FPS, worst frame 31.77 ms, following 1054 ms of graphics preparation. The earlier shutdown warning is resolved in these reproductions.

The editor assembly built without warnings, all 169 simulation tests passed and both host and guest passed the visibility/targeting and deliberate guest stall regressions.

### 30 December · Windowed control and follow-up list

An explicit window request was overridden by saved fullscreen settings in the first control run. Added an editor-only launch option for the motion study and a windowed LAN test switch. Both now report the verified output. The 2560 × 1600 convoy reached 60.01 FPS at 100% scale with 4× MSAA. The windowed host averaged 59.76 FPS across 801 ticks, 179 peak sampled units, 33.65 ms worst frame, zero intervals over 50 ms and zero holds. The Mac reported nominal thermal state for this run. The window has fewer pixels than fullscreen and these timings should not be compared as identical workloads. Saved preferences still select fullscreen.

Track the remaining display wait, full-screen frame budget, device retest and gameplay observations in [OPEN.md](OPEN.md).

### 30 December · Convoy braking

Replayed a 12-Bulwark attack against six Vanguards for 280 ticks. The original queue sometimes requested a positive step too small to change the position. The three-second stuck timer then discarded legitimate attack orders. Within five map units of the bridge centre, 328 tank-ticks had neither an order nor a combat target. The minimum centre distance was 2.009 for 2.20 of combined radius. Braking to a complete stop in the last 0.02 of the buffer reduced idle tank-ticks to zero and increased minimum distance to 2.594. First fire was still tick 89 and total blue shots stayed at ten. All 19 traffic checks passed. In a separate tick-150 withdrawal both lead tanks still failed to return.

### 30 December · Withdrawal through friendly armour

An explicit move back across a nearby span now reverses a hull at 80% speed while it is guided on the bridge. It resumes ordinary steering beyond the approach. This is a host-side movement rule. Combat, target selection, sight range, collision mass and the LAN protocol are unchanged.

Attackers leave a central passage when there is space. Narrow approaches use one file and fan out at the far end. Tanks already in the return lane go first, then the more damaged hull at a merge, with ID as a stable tie-break. When the entire column withdraws it can back out in both files. Ordinary movement also steers around stationary firing allies off the bridge.

In the seeded 12-vs-6 battle, a tick-150 move back to (45,48) originally returned neither lead tank. Both now reach their assigned formation positions alive by tick 400 with at least 2.23 between centres on the main span. The reverse-direction case and both directions of both side spans also passed. The 42 traffic and engagement checks include a single tank, four tanks, a full withdrawal, parking, infantry, opposing flows and priority with both spawn orders. The side-span trade-off and heavy convoy travel times are on [the review list](OPEN.md). A full-width obstruction still needs to be moved.

### 30 December · Fullscreen Space switches and LAN continuity

The player suggested the remaining hitch might be a fullscreen app switch. An offline run had already shown a 1,206.96 ms interval, without a focus log. Added focus and gap logging to the desktop convoy and optional reuse of the LAN frame-phase trace. The [test procedure](LAN.md#reproduce-a-withdrawal-and-test-mac-app-switching) now covers both the tick-150 withdrawal and a switch after tick 90.

On the M5, a local test window took focus for 1.6 seconds before returning to the same game. Each offline control used the 280-tick assault, 4× MSAA, scale 1.0 and the same camera. The first 20 ticks are excluded. Process intervals continue to include time with presentation suspended.

| Run | Resolution | Worst interval, ms | Observation |
| --- | --- | ---: | --- |
| No switch, traced | 3420 × 2146 | 23.68 | 47.91 FPS |
| Fullscreen switch, original | 3420 × 2146 | 1050.00 | 1045.32 ms in draw, 0.64 ms in simulation, no GC or new pipelines |
| Windowed switch | 2560 × 1600 | 21.72 | 59.99 FPS |
| Wait for explicit occlusion | 3420 × 2146 | 1043.50 | The draw was already blocked before the signal |
| Suspend on focus loss | 3420 × 2146 | 38.97 | Drawing off from tick 90 to 122 |
| Repeat on final code | 3420 × 2146 | 39.78 | Drawing off from tick 90 to 123, 80 suppressed iterations |

The Mac fullscreen guard lets simulation and network processing continue. It skips presenting during the initial 600 ms of a switch or while the window cannot draw, and restores rendering immediately on focus return or on scene exit. A visible secondary screen may therefore pause briefly on focus loss. No graphics quality setting changed. An additional run ended at 1600 × 1000 and was excluded from the native comparison. A separate incidental 195 ms gap preceded focus loss in an intermediate run. Earlier uninstrumented stalls cannot all be ascribed to app switching.

Uninterrupted runs measured 47.83 FPS at native resolution (21.46 ms p95) and 60.00 FPS for the 400-tick withdrawal in a 2560 × 1600 window (17.16 ms p95). The latter is a different camera sequence. A 40-second windowed LAN control reached 192 sampled units at 60.02 host FPS with no holds. In the final 3420 × 2146 LAN run, switched at tick 100, drawing resumed at 133, both seats reached 801, peak sampled units were 182, host worst interval was 35.49 ms and guest worst was 28.81 ms. No holds or intervals over 50 ms. One Mac host and one local headless guest, no iPad. The switch run includes non-rendered updates and is not a rendering FPS comparison.

The Debug game built with zero warnings. All 193 Release simulation tests passed. Both seats passed the targeting/visibility and deliberate guest stall controls. The final fixed-clock comparison uses a visible window. One earlier hidden Movie Maker recording contained repeated frames and was discarded from review. The two lead tanks now return while the firing line holds. At tick 400, all twelve Bulwarks survived compared with ten in the original run.

### 30 December · v0.1.0-alpha.1 packaging

The candidate at 4e6d8ab passed 193 Release simulation tests and exported both desktop targets and the iPad device project from clean archives. After correcting the packaging script to verify each Mac architecture separately, the extracted universal app passed strict deep signature verification and the Windows ZIP passed the x64 PE, PCK, runtime and assembly checks. Both desktop exports excluded the development driver. The Mac title, setup and settings screens rendered on Apple silicon. The accelerated Broken Crossing smoke match reached six simulated minutes with 12 AI buildings and 29 AI units. The iPad build passed the unsigned arm64 NativeAOT and metadata checks. These checks do not demonstrate Windows execution or a live iPad match.

Rebuild from the release tag with the [desktop packaging instructions](../../../CONTRIBUTING.md#exporting-builds) and [device build procedure](../../../tools/ipad/README.md). Keep packaging output and signing assets outside the source tree.

### 30 December · Release verification and gallery refresh

Published v0.1.0-alpha.1 from 8115803 on the feature branch. GitHub reported the same SHA-256 digests as the local desktop ZIPs, comparison video and checksum file. The installed Mac app launched from the user Applications folder. The paired physical iPad Pro reported version 0.1.0, build 101 after installation. A launch succeeded and the app process was still running on a subsequent check. An independent launch without USB and a new cross-device match are still outstanding.

Refreshed the [faction and winter screenshots](../../screenshots/README.md) from a separate checkout of the tagged game. Compared multiple skirmish times, camera positions and terrain views. The README now shows the Coalition, Directorate and Network alongside Twilight Frost. The renderer and published downloads are unchanged.

### 30 December · Integration preparation

The game and simulation source trees match the prerelease tag. Updated the gallery and installation checks, removed two generated Python bytecode files from version control and revised instructions that assumed a separate feature worktree. Preserve the release tag when integrating the branch so the package source links remain reproducible.
