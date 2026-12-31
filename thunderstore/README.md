# Child Spawn Fix

Ever seen a health bar floating over empty ground after a Child spawns? This mod brings the Child into view just as the spawn flash clears.

![Synchronized Child spawns with vanilla on the left and the earlier fade-in from ChildSpawnFix on the right.](https://raw.githubusercontent.com/icejaw/ChildSpawnFix/main/docs/spawn-comparison.gif)

The Child still fades in over the course of its original animation. The pose, particles, sound, and total spawn time stay the same. The fix leaves teleports, cloaking, and attack timing alone.

## Multiplayer

**Client-side only.** Install it to see the change on your screen. The host and other players can play without it.

## Installation

Install **ChildSpawnFix** with r2modman or Thunderstore Mod Manager and launch the game modded. The manager installs **BepInExPack** automatically.

For manual installation, install BepInExPack first, then copy the `ChildSpawnFix` folder from the ZIP's `BepInEx/plugins/` directory into your game's `BepInEx/plugins/` directory.

## Configuration

The fix is on by default. To restore the original fade, set `Enabled = false` under `[General]` in `BepInEx/config/com.icejaw.childspawnfix.cfg` and restart the game. The file appears after the first modded launch.
