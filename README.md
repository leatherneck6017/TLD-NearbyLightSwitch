# NearbyLightSwitch

[![Total Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-NearbyLightSwitch/total.svg?label=total%20downloads)](https://github.com/leatherneck6017/TLD-NearbyLightSwitch/releases)
[![Latest Downloads](https://img.shields.io/github/downloads/leatherneck6017/TLD-NearbyLightSwitch/latest/total.svg?label=latest%20downloads)](https://github.com/leatherneck6017/TLD-NearbyLightSwitch/releases/latest)

<img width="960" height="540" alt="Nearby Light Switch" src="imgs/thumbnail.png" />

Ever walk into a dark cabin, know the light switch is right there on the wall, and still have to burn a match just to find it? NearbyLightSwitch is here to help!

NearbyLightSwitch is a small companion to [House Lights](https://github.com/DemonBunnyBon/tld-house-lights) for The Long Dark. It adds a keybind that toggles the nearest House Lights switch when you are within reach of it, so you do not have to hunt for the switch in the dark. It also remembers whether the lights were on in each scene and restores that when you come back.

This mod does not turn the lights on by itself. It needs House Lights (originally by Xpazeman, currently maintained by DemonBunnyBon / Marcy), which makes the interior switches work by hooking the game's aurora lighting.

## Features

- Configurable keybind (default **L**) toggles the nearest House Lights switch if it is within reach of the camera. You do not have to look at the switch or press the interact key.
- Configurable reach, default 1 meter (a little over 3 feet).
- Uses the same toggle path, paddle flip, and click sound as a House Lights click, and keeps every switch paddle in the scene matching the shared on/off state.
- Remembers the lights-on state per scene in the current save. House Lights resets the lights to off whenever a scene loads; this mod restores the saved state after that, and records changes from the key, a click, or House Lights' `thl` command.
- Optional on-screen HUD message when the lights turn on or off, and when no switch is within reach.

## Requirements

- The Long Dark (tested on v2.60)
- MelonLoader v0.7.2
- ModSettings
- [House Lights](https://github.com/DemonBunnyBon/tld-house-lights) (2.9.x recommended)

## Installation

1. Install MelonLoader v0.7.2 for The Long Dark if you have not already.
2. Install ModSettings and House Lights if you have not already.
3. Copy the `NearbyLightSwitch` folder into your game's `Mods` folder (for example, `E:\SteamLibrary\steamapps\common\TheLongDark\Mods`), so it looks like this:

   ```
   TheLongDark
   └── Mods
       └── NearbyLightSwitch
           ├── NearbyLightSwitch.dll
           └── manifest.json
   ```

   MelonLoader only loads a mod in a subfolder when `manifest.json` is next to the DLL, so keep both files together.

   If you already have a loose `NearbyLightSwitch.dll` sitting directly in `Mods`, delete that file so MelonLoader does not load both copies. If a `Mods/NearbyLightSwitch` folder is already there from earlier testing, copy the new files into it rather than replacing the folder; that folder also holds your per-scene light state (`<save>-<id>.json`).
4. Launch the game.

If House Lights is missing, NearbyLightSwitch logs one warning and stays idle.

## Settings

Open OPTIONS > MOD SETTINGS > NEARBY LIGHT SWITCH.

- **Enabled** (default on): the keybind toggles the nearest switch in reach. Per-scene save and paddle sync still run when this is off, so lights stay as you left them.
- **Toggle key** (default L): the key that toggles the nearest switch. L is not a vanilla bind in 2.60; change it if you have remapped something to L.
- **Reach (meters)** (default 1.0, range 0.5–3.0): how far from the camera a switch can be and still toggle.
- **Show on-screen message** (default on): a short HUD message when the lights turn on or off, and when no switch is within reach.
- **Debug logging** (default off): writes a startup summary plus a line for each toggle, restore, save, and load to the MelonLoader log. Turn it on if you are tracking down a problem.

Per-scene state is stored in `Mods/NearbyLightSwitch/<save>-<id>.json` (for example `sandbox5-12345.json`), using the save's base name and game id (the same id is used for a sandbox save and its autosave). If the base name is not available, the file is `game-<id>.json`. That file is removed when the save is deleted.

## Credits

House Lights was created by [Xpazeman](https://github.com/Xpazeman/tld-house-lights) and is currently maintained by [DemonBunnyBon](https://github.com/DemonBunnyBon/tld-house-lights). NearbyLightSwitch is a companion to that mod and is not affiliated with its authors.

## Building from Source

1. Clone or open the project in Visual Studio / .NET SDK targeting `net6.0`.
2. Update `TLDPath` in `src/NearbyLightSwitch/NearbyLightSwitch.csproj` to point to your The Long Dark installation directory (currently set to `E:\SteamLibrary\steamapps\common\TheLongDark`).
3. Build the project so references from `$(TLDPath)\MelonLoader\net6\*.dll` and `$(TLDPath)\MelonLoader\Il2CppAssemblies\*.dll` resolve, along with `$(TLDPath)\Mods\ModSettings.dll`.
4. On a successful build, `BuildActions.targets` copies `NearbyLightSwitch.dll` and `manifest.json` into `Mods\NearbyLightSwitch\` automatically.

## Issues

If you encounter any, please report them on the [GitHub Issues](https://github.com/leatherneck6017/TLD-NearbyLightSwitch/issues) page or contact me directly on the [TLD Modding Discord](https://discord.gg/tldmodding) (@leatherneck6017).

## AI Disclaimer

AI tools were consulted during the development of this mod as part of my learning process for exploring The Long Dark's IL2CPP APIs and troubleshooting. All code was tested and verified in-game.

## License

This project is open source and available under the [MIT License](LICENSE.txt).
