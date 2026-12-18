# Humankind Real Terrain

Optional BepInEx 5 camera plugin, version 1.0.1 release candidate. Keeps the realistic terrain feature selected up to a configurable camera zoom ratio. It preserves the other render feature flags.

## Installation

### 1. Install BepInEx

If you already have BepInEx installed, skip to step 2.

1. Download [BepInEx 5.4.21](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.21).
2. Extract the ZIP into your HUMANKIND installation folder, alongside `Humankind.exe`.
3. Start HUMANKIND once, then close it.

Your game folder should now contain a `BepInEx` folder.

### 2. Install the mod

1. Download this repository using **Code → Download ZIP**.
2. Extract the downloaded ZIP.
3. Find `RealTerrain.dll` in the extracted folder.
4. Copy it into your game's `BepInEx\plugins` folder.

Your folder structure should look like this.

```text
HUMANKIND/
└── BepInEx/
    └── plugins/
        └── RealTerrain.dll
```

**Updating an existing installation?** Close the game and replace the old DLL. Keep only one copy of each mod.

### 3. Start the game

Launch HUMANKIND normally through Epic Games or Steam. Press **F11** to open Humankind Real Terrain settings.

### Changing settings

Press **F11** to adjust the maximum zoom ratio for realistic terrain. Select **Apply and save** to keep your changes. Select **Restore vanilla** to return to the original map appearance.

## Uninstalling

1. Close HUMANKIND.
2. Remove `RealTerrain.dll` from `BepInEx\plugins`.
3. Start the game normally.

## Troubleshooting

If the mod doesn't appear to work, check that

- BepInEx is installed in the correct game folder.
- The DLL is inside `BepInEx\plugins`.
- You don't have multiple copies of the mod.
- You're using BepInEx 5.4.21 or a compatible version.

For troubleshooting, check `BepInEx\LogOutput.log`.

### Version compatibility

BepInEx 5.4.21 is the recommended version. Both mods also passed standalone checks with 5.4.23.6. Live gameplay on that version remains untested. Earlier versions and BepInEx 6 are untested.

## Validation

The plugin was compiled and its Harmony patches resolved against one local Windows installation. A standalone test verified that terrain flag changes preserve unrelated bits and restore the original flags. Live rendering and zoom behavior still need a gameplay check.

## Source and build

The source is in `Source\RealTerrain.cs`. On Windows PowerShell, run `Build.ps1 -GamePath "C:\Path\To\HUMANKIND"` with a local game installation and BepInEx. The script compiles an optimized DLL beside the script. No game or BepInEx assemblies are included.
