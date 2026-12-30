# Network play proposal and first experiment

For the current desktop implementation see [Play a LAN skirmish](../operations/broken-crossing/LAN.md). This document records the original standalone NetLab experiment. Its wire format and limitations apply to that prototype.

## Decision

Start with private two-player skirmishes on Broken Crossing. A player hosts a single authoritative World. The host can later be a headless process using the same adapter. Both players send intents and receive a view for their seat. Keep simulation, map loading, balance, AI, target acquisition, formation and visibility in the existing engine-independent library.

The [simulation contract](02-systems.md) allows floating-point differences across architectures. Requiring identical peer simulation would put the iPad and Intel clients at risk of divergence. A single simulation lets ARM and x64 render the same results. It also keeps hidden state off guest devices. The person hosting still has access to the complete world. Treat private hosts as trusted. A competitive mode would require an independently trusted authority.

## What the first experiment runs

[NetLab](../../tools/netlab/) is an isolated .NET experiment. One command launches an ephemeral IPv4 loopback listener, two separate TCP connections and two scripted pilots in the same process. It closes the listener after both joins. NetLab runs independently of the Godot lobby. This tests the command and visibility boundary. It does not implement human network play.

The fixture stages two headquarters and three opposing tanks per side at the central span. Each pilot selects its own three tanks from its received view, sends an attack-move to the opposite end of the span and observes the fight. Each pilot fails if it sees the other army at spawn, never gains contact, never sees damage or misses its accepted order. The server replays admitted commands against a fresh fixture at the recorded ticks and compares the existing scenario ledger digest. This is a same-build final-state check with the existing ledger's coverage limits.

### Wire contract v1

| Direction | Contents | Handling |
| --- | --- | --- |
| Both | Version, map ID, SHA-256 of sorted shipped JSON paths and contents | Require exact match before the first view. This detects content mismatch, it cannot identify a trusted peer. |
| Pilot to host | Sequence, last observed tick, order kind, list of unit IDs, map point and optional target ID | The connection determines the player. Admit move, attack-move, explicit attack and stop only. |
| Host to pilot | Tick, seat, last consumed sequence, accepted count, own cash, winner, own run-length encoded vision and visible contacts | Contacts include ID, owner, type, position, hull and turret angles and HP. Omission removes a contact. No raw entities or global event stream cross the wire. |

Frames are UTF-8 JSON with a four-byte big-endian length. A request is limited to 2 KiB and a view to 256 KiB. Read exactly the declared length and reject unexpected fields. The fixture bounds each input queue at 16 and each output queue at eight. A failed connection or overflow terminates the experiment. A 22-second watchdog bounds the whole 12-second trial.

The host consumes requests at 20 Hz in seat order and FIFO sequence within a seat. The client never sets the execution tick. A consumed request advances the acknowledgement even if refused. Duplicate and out-of-order sequences are ignored. Admit at most four attempts per seat per tick. Validate the entire selection of 1–64 distinct, alive, deployed, owned units. Reject future or stale observations over one second old, nonfinite or off-map points, hidden targets and friendly attack targets. Check visibility when admitting an explicit attack. A legal attack on terrain can still hit an unseen unit through existing game rules.

Every other tick the host builds a full view from World.CanSee and that player's Vision.Raw. Fog is encoded as two-byte count/value pairs in grid order. A single slow pilot cannot stop the simulation while waiting for its next order. Cut off a slow receiver at the queue limit. Both views and the journal are private test artefacts. Never expose the combined recording or debug inspector to a participating guest.

## Reproduce

Run at the repository root with .NET 10 and Python 3.10+. Each trial takes about 12 seconds. Use a fresh folder since a capture never overwrites a tape.

