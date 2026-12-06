# Schedule I Gang Mod

Gangs for Schedule I: create a gang at the gang board, claim districts, run turf wars, ambushes, backdoor deals, side quests, random events, and diplomacy. Gangs scale with story progress. Saved per save file.

**Status:** code written by sub-agents against the game's API as understood, not yet compiled or run. Items marked `// HOOK:` in the source must be checked against the real game before this works.

## Folder layout

- `src/Core/` shared data types and config
- `src/Systems/` gang logic (turf, raids, ambush, backdoor, events, diplomacy, side quests)
- `src/UI/` gang board and map overlay
- `src/Patches/` Harmony patches for game hooks (friend unlock, safehouse, save/load)
- `src/Plugin.cs` MelonLoader entry point
- `config/gangmod.json` tunable values (no recompile needed)
- `voice/` draft dialogue lines and voice notes

## Build (for you)

1. Install Schedule I and MelonLoader for the current game version.
2. Create a `lib` folder next to the `.csproj` and copy these from the game folder:
   - `MelonLoader.dll`
   - `0Harmony.dll`
   - `Assembly-CSharp.dll`
   - `UnityEngine.CoreModule.dll`
3. Build:

```powershell
dotnet build -c Release
```

4. The output `GangMod.dll` goes in the game's `Mods` folder.

## Test (for your brother)

1. Zip the mod folder (the built `GangMod.dll` and `config/gangmod.json`) and send it.
2. He copies `GangMod.dll` into `Mods` and copies `gangmod.json` into the MelonLoader config folder (or next to the DLL, if that's where the build puts it).
3. Launch the game, load a save, and check:
   - Friend offers to join once cash reaches $200, and the gang board unlocks.
   - Creating a gang works (name, color, members, cash).
   - Turf, spots, and map icons show gang control.
   - Turf wars, ambushes, backdoor deals, events, and diplomacy trigger.
   - Safehouse designation works.
   - Save, quit, and reload keeps gang state, and an old save still loads.

Report any crash or wrong behavior with the MelonLoader log file.

## Known gaps

- Every `// HOOK:` marker is unverified against the real game API.
- Voice lines are draft placeholders. Generate audio with TTSMaker (free tier). Verify its commercial terms before any public release.
- Public release needs a check of the developer's modding policy.
