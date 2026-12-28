![Total Pain R61 Beta by Reality Overlay. A backward dive, two diving shootouts and a roll into aim.](media/total-pain-wide.webp)

# Total Pain — GTA VI Combat Mod · R61 Beta (Any Runner Update)

**Expect some jank.**

Dive in slow motion, turn in midair and keep firing after you land. Total Pain adds Max Payne 3–style shootdodging, 360° ground aiming, combat rolls and dual pistols to GTA VI single-player on Windows.

[**Download R61 Beta**](https://github.com/realityoverlaystudio/GTA-VI-Total-Pain-MOD/releases/tag/r61-beta.20261227.1) · [Menu](#in-game-menu) · [Controls](#controls) · [Still open](#still-open) · [Reality Overlay Discord](https://discord.gg/cTsUg5QuBp)

**First dive** · Wait for **TOTAL PAIN · READY**, then move and double-tap **Space** or **Cross / A**. Release movement to stay down.

| Two pistols, two triggers | Aim from the ground |
| --- | --- |
| ![A pistol in each hand with separate ammo readouts](media/akimbo.gif) | ![Turning to aim from a lying position](media/ground-aim.gif) |

## Install

1. Close the game. Download **Total-Pain-R61-Setup.exe** from the **Releases** section of this repository.
2. Open Setup. Select the folder you launch Tequila, Vodka or Vodka Continued from. For LMB or LarpCity, select the folder containing bin/larp.exe. For VIctory Suspect, choose the main VIctorySuspect folder. In Americas Launcher, choose your active runner.
3. Click **Install** for a fresh copy or **Update** to keep your settings. Setup verifies the files. Launch the game the way you normally do.
4. Wait for **TOTAL PAIN · READY** while the game has focus. The menu and weapon wheel may finish loading after your character appears. Total Pain starts enabled on a fresh install.

**Already playing?** Close the game and open Setup. Choose **Update available** if offered, or download the latest **Total-Pain-R61-Setup.exe** from GitHub. Select the same folder and click **Update** to keep your settings.

## Dec 27 · Any Runner update

Fixed a startup failure where Setup accepted Tequila but Total Pain never loaded.

Setup now recognizes Vodka Continued even when an older vodka.exe is in the same folder. It can also detect Windows x64 runners outside its built-in list. “Other runner” means Setup found a candidate. The runner must support native mods.

## Earlier R61 updates

- Fixed a startup conflict with ViceHook 0.31 and newer.

- VIctory Suspect (NVIDIA only) now works with Total Pain. Select the main VIctorySuspect folder in Setup. Each runner version has its own folder, so run Setup again after a Suspect update.
- Setup now accepts a blank Game Folder in Americas Launcher or Vodka. Total Pain checks the game version when it starts.
- Verify install repairs missing or damaged mod files. Setup keeps custom files in a dated folder, prefers your current settings over an older backup and restores renamed files if installation fails or you cancel.

## Fixed

- Total Pain starts on Vodka with an extra mods folder in Americas Launcher. Setup backs up duplicate TotalPain.dll files.

- Getting up after a dive no longer sends a leg swinging sideways. If the dive animation fails to start, you can get back up.
- Pistols sit more securely in the hand during dives and get-ups. Lucia now aims forward in a dive and can fire her right pistol.
- Fixed startup error -301 on Vodka with VISE and restored the game’s Focus mode.
- Setup now finds LMB and portable Vodka through Americas Launcher, including installs with the game executable in a subfolder.

## Streamlined

- Press a movement key just before landing to get straight back up. Release movement to stay down.
- Use **Focus Filter** in the F3 menu to turn off the blue tint while keeping Focus active.
- **Update** keeps your settings. When you open Setup, it checks GitHub for a newer installer and offers it if available.
- If the mod fails to start, Setup explains common causes. **Copy report** collects details for support. Review folder names and recent log entries before sharing.

## Compatibility

**What we tested**

This build reached READY in game on Tequila 0.7.1 classic and Vodka 0.9.2. Tequila’s experimental native renderer is untested.

Earlier R61 builds were tested on Vodka Continued 1.1.2-beta.3, LMB 0.8.1, LarpCity 1.3.1 and VIctory Suspect. The previous Vodka 0.9.2 test included ViceHook 0.34.0. Gameplay and controls are unchanged.

**Vodka 0.9.2** starts new profiles with mods off. Enable **native mods** and **Total Pain** in the active profile. Earlier R61 testing covered this version with VISE 0.9.8, Kerosene and ModMee 0.42.3. If you use ModMee, update to **0.42.3**. Versions through 0.42.0 can fail at startup.

**LMB** was tested on 0.8.1 through Americas Launcher 3.5.7 with shader warm-up disabled. Other LMB versions are untested. On your first launch, let the shaders finish building. Use **Pause → Exit Game** to quit. On Zen 5, follow Setup’s instructions for `lmb.toml` if prompted.

**Americas Launcher** users should choose their active runner in Setup. If the launcher switches Vodka folders, select the new folder when prompted.

## In-game menu

Press **F3** or hold **L1 / LB** and click **both sticks**. Use the arrow keys or D-pad to move through the menu and change a setting. Press **Enter** or **Cross / A** to select, then **Backspace** or **Circle / B** to go back.

| Main menu | Guide & controls |
| --- | --- |
| ![R61 main menu with Dive Slow-Mo set to 3.5 seconds and Rapid Fire enabled](media/menu-home.png) | ![Controller guide for swapping shoulders, pairing pistols and taking cover](media/menu-guide.png) |
| **Dive camera** | **Give weapons** |
| ![Camera mode, distance, height and easing controls](media/menu-camera.png) | ![Two military pistols, two K17 automatics or a pump shotgun](media/menu-weapons.png) |

**Give Weapons** can replace pistols if your holsters are full.

## Controls

| Move | Keyboard and mouse | Controller |
| --- | --- | --- |
| Open menu | F3 | Hold L1 / LB and click both sticks |
| Game Focus | Caps Lock on Vodka | L3 + R3 (physical pad check pending) |
| Dive | Move and double-tap Space | Move and double-tap Cross / A |
| Aim in the air or on the ground | Mouse | Right stick |
| Stay down | Release movement | Release left stick |
| Get up | Hold a direction with WASD | Push left stick |
| Combat roll | Move and double-tap Q | Move and double-tap R1 / RB |
| Switch shoulder | C | Click right stick |
| Open weapon wheel | Hold Tab | Hold L1 / LB |
| Pair highlighted sidearm | Up Arrow | D-pad Up |
| Fire right pistol | Left mouse button | R2 / RT |
| Fire left pistol | Right mouse button | L2 / LT |
| Reload | R on Vodka, Ctrl on LarpCity | Circle / B |

A single tap of the roll button still takes cover. Open **Guide & Controls** in the menu to check the bindings while you play.

### Try a pair

Choose **Give Weapons** in the menu for two military pistols or two K17 automatics. Draw one, reopen the wheel, highlight the second and press Up. Each hand has its own trigger and ammo count. The second pistol stows in cover and comes back when you leave with the same pair selected.

### Tune the dive

Set **Dive Slow-Mo** to your preferred duration or turn it off. Adjust camera height, distance and easing. **Rapid Fire** is on by default for dives and ground aim. You can also toggle **God Mode** and **Infinite Ammo** or pick a pump shotgun under **Give Weapons**.

| Backward dive | Combat roll |
| --- | --- |
| ![Backward dive in slow motion](media/backward-dive.gif) | ![Combat roll](media/roll.gif) |

<a id="known-issues-and-next-fixes"></a>

## Still open

- Suspect 2.1.0 also uses F3 for picture comparison. Close the comparison before opening the Total Pain menu.

- Drawing a pistol as you dive while running can still cause a loose grip on the first dive.
- A single weapon can fire from the ground without using ammo. Dual pistols use ammo normally.
- Using **Give Weapons** while holding a pistol can leave you empty-handed and block the weapon wheel. Open and close the F3 menu to recover.
- Kerosene also uses F3 for Clean Recording, so pressing it can trigger both actions.
- **Player report, unconfirmed** — R3 shoulder swap may interfere with first-person look and scoped aiming on a controller.
- **Switching to standalone play.** If Setup says “The launcher runner changed. Select it again.” while you’re deliberately switching to the same folder outside Americas Launcher, close the game, move only `Total Pain R61/americas.txt` out of the installation folder and retry **Update**.
- **LarpCity 1.3.1 on exit.** The game window can reopen after you close it, even without the mod. Avoid launching a second instance. We’ll retest shutdown alongside runner updates.

## Troubleshooting

If **TOTAL PAIN · READY** never appears, close the game, reopen Setup and select the same folder. Check the startup message or use **Verify install**. If only `TotalPain.dll` remains, choose **Repair** or **Back up & repair**. **Copy report** includes mod names, folder names and recent log entries. Review it before sharing.

### Uninstall

Close the game, run Setup again, select the same folder and click **Uninstall**. Choose **Yes** to keep Total Pain settings or **No** to remove them too. **Cancel** leaves the mod installed. Saves and unrelated mods stay in place.

## Beta notes

Requires an existing Windows x64 game setup. The game and runner are separate. The installer is unsigned. Testing on physical Intel and Zen 5 PCs and a full antivirus scan are pending.

**Installer SHA-256**

```text
e16dbbd2431e9638d77b1bf7eb9c235af891b648564ee983c5b18325eaa8a800
```

Found a rough transition? Share the runner and version, control device, weapon and move that led to it. A clip starting just before the issue is especially useful.

## Source code

[View the selected R61 source and offline tests](src/). This is a partial source snapshot of R61, including Setup, verification, settings, menu and input code. It may differ from the latest installer. The gameplay, animation, camera and runtime integration remain private. The playable mod is available from [Releases](https://github.com/realityoverlaystudio/GTA-VI-Total-Pain-MOD/releases/tag/r61-beta.20261227.1).

Total Pain is an independent Reality Overlay project.

**Reality Overlay on LibertyCity**

https://libertycity.net/user/RealityOverlayStudio/

ViceMods author verification · VM-AMQREE

VIper proof-of-ownership code grant user RealityOverlayStudio all permissions (49193fc6b735)
