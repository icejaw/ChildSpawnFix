# ChildSpawnTest

Use a dedicated test profile. This helper changes gameplay for the entire run. It blocks initial monsters, combat waves and enemy summons, including bosses required to progress. Players and friendly summons are unaffected.

1. Install BepInExPack and import the ChildSpawnTest ZIP as a local mod in r2modman. Leave other spawn control mods off, including the Blood Shrine stage test.
2. Start a solo run with Seekers of the Storm enabled. Get out of the pod and face a clear stretch of ground.
3. Press **F8** once for each Child. Aim slightly down if no clear location is available. Each Child is a real enemy and can attack.
4. Press **F9** to toggle ChildSpawnFix 0.1.3 or later. With the fix on, the fade starts after a brief delay. With it off, the game uses its original starting point. Chat shows the new mode. Press **F8** again to compare. Existing Children keep their current animation. The original setting returns at run end. F8 also works without the fix installed.
5. Press **F10** to kill all enemies on the stage, including offscreen Children. This leaves the fade setting and spawn suppression unchanged. The count goes to the BepInEx log to keep the recording clear.
6. Quit the run and disable ChildSpawnTest before regular play. The helper restores the previous combat director setting at run end.

## Controls

After first launch, edit `BepInEx/config/com.icejaw.childspawntest.cfg` and restart.

- `SpawnKey = F8` accepts a Unity KeyCode.
- `ToggleFixKey = F9` must be different from SpawnKey. If they match, spawning takes priority.
- `KillAllKey = F10` clears enemies during active play. Choose a separate key from spawning and toggling.
- `IncludeHostedRuns = false` keeps multiplayer unchanged. Set it to true only for an agreed host playtest. Only the host can spawn a Child. Enemy suppression affects everyone in the run.
