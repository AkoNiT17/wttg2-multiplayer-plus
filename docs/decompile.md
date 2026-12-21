# Local decompile of the game

Fixing the game's own bugs means reading its code. A local decompile and a few scene-reading scripts sit in
`.cache-tools/` at the repository root. That folder is gitignored and is **never committed** (see the rules in
`README.md`: no game code, decompiled sources or game files in this repository). It exists only on the machine that made it;
anyone else regenerates it with the steps below.

## What is there

| Path | Contents |
|---|---|
| `.cache-tools/decomp/` | `WTTG2_Data/Managed/Assembly-CSharp.dll` decompiled to a C# project (about 570 files): all of the game's own logic (managers, enemies, the computer, lights, `DistanceLOD`, `LightFadeLOD`, quality hooks). |
| `.cache-tools/fp/` | `Assembly-CSharp-firstpass.dll`: third-party plugins (HxVolumetric lighting, Steamworks, Unity standard assets). |
| `.cache-tools/ilspycmd/` | The decompiler (`ilspycmd`, a local .NET tool). |
| `.cache-tools/venv/` | Python venv with UnityPy, for reading scene data (`level*`, `globalgamemanagers`) without extracting assets. |
| `.cache-tools/scripts/` | Our own read-only scripts: `scan.py` (quality presets, light counts by type/shadows), `lights.py` (lights and cameras with their components per level), `gfx.py` (render path, occlusion data, shadow map sizes and ranges). |
| `.cache-tools/home`, `.cache-tools/run` | Scratch HOME / XDG_RUNTIME_DIR for the dotnet CLI in the sandbox. |

Not decompiled: the engine (`UnityPlayer.dll` is native), shaders, models, textures and audio.
Scene numbering: `level2` is the main camera setup (`mainCamera` with HxVolumetric and post-processing), `level3` the
computer UI, `level4` the apartment building.

## Regenerate

```bash
G="$HOME/.local/share/Steam/steamapps/common/Welcome to the Game II"   # or your install
mkdir -p .cache-tools/home .cache-tools/run
export HOME=$PWD/.cache-tools/home XDG_RUNTIME_DIR=$PWD/.cache-tools/run \
       DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_ROLL_FORWARD=Major
dotnet tool install ilspycmd --tool-path .cache-tools/ilspycmd
.cache-tools/ilspycmd/ilspycmd -p -o .cache-tools/decomp "$G/WTTG2_Data/Managed/Assembly-CSharp.dll"
.cache-tools/ilspycmd/ilspycmd -p -o .cache-tools/fp     "$G/WTTG2_Data/Managed/Assembly-CSharp-firstpass.dll"

python3 -m venv .cache-tools/venv && .cache-tools/venv/bin/pip install UnityPy
.cache-tools/venv/bin/python -I .cache-tools/scripts/scan.py "$G/WTTG2_Data" level4
```

`DOTNET_ROLL_FORWARD=Major` lets ilspycmd run on a newer SDK than it targets. Run Python with `-I` so nothing next to the
game data is imported.

## Using it for game bug fixes

- Fix game bugs as Harmony patches in the mod (`src/WTTG2MP/Game/Patches`), never by editing the game's DLLs or data:
  the install is only ever changed to add BepInEx and the mod.
- Name game types and methods in code and docs; do not paste decompiled code into the repository.
- After a game update, regenerate the decompile and check the hook audit in the log (`hook audit: N/N resolved`).
