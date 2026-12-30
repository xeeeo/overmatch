# Broken Crossing review list

Updated 30 December 2026. The order below reflects the remaining risks to an ordinary two-player match. Keep the raw results and reproduction details in the [development log](LOG.md). Move an item to verified only after the check in the last column succeeds.

## Investigate first

| ID | Finding | Next check |
| --- | --- | --- |
| PERF-01 | Reproduced a 1,050 ms frame by leaving a fullscreen Mac Space. 1,045 ms was spent in draw. With presentation suspended during the transition, two 3420 × 2146 switch runs peaked at 39–40 ms. Earlier stalls without focus logs remain unattributed. | Repeat [the switch test](LAN.md#reproduce-a-withdrawal-and-test-mac-app-switching) on packaged Mac and physical iPad LAN. Check a long background stay, rapid switches, Mission Control and multi-display play. Investigate any gap while continuously focused separately. A transition can begin before focus loss is delivered. |
| PERF-02 | 3420 × 2146 at 4× MSAA is still above the 16.7 ms budget when continuously visible. The latest uninterrupted native run averaged 47.83 FPS. A 2560 × 1600 window reached 60 FPS at full scale and 4× MSAA. | Repeat a full match at nominal and fair thermal states. Keep native scale, HUD legibility, anti-aliasing and shadow detail. Exclude any background intervals from rendering rates. |
| IPAD-01 | During the earlier Balanced run the iPad had 1.90 s and 3.59 s frame gaps near 38:25. Low battery was reported around then. Cause unknown. | Repeat the [40-minute test](LAN.md#balanced-endurance-run) on matching new builds with independent power. Record battery, thermal state, host holds, guest tick and per-phase timings around any gap. Keep this separate from Mac display stalls. |
| PLAY-01 | Engagement and withdrawal now have regression coverage. The trade-off is assault throughput. Twelve unopposed Bulwarks clear the main span in 9.0 s and a side span in 16.45 s. Twelve Colossi take 29–31 s with room left for returns. | Compare mixed armour and support formations, both factions’ win rates, harvesters and a second wave joining mid-retreat. Test fully blocked decks separately. A centred Colossus on a narrow span leaves no physical room for a Warden. Do not solve this by ignoring contact mass. |

## Verification and follow-up

| ID | State | What to verify |
| --- | --- | --- |
| IPAD-02 | Device retest needed | Infantry gait, tracks, muzzle alignment, smoke and impact legibility during pans on an updated Balanced build. Check touch selection, camera gestures, audio and readable strike warnings in a crowded match. |
| PLAY-02 | Automated coverage exists | On both real screens recheck remembered structures, fire on occupied buildings, occupancy badge and evacuation, interrupted construction, and superweapon footprints through the last hit. A friendly bank alone grants no sight. Compare the same seat and tick before diagnosing a visibility mismatch. |
| PLAY-03 | Coverage gap | Bridge guidance detects straight road spans bounded by water. Exercise the other maps, especially vertical crossings and exceptionally narrow or obstructed approaches. Check the return lane in both directions and reissue orders halfway through a turn. Check targets near the bank and long approaches with an intervening bend. |
| LAN-01 | Known limitation | A permanent disconnect ends the session. The temporary hold test covers a slow guest only. Rejoin and host migration would be separate features. Record time, adapter and connection phase for any repeat of the original Wi-Fi join timeout. |
| BUILD-01 | Platform coverage gap | Repeat Windows gameplay and Mac-to-Windows LAN on the current revision. The installed iOS simulator template lacks a usable arm64 slice. A physical iPad is available for device tests. |
| ART-01 | Visual review | The close-up of the burning tank at convoy tick 256 shows a diagonal grain in the flame. Check temporal stability of the volume sampling, foliage edges while zooming, tread contact, recoil on the wider roster and rotor wash. Keep camera-distance screenshots alongside close-ups. |

## Wrap-up queue

- **SHIP-01** Refresh the GitHub-facing instructions, credited artwork and captures to match the reviewed build. Verify distribution rights, ignore generated files and push the feature branch when ready. Leave main untouched.
- **SHIP-02** Build and smoke-test macOS and Windows packages from the same revision. Prepare release notes with checksums, signing status, LAN compatibility and known issues. Tag the reviewed revision and publish the GitHub release at wrap-up.
- **SHIP-03** Install the final Mac app and a device-signed iPad app, then verify cold launch without the editor or USB and a cross-device match. Record profile expiration and renewal instructions. Keep device profiles, identifiers and signing material out of public artifacts. Confirm a distribution method before offering an iPad download.

## Checks to keep

- Run `dotnet test sim.tests -c Release` for contact weights, convoys, opposing columns, construction, combat and vision. Keep unit counts and simulation events separate from frame rates.
- Run both [LAN control checks](LAN.md) following changes to input, simulation or transport. Inspect both seats for errors at shutdown.
- Use fixed-clock captures for visual comparisons and separate real-time runs for timing. Record the actual output size, render scale, samples, active renderers and thermal state. Recheck after engine updates.
