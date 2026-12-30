# Operation Broken Crossing

[Download the desktop prerelease](https://github.com/xeeeo/overmatch/releases/tag/v0.1.0-alpha.1) and use the same version on both computers. The version is in the upper right of the main menu. The desktop archives contain the runtime and game data.

## Install

- **macOS** — Extract the universal ZIP and copy Overmatch.app to Applications. The app has a local ad hoc signature and has not been notarized. macOS may block a downloaded copy. Verify the download against SHA256SUMS.txt and the release source before deciding whether to open it.
- **Windows x64** — Choose Extract All, open the Overmatch folder and start Overmatch.exe. Keep the PCK, DLLs and data directory alongside the executable. The executable is unsigned. The package was cross-built and checked on macOS. Native Windows gameplay still needs verification.
- **iPad** — This is a development build for a physical iPad. Use the [Xcode build and signing guide](https://github.com/xeeeo/overmatch/blob/v0.1.0-alpha.1/tools/ipad/README.md). A desktop ZIP cannot be installed on iPadOS. There is no public App Store or TestFlight build.

## First skirmish

Open Skirmish, choose Broken Crossing, select a faction and deploy. Select your builder and start a power plant if your faction needs one. Build a supply centre near your supplies and train defenders. A wide central bridge gives a direct attack route. The two side bridges are slower routes around the town.

Drag to select units. Right-click to move or attack. Press A then click to attack-move. To bring a damaged tank back through friendly armour, select it and right-click on the friendly bank. Select an occupied friendly building and use Evacuate to unload its garrison. H returns to headquarters.

## Two human players

1. Connect both devices to the same trusted local network. On a desktop choose LAN Skirmish, select the local Wi-Fi or Ethernet address and create a lobby.
2. Share the complete invitation privately. The guest pastes it into Host Invitation and joins. Allow local network access when prompted.
3. The host chooses a map. Both players choose factions and select Ready. The host selects Deploy.

The invitation expires after ten minutes or one successful join. Changing the map or factions clears readiness. Opening the menu leaves a LAN match running. Leaving permanently ends the session. There is no rejoin or host migration.

For a smoother Mac game, try a 2560 × 1600 window with 4× MSAA on a display that has room. Native fullscreen is more demanding. On iPad start with Balanced.

[Field controls and troubleshooting](https://github.com/xeeeo/overmatch/blob/v0.1.0-alpha.1/docs/operations/broken-crossing/LAN.md) · [Known issues](https://github.com/xeeeo/overmatch/blob/v0.1.0-alpha.1/docs/operations/broken-crossing/OPEN.md)
