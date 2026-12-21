# AGENTS.md

BepInEx 5 / HarmonyX plugin that adds two-player asymmetric multiplayer to *Welcome to the Game II* (Unity 2018, Mono).
User-facing behaviour is in `README.md`; the docs index is `docs/README.md`.

## Hard rules

- **Never push to `main`.** Every change goes through a pull request: branch from an up-to-date `main`, commit, push the
  branch, open a PR.
- **No game content in the repository**: no game code, decompiled sources, DLLs or assets, not even snippets in comments,
  docs or PR text. Refer to game types and methods by name only.
- **No personal names or user-profile paths** in committed files.
- **Never edit the game's files.** The install only ever gets BepInEx and the mod; fix game bugs with Harmony patches.
- `GamePaths.props`, `.cache-tools/` (local decompile) and `reference/` are gitignored on purpose. Do not force-add them.

## Build and test

Building the plugin needs the game with BepInEx 5 installed. Set `GameDir` in `GamePaths.props` (copy the `.example`) or
the environment variable `WTTG2_GAME_DIR`.

| Task | Command |
|---|---|
| Build the plugin | `dotnet build src/WTTG2MP/WTTG2MP.csproj -c Release` |
| Compile Core and its tests (no game needed) | `dotnet build tests/WTTG2MP.Core.Tests -c Release` |
| Run the unit tests (Windows) | `dotnet test tests/WTTG2MP.Core.Tests` |
| Build and test everything (Windows) | `tools\build.ps1 -Test` |
| In-game smoke test (Windows) | `tools\smoke.ps1 -Scenario <name>` (scenarios are listed at the top of the script) |

- On Linux both projects compile, but the tests target `net48` and do not run there, and the `tools/*.ps1` scripts assume
  Windows. Say in the PR that the tests were not run.
- There is no CI, so list in the PR what you built, ran and could not run.
- `tools\deploy.ps1` and the smoke tests write to the real game install or start the game; run them only when asked.

## Layout

- `src/WTTG2MP/Core`: rules, protocol, transport and state. **No Unity, Harmony or game types**: the test project compiles
  these files without them, so a leak breaks its build.
- `src/WTTG2MP/Game`: the Unity side (patches, modes, UI, Steam, smoke scenarios).
- `tests/WTTG2MP.Core.Tests`: xUnit tests for Core. Put logic in Core where possible so it can be tested.

## Code constraints

- C# 7.3 on `net35`: no nullable reference types, `async`/`await`, `Span` or `ValueTuple`. Core is also built for `net48`
  by the tests, so a passing test build does not prove that the plugin compiles.
- All mod UI is uGUI built from code: no asset bundles, no new IMGUI windows.

## Things that are easy to break

- **WTTG2+**: one build runs on the original game and on the WTTG2+ mod, which replaces `Assembly-CSharp`. Members that differ go
  through `Game/GameCompat.cs` (R146), never a direct reference: that compiles, but throws in WTTG2+.
- **Authority**: the host's game is the only real simulation. The guest mirrors it and sends requests that the host
  validates. Hacker vs Hacker is the exception: each side runs its own world.
- **Saves**: a guest's single-player save must never be written or deleted (`Game/Patches/Saves.cs`).
- **Hooks**: register every Harmony target and reflected game member in `Game/HookTargets.cs`, so the startup audit
  catches a missing one (`hook audit: N/N resolved` in the log).
- **Protocol** (`Core/Protocol/MsgType.cs`): on a wire change, raise `ProtoMinor` and extend its history comment. Append
  new fields at the end, keep message types in their subsystem's range, and raise `RequiredGuestMinor` only for modes an
  older guest can no longer play.
- **Version**: `ModVersion` in `Directory.Build.props` and `Plugin.Version` in `Game/Plugin.cs` must match; packaging
  fails otherwise.

## Docs

- `docs/decisions.md` records design decisions. Comments cite them as `R<number>`, so search there before changing
  behaviour that looks odd, and add the next number for a new design decision.
- `docs/playtests.md` holds test results, newest first. Record only runs that really happened.
- The docs mention files that are not public (`CLAUDE.md`, `docs/code-map.md`, `docs/reviews/`); do not look for them.
- `docs/decompile.md` explains how to regenerate and use the local decompile of the game.
