# Humankind Real Terrain

Optional BepInEx 5 camera plugin, version 1.0.1 release candidate. Keeps the realistic terrain feature selected up to a configurable camera zoom ratio. It preserves the other render feature flags.

## Install

1. Close HUMANKIND and install BepInEx 5 for the game's Unity Mono build if needed.
2. Copy `RealTerrain.dll` into `BepInEx\plugins` in the game folder.
3. Launch the game and press F11 for settings.

The default maximum ratio is 1.00, which keeps realistic terrain at all zoom levels. Lower the slider to let the original camera layers take over above that ratio. Use Apply and save to keep the setting. Restore vanilla disables the override and saves that choice. The ratio is normalized from 0 to 1 and is not a world-space height.

Settings and the menu key are also in `BepInEx\config\local.humankind.realterrain.cfg`. If F11 conflicts with another plugin, change the key in that file while the game is closed.

## Remove

Close the game and remove `RealTerrain.dll` from the plugins folder. Remove the config file as well if you want to reset its settings.

## Validation

The plugin was compiled and its Harmony patches resolved against one local Windows installation. A standalone test verified that terrain flag changes preserve unrelated bits and restore the original flags. Live rendering and zoom behavior still need a gameplay check.

## Source and build

The source is in `Source\RealTerrain.cs`. On Windows PowerShell, run `Build.ps1 -GamePath "C:\Path\To\HUMANKIND"` with a local game installation and BepInEx. The script compiles an optimized DLL beside the script. No game or BepInEx assemblies are included.

## Requirements and BepInEx

Use [BepInEx 5.4.21](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.21), the version used to build the included DLL. The plugin targets BepInEx 5 for Unity Mono on Windows. The included DLL was also checked in a standalone .NET patch-resolution test using BepInEx 5.4.23.6. Both plugins also compiled against 5.4.23.6. Live Unity gameplay on that version remains untested. Earlier versions and BepInEx 6 are untested.

Follow the [official BepInEx installation guide](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_mono.html) if BepInEx is not already installed. Use the Windows Mono package matching the game architecture. Keep your working BepInEx installation if it already loads correctly.

The prebuilt DLL is included in this repository. You can download the repository as a ZIP and copy the DLL as described above. The source and build script are optional for installation.

