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
