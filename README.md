# ChildSpawnFix

Two independent Risk of Rain 2 plugins for BepInEx 5. The ZIPs in `dist/` each contain one plugin.

- [ChildSpawnFix](thunderstore/README.md) starts the Child's fade-in earlier on your client.
- [ChildSpawnTest](TestOnly/ChildSpawnTest/thunderstore/README.md) suppresses enemies and spawns a Child in view on F8. F9 toggles the fix for subsequent spawns. F10 kills all enemies on the stage. Keep it in a separate playtest profile. Boss suppression can prevent progression.

## How the reveal works

The Child uses a back-to-front material effect. Its PrintController animates the slice height from 4 to −1 over three seconds. The first part of that range hides the entire model. The fix adjusts the starting height and opening curve while keeping the original shader, endpoint and duration. It leaves the FrolicEnter gesture, spawn particles, sound, teleports and AI alone.

Version 1.0.1 preserves the first 0.8 seconds of the 1.0.0 fade. The sweep slows as the Child holds its arms out. It reaches the final visible part of the model about 0.46 seconds later than before, then continues past the model to the original three-second endpoint. The target is to finish the visible fade about 1.4 seconds after the flash, just before the arms drop. The exact frame depends on the pose and asset loading.

## Build

Use the .NET 11 SDK, Python 3.9+ and a local game installation. Set `ROR2_MANAGED_DIR` to the game's `Risk of Rain 2_Data/Managed` directory if Steam uses another library.

```sh
bash scripts/verify.sh
```

The script restores locked packages, builds both plugins with warnings treated as errors, checks the compiled fix against the installed game, simulates the helper and fix against simplified game objects, and verifies the two archives. The fix can also be built on its own with `dotnet build -c Release src/ChildSpawnFix`.

## Thunderstore release

Only upload the versioned `ChildSpawnFix` ZIP from `dist/`. The checksum stays alongside the ZIP. Keep ChildSpawnTest in the playtest profile.

For [Risk of Rain 2](https://thunderstore.io/c/riskofrain2/), select **Mods**, **Client-side**, **Enemies**, **Tweaks**, and **AI Generated**. The community requires the last category for mods made with AI tools.

## Playtest

Follow the [test helper instructions](TestOnly/ChildSpawnTest/thunderstore/README.md). Press F8, wait for the animation to finish, press F9, then press F8 again. With the fix on, check for a short pause followed by a visible fade-in. With it off, look for the original delay. Check that the fade continues while the arms are out and finishes just before they lower. Verify normal sound, particles, attack timing and teleport behavior. Test repeated keypresses, an obstructed view and a second run. Check that normal enemies return with the helper removed.
