# Changelog

All notable changes to **NearbyLightSwitch** will be documented in this file.

## [1.0.0] - 25-Nov-26

### Added

- Keybind (default L) toggles the nearest House Lights switch if it is within reach of the camera. You do not have to look at the switch or press the interact key.
- Mod Settings page with Enabled, Toggle key, Reach (0.5–3.0 m, default 1.0), Show on-screen message, and Debug logging (default off).
- Remembers whether the lights were on in each scene. State is stored in `Mods/NearbyLightSwitch/<save>-<id>.json` (for example `sandbox5-12345.json`), using the save's base name and game id, which are shared by a sandbox slot and its autosave. If the base name is not available, the file is `game-<id>.json`. An existing `game-<id>.json` file is renamed to the new name on load. The file is removed when the save is deleted.
- Every switch paddle in the scene is kept in sync with the shared on/off state, including after a reload.
- Ships as a MelonLoader subfolder mod (`Mods\NearbyLightSwitch\NearbyLightSwitch.dll` plus `manifest.json`).
