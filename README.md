# QuackTools

Host administration and diagnostics for Quack Hunters Demo, built on [QuackAPI](https://github.com/TagGodOnYT/QuackAPI).

## Build

Build QuackAPI first (commit 19a38db or later). Install MelonLoader in the game and use the .NET Framework 4.8 targeting pack. QuackTools references the deployed Mods/QuackAPI.dll and local game assemblies; it does not ship them. Override GamePath or QuackApiPath via MSBuild properties if needed. A successful build deploys QuackTools.dll to Mods unless DeployMod=false.

## Use

Press F8 to toggle the local IMGUI panel. Players and moderation are only available when QuackAPI confirms live local host authority.

- Players: select a connection, search by display name or connection ID, inspect identity, duration, avatar, health, position, rotation and inventory queries.
- Moderation: confirmed kicks and opt-in permanent or temporary bans. Actions are delegated to QuackAPI; reasons remain local. No automatic ban enablement. Test with consenting players first.
- Bans: list local records and remove them while offline or hosting.
- Status: local network state and API availability.

Inventory uses manually entered game-defined container and item IDs; no enumeration or mutation yet. Unknown or failed queries show Unavailable. Menu input uses Unity legacy Input and cursor unlock; the game may still process movement/clicks, so test in a safe lobby. The initial UI is not runtime-tested. No gameplay cheats, remote commands, or moderation in other hosts' lobbies.