```sh
dotnet test sim.tests -c Release
dotnet build tools/netlab -c Release
out="$(mktemp -d)"
OVERMATCH_TAPE="$out/local-views.json" dotnet run --project tools/netlab -c Release --no-build >"$out/local.json"
OVERMATCH_TAPE="$out/late-views.json" dotnet run --project tools/netlab -c Release --no-build -- --delay >"$out/late.json"
python3 tools/netlab/review.py "$out"
echo "$out/review.html"
```

The offline viewer uses the two received tapes and public terrain. It checks 484 perspectives across the two trials, including each non-owned contact's fog cell. The delayed variant holds the second pilot's initial order for 180 ms. It does not simulate sustained latency, jitter or packet loss.

| M5 run | Execution ticks P0 / P1 | First visible enemy ticks P0 / P1 | View bytes P0 / P1 | Host elapsed for 240 ticks |
| --- | --- | --- | --- | --- |
| Local | 1 / 1 | 58 / 62 | 152,624 / 129,271 | 12.0005 s |
| Delayed | 1 / 4 | 60 / 62 | 154,472 / 128,768 | 12.0024 s |

Each client received 121 snapshots including tick zero. Both recorded order streams reproduced their own host digest. Bytes include snapshot framing and exclude handshakes, upstream messages and transport headers. Timing can vary with scheduling. A six-tank fixture cannot predict full-army bandwidth.

## Next playable increment

1. **Separate UI from World.** Add a command sink for SelectionController, PlacementController, Hud and Minimap. Offline forwards to World.Submit. Host-local and remote players use the same server admission path. Replace GameRoot.LocalPlayer's hardcoded zero and spawn index with an assigned seat. Introduce a read-only match view for camera, entities, minimap, audio and HUD. Keep offline and network renderers on the same art path. Do not fabricate a second simulated World on the guest.
2. **Finish client state.** Add own queue IDs, rally, power, production, upgrades, garrisons, ability cooldowns and selection feedback. Replicate visible projectiles, sound cues, wrecks and destruction events with per-player filtering. Use recipient-specific contact IDs to avoid leaking global spawn counts. Mask unseen attackers, passengers and hidden construction blockers. Hide lost contacts immediately, even when smoothing motion. Only retain remembered terrain and objects allowed by the fog rules.
3. **Complete admission.** Map the rest of Commands.cs explicitly. Validate producer, builder, prerequisites, resources, sight and legal placement on the host. Distinguish receipt, refusal and simulation result with a sequence-linked acknowledgement and generic errors for hidden information. The current four-command adapter has no economy or power controls. Replay complete setup, build and ordered inputs. Keep diagnostic data local.
4. **Run a private lobby.** Host chooses map, starting credits, AI slots and speed. Both players choose factions and confirm ready. Negotiate protocol, simulation build, content, seed and seats. Start after map-load acknowledgement. Use an authenticated, encrypted channel from an established transport library before exposing any socket beyond loopback. Require explicit host action, invitation, peer confirmation and an expiry. On iPad request local-network access only when joining or hosting. Skip matchmaking, public discovery, router changes and hosted infrastructure in this milestone.
5. **Handle time and disconnects.** Begin with reliable ordered commands, full keyframes and a two-snapshot interpolation buffer. Predict selection and order markers locally. Wait for authority on damage, cash and visibility. Measure input-to-ack and presentation delay. Compare binary deltas and a replaceable snapshot channel if TCP stalls behind old frames. Drop obsolete views. Restore from a new full view after a gap. For the first private sessions pause by mutual consent, reserve a disconnected seat for 30 seconds and offer a rematch after timeout. Host loss ends the session. No migration or background iPad hosting initially.
6. **Prove it before wider use.** Compare local and network openings on every faction. Complete a human match through the result screen, cancel production, lose and regain vision, test stealth and garrisons, then repeat with loss, jitter, suspension and disconnect. Check a real Mac–iPad pairing and x64 guest. Repeat the 300-unit workload and record snapshot sizes, p95 command latency, host simulation time, frame time and bandwidth. Keep the original desktop frame budgets. Set a device target after measuring an actual iPad.
