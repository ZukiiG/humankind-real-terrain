# Humankind Real Terrain

Keep HUMANKIND's detailed, full-color terrain visible when zooming out. The game retains its normal terrain selection in the religion and influence views, and ordinary yield icons fade at the original paper-map zoom. District placement feedback stays visible.

Version 1.0.3 RC2 is a Windows BepInEx 5 plugin.

## Installation

1. Close HUMANKIND.
2. If BepInEx is not installed, download [BepInEx 5.4.21](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.21) and extract the Windows x64 Unity Mono package into the HUMANKIND folder beside `Humankind.exe`. Launch the game once, then close it.
3. Download this repository with **Code → Download ZIP** and extract it.
4. Copy `RealTerrain.dll` into `BepInEx\plugins` inside the game folder. Replace the old DLL if updating. Keep only one copy.
5. Launch HUMANKIND normally.

## Usage

Press **F11** to open the settings. Enable **Use realistic terrain**, set the maximum zoom ratio to **1.00**, then select **Apply and save**. The full-color terrain remains visible at all zoom levels outside the religion and influence views.

Lower the maximum ratio if you want the game to take over earlier. Religion and influence views follow the game's terrain selection automatically. Ordinary FIMS yield icons fade when the original camera layer would switch to paper. Placement feedback remains visible.

Select **Restore vanilla** to disable the override and save that choice.

## Uninstall

Close the game and remove `BepInEx\plugins\RealTerrain.dll`. The optional settings file is `BepInEx\config\local.humankind.realterrain.cfg`.

## Troubleshooting

If F11 does not open the menu, check that BepInEx loaded and that only one copy of the DLL is installed. Check `BepInEx\LogOutput.log` for Humankind Real Terrain messages. The menu key can be changed in the configuration file while the game is closed.

BepInEx 5.4.21 is the recommended version. Other versions, including BepInEx 6, have not been verified for this build.

## Source and validation

The source is in `Source\RealTerrain.cs`. On Windows, run `Build.ps1 -GamePath "C:\Path\To\HUMANKIND"` in PowerShell with BepInEx installed in the game folder.

The plugin compiled and passed standalone initialization, Harmony patch resolution and zoom threshold checks against the local game assemblies. The latest religion/influence and yield-fade changes still need an in-game visual check.
