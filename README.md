# QuackTools

Host administration and diagnostics for Quack Hunters Demo, built on [QuackAPI](https://github.com/TagGodOnYT/QuackAPI).

## Build

Build QuackAPI first (commit f9572d4 or later). Install MelonLoader in the game and use the .NET Framework 4.8 targeting pack. QuackTools references the deployed Mods/QuackAPI.dll and local game assemblies; it does not ship them. Override GamePath or QuackApiPath via MSBuild properties if needed. A successful build deploys QuackTools.dll to Mods unless DeployMod=false.

## Use

Press F8 to toggle the local IMGUI panel. Players and moderation are only available when QuackAPI confirms live local host authority.

- Players: select a connection, search by display name or connection ID, inspect identity, duration, avatar, health, position, rotation and inventory queries.
- Moderation: confirmed kicks and opt-in permanent or temporary bans. Actions are delegated to QuackAPI; reasons remain local. No automatic ban enablement. Test with consenting players first.
- Bans: list local records and remove them while offline or hosting.
- World: on-demand host object snapshot, searchable by ID, name or behaviour type; paginated list and selected object's details, including native item/creature state when available.
- Items: capture the native definition catalog, search by localized name, asset name, flags or ID, and inspect descriptions and stack limits. Available offline or while hosting.
- Activity: refresh or clear the last 256 records, filter by event kind or client ID, and view aggregated healing counts.
- Status: local network state and API availability.

Inventory container IDs can be discovered from the native setup; select a configured container and capture its slots. Inventory and world item snapshots resolve native display names when available, retaining numeric IDs as a fallback. The item catalog is explicitly captured; localization is not polled every frame. No inventory mutations yet. World and inventory snapshots require manual refresh and are not live controls. Unknown or failed queries show Unavailable. Menu input uses Unity legacy Input and cursor unlock; the game may still process movement/clicks, so test in a safe lobby. Kicking is confirmed by the maintainer; the world and health event panels are verified; local inventory slot enumeration and the opaque menu are verified; configured container discovery, aggregation, filters, native item/creature fields and the item catalog need validation. Banning still needs a persistence/reconnect test. No gameplay cheats, remote commands, or moderation in other hosts' lobbies.
