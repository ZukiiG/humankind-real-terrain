# Humankind Real Terrain

Keep HUMANKIND's detailed, full-color terrain visible when zooming out. The religion and influence views use the game's own terrain selection. Ordinary yield icons fade at the original paper-map zoom. District placement feedback stays visible.

Version 1.0.4 is a BepInEx 5 plugin.

## Installation

1. Close HUMANKIND.
2. If needed, install [BepInEx 5.4.21](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.21) beside `Humankind.exe`. Launch the game once, then close it.
3. Extract the mod archive and copy only `RealTerrain.dll` into `BepInEx\plugins` in the game folder. Replace any previous copy.
4. Launch HUMANKIND and press **F11**.

## Usage

Enable **Use realistic terrain**, set the maximum zoom ratio to **1.00**, then select **Apply and save**. Lower the maximum ratio to let the paper map take over earlier. **Restore vanilla** disables the override and saves that choice.

The configuration file is `BepInEx\config\local.humankind.realterrain.cfg`. Existing settings are compatible. To change the menu key, edit the file while the game is closed.

## Uninstall

Close the game and remove `BepInEx\plugins\RealTerrain.dll`. The settings file is optional.

## Troubleshooting

Check `BepInEx\LogOutput.log` for Humankind Real Terrain messages. Confirm that BepInEx loaded and only one copy of the plugin is installed. Replace the DLL with your backup to roll back.

## Source and build

The source is in `Source\RealTerrain.cs`. With BepInEx installed, run `Build.ps1 -GamePath "C:\Path\To\HUMANKIND"` from the project directory on Windows.

## Credits

Created by OpenAI Codex in collaboration with ZukiiG, who guided the design and features.
