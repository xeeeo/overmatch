# Overmatch • Two-player LAN skirmish

Use matching builds on two devices connected to the same trusted local network. A desktop hosts the match. The guest can use another desktop or the [iPad build](../../../tools/ipad/README.md). Extract the whole archive. Open Overmatch.app on macOS or Overmatch.exe on Windows. Keep the Windows executable, PCK and data folder together. These are experimental prerelease builds. The Mac app has an ad hoc signature and no notarization. The Windows executable is unsigned.

## Start a match

1. Both players open **LAN Skirmish** on the main menu.
2. The host picks the private IPv4 address of the shared Wi-Fi or Ethernet adapter under **Listen On**, then chooses **Create Lobby**. Use **Copy** and share the full invitation privately with the other player. It expires after ten minutes or one successful join.
3. The guest pastes it into **Host Invitation** and chooses **Join Lobby**. On iPad, allow Local Network access and keep the game in the foreground.
4. The host picks one of eight battlefields. Each player picks Coalition, Directorate or Network for their own seat. Both may choose the same faction.
5. Both select **Ready**, then the host chooses **Deploy**. A map or faction change clears both ready flags.

The first two spawn points are active, with $10,000 per player, normal speed and no AI. Select your HQ and queue a builder to check production. Select a builder and place a structure. Destroy every opposing structure and builder to win. **Esc** opens the menu while play continues. **Surrender** followed by **Confirm Surrender** awards the other player victory.

## Field controls

- Select a builder and tap or click the unfinished friendly foundation to resume construction. Desktop right-click also works. Clear the builder selection before picking the foundation for cancellation.
- An occupied civilian building displays its garrison's colour while in sight. Attack it directly or use attack-move. To withdraw your infantry, inspect the building and choose **Evacuate**.
- Crossing onto your team's bank gives no automatic sight. A Bulwark has a nine-cell sight radius. The darker fog marks explored terrain outside current sight.

## If the guest cannot join

- Check the host selected the shared network adapter. A VPN adapter or guest Wi-Fi with client isolation can prevent a connection. The address 127.0.0.1 only works on the host computer.
- If prompted, allow Overmatch on the trusted private network. The host uses a temporary TCP port. Leave router port forwarding off.
- Use the same build on both computers. Joining checks protocol version and game data. Leave the lobby and create another for a fresh invitation.
- Losing the connection ends the session. Start a new lobby to play again. Reconnection and host migration are unsupported.

For a local rehearsal on one Mac, run `open -n ./Overmatch.app` twice from the extracted directory and choose 127.0.0.1 as host.

## How the match works

The host runs one simulation at 20 ticks per second. It checks orders against the sender's seat and sends the guest a compressed view each tick over TLS. The invitation includes a random code and a certificate fingerprint prefix. Each display follows its own fog and stealth rules. Mobile contacts disappear when sight is lost. Scouted non-stealth structures remain as last seen under explored fog until the location is observed again. Remembered structures cannot be targeted. The host process has access to the full simulation. Play with someone you trust.

## Run from source

From the repository root with .NET 10 SDK, Godot 4.7.2 .NET and the project's .NET 8 targeting requirements installed, run the following. Substitute your Godot executable for godot-mono as needed.

```sh
dotnet build game/Overmatch.csproj
godot-mono --headless --path game --import
godot-mono --path game
```

For regression tests, run these commands in a graphical desktop session with Python 3. The driver starts two game processes and saves logs and screenshots in a new directory per run.

```sh
dotnet test sim.tests -c Release
out=$(mktemp -d)
echo "$out"
python3 tools/obc/lan_test.py "$out/crossing"
python3 tools/obc/lan_test.py "$out/plain" --alternate
python3 tools/obc/lan_test.py "$out/tablet" --tablet --headless
```

All automated runs default to loopback. The headless tablet run checks game input and lobby signals without saving screenshots. Add `--interface` on a trusted LAN to bind the first available private adapter. Both processes still run on one machine. The first scenario tests host departure. The second checks the two result screens after guest surrender.

## Protocol 3

Use matching builds. The garrison indicator requires protocol 3 on both devices. The host may advance at most 12 ticks ahead of the last frame confirmed by the guest. This limits the backlog during a slow first draw. To exercise recovery, append `--stall` to the headless tablet test. The test pauses the guest's main thread for 4.5 seconds and checks the host waits and resumes.

The following test checks the bridge approach, a direct attack on a garrison, withdrawal, last sighting, re-scouting and a paused build.

```sh
python3 tools/obc/lan_test.py "$(mktemp -d)/bridge" --tablet --visibility --headless
```

## Garrisons and strikes

Click or tap the friendly occupancy badge or building. Choose **Evacuate** to release everyone. On desktop, V also evacuates the inspected house or selected transport, bunker or tunnel. With infantry selected on touch, hold on an occupied house to reinforce it. Only the controlling player sees a count.

Choose a charged power and aim with the pointer, or touch the battlefield and drag before releasing. The solid outline shows the effect area. For scattered strikes the inner dashed circle shows where shells can land, and the solid outline includes their blast radius. Amber marks your strikes, teal marks other support actions and red warns of an opposing superweapon. The countdown uses the match clock. During a barrage it changes to time remaining until the final shell. The radar keeps the location visible if you pan away.

Run the paired garrison, withdrawal, artillery and orbital warning tests together with the following command. Remove `--headless` to collect screenshots.

```sh
python3 tools/obc/lan_test.py "$(mktemp -d)/bridge" --tablet --visibility --targets --headless
```

