# WTTG2++

**Two mods for *Welcome to the Game II*, becoming one:** the new content of WTTG2+ and a second player to share it with.

WTTG2++ starts from the multiplayer mod [Night Shift](https://github.com/Lovkar-Squid/wttg2-multiplayer). It works on its own
with the original game, and is being made to work on top of an installed WTTG2+, for those who want that mod's content in
multiplayer. Night Shift is the foundation, not the goal: expect this project to move away from it over time.

> **Early development.** There is no release yet. What you can build today is the multiplayer mod with the changes listed
> below. Playing it together with WTTG2+ is not ready. In the game and in file names it still uses its old names
> ("WTTG2 Multiplayer-Night Shift", `WTTG2MP`).

## Where the project stands

| Part | Source | State |
|---|---|---|
| Two-player modes over Steam | Night Shift 0.15.2 | Working, beta |
| Assistant window, optional cheats | Night Shift 0.15.2 | Working, beta |
| Fixes and additions of this fork | WTTG2++ | Working, beta |
| Running on top of WTTG2+ 1.615 | WTTG2++ | In progress: starts and plays in the solo test, not yet tried with two players |
| Sharing WTTG2+'s new killers, items and difficulty levels between the players | WTTG2++ | [Planned](docs/plus-plan.md) |

**Already different from Night Shift 0.15.2:**

- The director can be tried alone (solo test), send the cult to a spot picked on the map, and watch the hacker's PC screen
  live.
- The menu and console look like the game's own computer system.
- Interface colours: the F8 menu's **Interface Colours** window recolours every part of the mod — accent, surfaces,
  buttons, text, alerts, map markers and areas — with an interactive colour wheel (hue ring, saturation/brightness
  square) and a manual #RRGGBB field per colour. Changes apply live and are saved in wttg2mp.cfg [Theme]; a button
  restores the defaults.
- Director: a new **Slow internet** card (the hacker's browser loads pages 1.5x slower for 30 s, cooldown 200 s) and
  **Blackout** is refused while the hacker is at the PC on The Rule Of Three (and its WTTG2+ puzzle variants).
- Fixes for the game itself: dead pages and wiki links in the browser, stuck modifier keys, and walking that was drawn at
  50 fps whatever the frame rate.
- Esc skips the intro.
- The Assistant and the operator's PC tab say when the night's threats have not begun yet.

## Playing together

One player hosts and is the hacker at the PC. The host picks what the second player does:

| Mode | The second player... |
|---|---|
| **Operator** | watches 27 security cameras, a building map and the hacker's PC status, and helps from afar with lights, locks and the breaker. Optional: spot and report anomalies before they drain the signal. |
| **Guard** | walks the building in person, fetches deliveries, places motion sensors, and can be hunted too. |
| **Director** | is the antagonist: buys the game's threats with points and sends them now or sets them as traps, within fair-play rules. A robot can take over. |
| **Hacker vs Hacker** | races the host on the same deep web, each in an apartment of their own, and spends DOS coins on attacks. |
| **Ghost test** | just walks around. For checking the connection. |

Except in Hacker vs Hacker, the host's game is the real one and the guest's world mirrors it. A guest's single-player save
is never written or deleted.

The **Assistant** (F6) also works in single player. It collects the keys, sites, wifi networks, tenants and threats you
have come across, takes notes, and has a trainer for Lucas's lock pick sound.

### Start a session

1. Both players start the game from Steam. They need to be Steam friends.
2. The host presses **F8** on the title screen, picks a mode, clicks **Host via Steam** and invites the friend.
3. The guest accepts the invite and waits on the title screen.
4. The host starts **New Game** or **Continue**. The guest's game follows by itself.

Without Steam, use the panel's **Direct IP / Tailscale** tab. Its password is not encryption, so use it only inside a VPN.

To try the Director alone, pick it in the F8 panel, press **Solo test** and start a New Game. **F4** switches between the
hacker and the director.

### Keys

| Key | Action |
|---|---|
| **F4** | Solo test: switch between hacker and director |
| **F5** | Hacker vs Hacker: attack window |
| **F6** | Assistant |
| **F7** | Show or hide the hacker feed (Guard) or the rival panel (Hacker vs Hacker) |
| **F8** | Multiplayer panel |
| **F9** | Cheats, when the host allows them |
| **F10** | Add your current view as an operator camera |
| **F11** | Debug overlay |

- **Operator console:** **1-9** cameras, **PageUp/PageDown** pages, **M** map or hacker's PC, **R** report an anomaly,
  **Tab** reference frame.
- **Director deck:** **Q-P** cards, **Enter** send, **Backspace** cancel a trap, **A** robot, **V** hacker's PC screen.

Keys and most other settings can be changed in `BepInEx\config\wttg2mp.cfg`.

## Getting it running

You need, on both PCs:

- Welcome to the Game II on Steam, with the same game version;
- Windows, 64-bit (Linux/Proton and Steam Deck are untested);
- [BepInEx 5 x64](https://github.com/BepInEx/BepInEx/releases) (not 6, not x86), unzipped into the game folder;
- the same build of this mod;
- WTTG2+ on both PCs or on neither. It is optional, and not included here.

There is no download yet, so build it yourself with a .NET SDK, version 8 or newer:

1. Copy `GamePaths.props.example` to `GamePaths.props` and set `GameDir` to your game folder.
2. Run `tools\build.ps1 -Test` to build the plugin and run the unit tests.
3. Run `tools\deploy.ps1` to copy the plugin into the game's `BepInEx\plugins\WTTG2MP\`.
4. For the second PC, run `tools\package.ps1` and unzip `dist\WTTG2MP-<version>.zip` into its game folder.

To remove the mod, delete `BepInEx\plugins\WTTG2MP`. The game's own files are never changed.

## When something goes wrong

- **No panel on the title screen:** check that BepInEx is version 5, x64, and that
  `BepInEx\plugins\WTTG2MP\WTTG2MP.dll` exists.
- **Steam is not available:** start the game from Steam while signed in.
- **Game builds or protocol versions differ:** update the game, and use the same build of the mod on both PCs.
- **Antivirus warning about `winhttp.dll`:** that file is BepInEx's loader, not part of this mod.

The mod has had little testing by people, and a game update can break it. See the
[known issues](docs/release/known-issues.md), written for Night Shift 0.15.2.

Report bugs in [this repository's issues](https://github.com/rainteaowl/wttg2-plus-plus/issues), not to the authors of the
original mods. Include the mode, what happened, and `BepInEx\LogOutput.log`. Logs can hold your Steam name and lobby
information, so check them before posting.

## Contributing

Pull requests are welcome. `src/WTTG2MP/Core` holds the logic that does not depend on the game, `src/WTTG2MP/Game` the Unity
side, and `tests/` the unit tests. Start with [AGENTS.md](AGENTS.md) for the rules and [docs/](docs/README.md) for the
design notes.

Never add game code, decompiled sources, DLLs or assets, neither the game's nor WTTG2+'s.

## Credits and licence

- **Lovkar** made [WTTG2 Multiplayer-Night Shift](https://github.com/Lovkar-Squid/wttg2-multiplayer), the foundation of this
  project. You can support that work on [Patreon](https://www.patreon.com/cw/Lovkar) or [Ko-fi](https://ko-fi.com/lovkar).
- **Nasko** ([nasko222](https://github.com/nasko222)) made WTTG2+.
- **FierceThundr** made [WTTG2 Assistant](https://fiercethundr.github.io/wttg2-assistant/), the web tool that inspired the
  Assistant window. None of its code, texts or data is used.
- [BepInEx](https://github.com/BepInEx/BepInEx) and [HarmonyX](https://github.com/BepInEx/HarmonyX) make the mod possible.
  They are not bundled.

The code in this repository is under the [MIT licence](LICENSE).

WTTG2++ is a free, unofficial fan project, not affiliated with or endorsed by Reflect Studios, who made *Welcome to the
Game II*. It contains no game files. It is also unrelated to the "WTTG2 Multiplayer" co-op mod by CringyG / RaiiNz.
