![Total Pain R61 Beta by Reality Overlay. A backward dive, two diving shootouts and a roll into aim.](media/total-pain-wide.webp)

# Total Pain — GTA VI Combat Mod

**R61 Beta · Expect some jank.** For now, we recommend playing as Jason.

Dive in slow motion, turn in midair and keep firing after you land. Total Pain adds Max Payne 3–style shootdodging, 360° ground aiming, combat rolls and dual pistols to GTA VI single-player on Windows.

[**Download R61 Beta**](https://github.com/realityoverlaystudio/GTA-VI-Total-Pain-MOD/releases/tag/r61-beta) · [Menu](#in-game-menu) · [Controls](#controls) · [Known issues](#known-issues-and-next-fixes) · [Reality Overlay Discord](https://discord.gg/cTsUg5QuBp)

**First dive** · Wait for **TOTAL PAIN · READY**, then move and double-tap **Space** or **Cross / A**. Release movement to stay down.

| Two pistols, two triggers | Aim from the ground |
| --- | --- |
| ![A pistol in each hand with separate ammo readouts](media/akimbo.gif) | ![Turning to aim from a lying position](media/ground-aim.gif) |

## Install

1. Close the game. Download **Total-Pain-R61-Setup.exe** from the **Releases** section of this repository.
2. Open Setup and select your **LMB**, **Vodka** or **LarpCity** folder. If you use Americas Launcher, choose the runner you normally play through. To browse manually, select the folder containing `vodka.exe` or `bin/larp.exe`.
3. Click **Install** for a fresh copy or **Update** to keep your settings. Setup verifies the files. Launch the game the way you normally do.
4. Wait for **TOTAL PAIN · READY** while the game has focus. The menu and weapon wheel may finish loading after your character appears. Total Pain starts enabled on a fresh install.

**Updating an earlier beta?** Select the same folder and click **Update**. If only `TotalPain.dll` remains, choose **Repair** or **Back up & repair** when prompted. Use **Verify** to check an existing installation.

## Compatibility

**Focus fix.** Total Pain no longer blocks the game’s Focus mode. We tested **Caps Lock** on Vodka. **L3 + R3** still needs a physical controller check. This build also fixes **error -301** when starting Vodka with VISE. **F3** opens Total Pain separately from the VISE menu.

**Using ModMee?** Update to **0.42.3**. Versions 0.42.0 and earlier can stop with an “outfit pool validation failed” error.

Setup detects LMB and portable Vodka through **Americas Launcher**. If the launcher switches Vodka folders, select the active folder when prompted.

**Vodka 0.9.2** starts new profiles with mods off. Enable **native mods** and **Total Pain** in the active profile. After a Vodka update, the first launch can take a while as shaders build. Leave the game open until **TOTAL PAIN · READY** appears.

**Tested on Vodka 0.9.2** with VISE 0.9.8, Kerosene and ModMee 0.42.3. We verified the ready banner, F3 menu, a right dive, getting up, rolling, Focus on and off with Caps Lock, and shoulder swap with C. This test skipped the full shader build.

**Earlier R61 tests.** We updated and launched **LMB 0.8.1** and **Vodka 0.7.7** through portable **Americas Launcher 3.5.7**. Both reached READY and supported the F3 menu and dives. We also reached READY on LarpCity 1.3.1. We haven’t retested LMB or LarpCity in game with the Focus fix. Setup accepts other LMB versions, but they remain untested.

If F3 triggers two actions, check whether you enabled the optional VISE examples `session_logger_hud` or `ui_kit_help`. Both also use F3.

**First launch on LMB** — Leave the game open while shaders build. This took about 13 minutes on our test PC. To quit, use **Pause → Exit Game**. On Zen 5, follow the `lmb.toml` instructions if Setup stops.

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

## Known issues and next fixes

- **Lucia’s pump shotgun.** Total Pain is tuned for Jason. During a backward dive, Lucia can aim down and behind her. Standing aim worked in our test.
- **F3 on Vodka.** Kerosene also uses F3 for Clean Recording, so pressing it can trigger both actions. Close the Total Pain menu before diving.
- **Switching to standalone play.** If Setup says “The launcher runner changed. Select it again.” while you’re deliberately switching to the same folder outside Americas Launcher, close the game, move only `Total Pain R61/americas.txt` out of the installation folder and retry **Update**.
- **Startup delay.** You can enter the world before the mod is ready. Wait for **TOTAL PAIN · READY** before trying F3 or a dive. We’re working on shortening that gap.
- **Getting up while moving.** We’ve had a report of a sudden right-leg kick when getting up from a face-down dive with WASD or the stick held. R61 includes a correction. We’re checking whether it still happens as walking resumes.
- **LarpCity 1.3.1 on exit.** The game window can reopen after you close it, even without the mod. Avoid launching a second instance. We’ll retest shutdown alongside runner updates.

**Our next test pass** will cover physical controller input, weapon pairing and reloading, plus full gameplay checks on Vodka 0.9.0 and LarpCity 1.4-rc.3 with this installer.

## Beta notes

- Requires an existing Windows x64 game setup. The game and runner are distributed separately.
- If F3 does nothing, close the runner's F10 overlay and focus the game. Wait for the ready banner. If it never appears, close the game and run **Verify** in Setup.
- The beta installer is unsigned. Compare its SHA-256 with the checksum in the corresponding release. Testing on physical Intel and Zen 5 systems and a full antivirus scan are pending.

Found a rough transition? Share the runner and version, control device, weapon and move that led to it. A clip starting just before the issue is especially useful.

## Source code

[View the selected R61 source and offline tests](src/). The installer, verification checks, settings, menu and input code are public. The gameplay, animation, camera and runtime integration remain private. The playable mod is available from [Releases](https://github.com/realityoverlaystudio/GTA-VI-Total-Pain-MOD/releases/tag/r61-beta).

Total Pain is an independent Reality Overlay project.

**Reality Overlay on LibertyCity**

https://libertycity.net/user/RealityOverlayStudio/
