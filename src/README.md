# Total Pain R61 Beta · Selected source

These are the installer, verification, settings, menu and input components of the [R61 Beta VISE and Focus update](https://github.com/realityoverlaystudio/GTA-VI-Total-Pain-MOD/releases/tag/r61-beta). If you want to play, download **Total-Pain-R61-Setup.exe** from that release.

This is a partial source release. The gameplay and camera code, motion and grip systems, in-game integration, runtime bridge, animation data and packaging resources remain private. The public files alone cannot build the playable mod or reproduce the full installer.

## What you can inspect

| Files | What they do |
| --- | --- |
| [Engine.cs](Engine.cs), [Release.cs](Release.cs) | Check file hashes, stage installs, update and repair an installation, and uninstall the mod. |
| [Profiles.cs](Profiles.cs), [Americas.cs](Americas.cs) | Locate runners and resolve Americas Launcher selections. |
| [Setup.cs](Setup.cs), [Setup.xaml](Setup.xaml), [app.manifest](app.manifest) | Implement the Windows setup interface and declare the requested execution level. |
| [check_install.py](check_install.py) | Check the installed files, game location and packaged dependencies. Run Verify from Setup for a real installation. |
| [total_pain_settings.py](total_pain_settings.py) | Validate and save options, define menu pages and supply the controls guide. |
| [total_pain_ui.py](total_pain_ui.py) | Draw the menu, control prompts and ready notification. The internal editor is omitted. |
| [total_pain_input.py](total_pain_input.py) | Route keyboard and controller input for the menu, including focus changes and the runner overlay. |

## Check the code

From this directory on Windows, use Python 3.12 with Pillow 10.1 or later for the offline tests. They use temporary files and simulated inputs. No game, controller or live keyboard polling is required.

```text
python -B -m unittest -v test_review
```

With the .NET SDK and .NET Framework 4.8 targeting pack installed, compile the installer code as a review library.

```text
dotnet build Installer.Review.csproj -c Release
```

The review project and tests are provided for this snapshot. The library does not contain the gameplay payload or run Setup.

## Release match

We removed inactive C# build branches and rebuilt Setup locally with the original resources. The resulting executable matched the published installer byte for byte. Its SHA-256 is `95720c10a04382d5b9f3ae3929eb2d1e2f3d314c9ad8e116c9f116c528a6b105`.

The Python files come from the payload in that same installer, with line endings normalized and the internal editor renderer excluded. This snapshot covers the R61 VISE and Focus update only.