## Balanced endurance run

Use matching builds with the iPad unlocked and Overmatch installed. This driver restarts the iPad app. Leave both devices on the same local network, with sufficient battery or independent power. The Mac renders in the background. The iPad should stay in the foreground. USB is used for development launch and collecting local measurements. A normal app launch clears the temporary test settings.

```sh
dotnet build game/Overmatch.csproj
caffeinate -i python3 tools/ipad/soak.py "iPad name" /tmp/overmatch-balanced-01
python3 tools/ipad/soak_summary.py /tmp/overmatch-balanced-01
```

Supply a new output folder each time. Use `--interface en1` to select a different adapter or `--godot` to choose a different Godot .NET app. Add `--quick` to the driver for a 40-second handshake and load rehearsal. The summary assumes full-length stages.

The driver sets `OVERMATCH_LAN_SOAK=balanced` on both processes. Only the local launch environment enables this. The game uses the default factions on Broken Crossing, with a fixed bridge camera and muted sound. Every five seconds the host replenishes each army to a target of 12, 32, 60, 96, 96, 60, 32 and 12 units in successive five-minute stages. Survivors remain on the field. These are scripted reinforcements, independent of the economy. Each peer issues attack moves to its new troops. The regular command checks, combat, fog and frame acknowledgements still apply. The guest concedes at 48,000 ticks or early if iPadOS reports critical thermal pressure.

The Mac log records the 12-tick presentation window filling. A wait can include network delay, slow guest processing or host scheduling, and does not measure ping. The CSVs contain five-second windows. Host totals include live units from both seats. Guest totals are unavailable (-1) and visibility remains seat-specific. MSAA index 1 is 2×. Thermal readings are iPadOS categories. Each guest CSV copy is independent of the game connection and can lag by a minute. The iPad retains its last file at `Documents/soak-guest.csv` in the app container. The Mac stores `soak-host.csv` in the Overmatch Godot user directory. A subsequent soak overwrites those local files.

## Mac frame time tests

Use a fresh directory for each command. The first two commands use a single rendered host, then a desktop host and a mobile preview on the same GPU. Set GODOT_BIN to the .NET editor executable. No iPad is contacted. For comparisons, record the actual viewport dimensions, anti-aliasing, render scale and thermal states in the CSV. Allow the Mac to cool between batches. A dual render is a contention test.

```sh
out="$(mktemp -d)"
python3 tools/obc/lan_bench.py "$out/host" --host-only
python3 tools/obc/lan_bench.py "$out/both" --desktop
python3 tools/obc/lan_bench.py "$out/trace" --desktop --trace-stalls
```

The optional trace adds a local host log line per frame. A gap over 90 ms triggers a one-second macOS sample of that host process, up to four times. Look at the slow-frame line for the same tick as the sample filename. Sampling can perturb timing and may catch the frame after a short stall. Keep the raw traces private because they include local paths. Repeat with tracing off for performance numbers.

For a consistent camera and workload without a network peer, time the 12-versus-6 convoy using the current desktop preferences. The first second is excluded. The second command captures four comparison frames with the HUD visible. Never mix fixed-clock capture and frame-rate measurements.

```sh
"$GODOT_BIN" --path game --max-fps 60 -- --motion-study --convoy --convoy-timing
"$GODOT_BIN" --path game --fixed-fps 30 -- --motion-study --convoy "--convoy-shots=$out/shots"
```

For a separate 2560 × 1600 window test, keep the existing scale and anti-aliasing choices. The editor-only window override prevents the saved fullscreen preference from taking over. Check the actual dimensions printed in the timing line or recorded in the CSV before comparing runs.

```sh
"$GODOT_BIN" --path game --windowed --resolution 2560x1600 --max-fps 60 -- --motion-study --convoy --convoy-timing --keep-window
python3 tools/obc/lan_bench.py "$out/window" --host-only --windowed
```

### Reproduce a withdrawal and test Mac app switching

Use a Debug build of the game with the .NET editor. The first command sends twelve Bulwarks against six Vanguards. At tick 150 it orders the two furthest surviving Bulwarks back to the western bank and follows them through tick 400. Leave off `--withdraw` to end at tick 280 with the original uninterrupted assault.

```sh
dotnet build game/Overmatch.csproj
"$GODOT_BIN" --path game --windowed --resolution 2560x1600 --max-fps 60 -- --motion-study --convoy --withdraw --convoy-timing --keep-window
OVERMATCH_TRACE_HOST=1 "$GODOT_BIN" --path game --max-fps 60 -- --motion-study --convoy --convoy-timing
```

For the second command, enable fullscreen in the game settings first. Leave it focused for one complete run. Repeat with a switch to another desktop around 4.5 seconds after the column starts moving, then return after about 1.6 seconds. Repeat the same test in windowed mode. Check actual dimensions and focus changes. A fullscreen request alone does not guarantee the resulting size. `[Pulse]` records simulation ticks, `[Focus]` records transitions, `[Draw]` shows presentation suspension, and `[Slow]` breaks down intervals of at least 50 ms. The offline `net` column measures the local simulation step. Repeat without the trace variable for performance comparisons.

The timing line excludes the first 20 ticks. When drawing was suspended the rate is labelled `loop_Hz` and includes the suppressed intervals. Only use fully visible, uninterrupted runs for rendering FPS. LAN CSVs also count process updates during suppression. Use them for tick continuity, holds and frame gaps during a switch. Recheck presentation on return and avoid changing focus during visual captures.
