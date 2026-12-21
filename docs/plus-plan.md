# WTTG2+ in multiplayer: plan

How to get from "the mod starts on top of WTTG2+" (decision R146) to "both players share everything WTTG2+ adds, and the
director can use it". Written 21 Dec 2026 against WTTG2+ 1.615 and mod 0.15.2, protocol 1.14.

The facts about WTTG2+ come from reading a local decompile, not from play, unless marked otherwise. Game types and methods
are referred to by name only. The owner's first answers are decision R147. Section 9 lists the questions still open; the plan
uses the default given there until then, and each answer becomes a numbered decision in `decisions.md`.

## 1. Where we are

| | Original game | With WTTG2+ |
|---|---|---|
| Starts, hooks resolve | yes | yes, 481/481 in the real game |
| Solo director test | yes | yes: cameras, new websites, Noir sent by the director |
| Two players | smoke-tested up to 0.15.2, not since R146 | **never run** |
| WTTG2+'s own content shared | - | no |

The solo test has one world, so it says nothing about syncing.

### Known to break with two players

Found by reading the code; none has been seen in play yet. P0 (R148) addresses all five; the test with two people is still to come.

1. **A new killer disconnects the guest.** WTTG2+ numbers its enemies above the original `ENEMY_STATE` values. The guest
   refuses any value above `WorldState.MaxEnemyState` (6) as a protocol error and drops the connection. The full snapshot sent on
   a reconnect has the same check, so the guest cannot return while the visit lasts.
2. **The guest's world runs its own killers.** `GuestSchedulers` only holds back the original game's managers.
3. **Difficulty is lost.** Only the 1337 switch is sent. Casual and Nightmare start as Normal on the guest.
4. **Only one enemy is reported.** WTTG2+ can hold several enemies at once; we send the first.
5. **The Breather card may bring somebody else.** In WTTG2+ a dead drop visit rotates between the Breather, the new female
   Noir and, once released, Delfalco.

## 2. Principles

- **One build, WTTG2+ optional.** Nothing here may change how the original game plays. WTTG2+ code stays behind
  `GameCompat` or a class that is only touched when `GameCompat.Plus` is true.
- **The host's game stays the only real one.** WTTG2+'s timers, random rolls, items and PC run on the host. The guest shows
  the result and sends requests. Hacker vs Hacker remains the exception.
- **Call WTTG2+'s own entry points, do not rebuild its enemies.** Each has a manager with a release method, a timer and a
  spawn step. A card moves that along, so WTTG2+'s own rules for surviving still hold.
- **Let WTTG2+ clean up after itself.** Its visits hold a named enemy state and often a named power lock. We never clear those
  except to end a visit that we know is stuck.
- **Data in Core, game calls in Game.** Cards, categories, rules and messages are Core and unit-tested.
- **One enemy at a time.** Each is finished and playtested by two people before the next starts.
- **Nothing of WTTG2+ enters this repository**: no code, assets or copied texts. Card names and help are our own words.

## 3. What WTTG2+ adds

### Enemies

"Released" means its timer starts; the visit comes later.

| Enemy | Released by | The visit | How the hacker survives |
|---|---|---|---|
| **Bomb Maker** (`BombMakerManager`) | visiting his site | takes sulphur on a timer; also a visit at the desk | have sulphur in stock; a locked keypad delays him |
| **Kidnapper** (`KidnapperManager`) | the first key | checks how many lights are on while the hacker is at the PC or out in the building; a second form comes with a power cut | keep enough lights on; after a power cut, hide with the flashlight off |
| **Executioner** (`EXEManager`) | the VoIP app appearing, 31 to 58 min in; at once on 1337 and Nightmare | patrols the hallway while the hacker is at the PC | make no sound (website music, radio, too many clicks) and stay away from the door |
| **Tanner** (`TannerManager`) | enough DOS coins spent in the shops (sooner on 1337 and Nightmare); some virus wipes count too | knocks at the window, or hunts at the main door | look through the peephole in time, or have the keypad locked |
| **Delfalco** (`DelfalcoBehaviour`) | visiting his site; at once on 1337 and Nightmare | chases in the stairwell, patrols the alleyway, and searches the apartment once he knows it | outrun him; hide during the search |
| **New Noir pair** (`FemaleNoirBehavior`, `MaleNoirBehavior`) | dead drop visits; power cuts, likelier with each key | a "come closer, don't move" game in the alley or on floor 8 | follow her instructions; do not run or crouch |
| **Breather by phone** (`PhoneManager`) | the night's threats beginning | the phone rings in the apartment; too many ignored calls bring him | answer the calls |
| **Lucas's laser** (`LucasLaserManager`) | Lucas's own code (`HitManManager`), so it is a variant of his visit | a laser sweeps the apartment | stay out of it |

On Casual almost all of them are switched off. The Halloween event switches the Kidnapper off. The tarot card Vengeance can
remove an enemy for the rest of the night.

### Everything else

| Part | What matters for syncing |
|---|---|
| **Elevator** (`CustomElevatorManager`) | a cabin that moves, with doors; one ride in 100 ends in death by WTTG2+'s own joke |
| **Keypad** (`KeypadManager`) | a second lock on the main door that unlocks itself; several enemies test it |
| **Items** | sulphur, router, tarot cards, cameras, keypad, strong flashlight, two better remote VPNs |
| **30 tarot cards** (`TarotManager`) | speed, enemy immunity, blackouts, hacks, coins, keys, shop stock, summoned enemies |
| **PC** | The Swan (a countdown that must be answered), botnet, radio, VoIP, CamHook, door log, new websites and viruses |
| **New hacks** | DOS attack, vape attack, node hexer variants, cloud grid |
| **Difficulty** | Casual, Normal, 1337, Nightmare, and Hacker Mode, a separate game without enemies |
| **Twitch polls** | nine chat votes (coins, hacks, wifi, viruses, keys, tarot refill and others) that change the host's game |
| **Events** | Christmas (19 Dec to 7 Jan, so active now), New Year, Easter, April Fools and Halloween, chosen by each PC's own date |
| **Statistics, trophies** | saved per PC, outside the save file |

## 4. Shared foundations

### 4.1 A capability list instead of "is it WTTG2+?"

On joining, the host sends a list of what this game can do: the enemies present, the cards available, the keypad, the
elevator, tarot and so on. The guest's UI is built from that list. The original game sends the original list, so nothing
extra is shown there. If a WTTG2+ update breaks one hook, only that feature disappears instead of the whole session failing.

### 4.2 Enemy adapters

Each new enemy gets one small adapter with the same five jobs:

| Job | Side |
|---|---|
| which manager methods to hold back | guest |
| state: absent, waiting (with timer), released, visiting (with step), removed | host reads, guest shows |
| figures to mirror: transform, animator, visible parts, lights, sounds | host reads, guest drives |
| start: release, hurry, or spawn now, and why not if refused | host, for the director |
| end: normal, killed, or stuck | host |

The figures reuse `ActorRegistry`. Hallway sounds need care: the Executioner and Kidnapper are mostly *heard*, through moving
sound sources without a figure.

### 4.3 Protocol 1.15

- Enemy state: accept WTTG2+'s values when the session runs on WTTG2+, and add the full set of active enemies next to the old
  single value.
- Difficulty as its own field next to the old 1337 flag, sent before the guest's world loads. Several WTTG2+ managers read it
  while they are being created, so setting it later has no effect.
- New messages: capability list, enemy states, building state (elevator, keypad), and a card list for the deck.
- `RequiredGuestMinor` rises only for sessions on WTTG2+. An older guest can still join an original game wherever it can today.

## 5. The director's tool kit

Costs are first guesses for playtesting, on today's scale (Knock 1, Doll maker 8). "Hurry" shortens a running timer.

| Card | Kind | Cost | Built on | Extra rule |
|---|---|---|---|---|
| Phone call | Scare | 1 | the phone's ring, without an enemy | - |
| Distant explosion / laugh | Scare | 1 | the Bomb Maker's sounds | - |
| Whistle in the hall | Scare | 1 | the Executioner's or Delfalco's sound | - |
| Window knock | Scare | 2 | Tanner's window visit | hacker at the PC |
| Move the elevator | Scare | 1 | `CustomElevatorManager.CallElevator` | nobody riding |
| Pop the keypad | Nuisance | 2 | `KeypadManager.EnemyChangedKeypad` | keypad owned; no deadly card for 60 s |
| Start The Swan | Nuisance | 4 | `ActivateTheSwan` | once per run |
| Special hack | Nuisance | 4 | `HackerManager`'s custom hacks | same rules as Hacker attack |
| Breather's call | Lethal | 3 | `PhoneManager` | hacker in the main room |
| Bomb Maker | Lethal | 5 | release, then hurry | the hacker must have had time to buy sulphur |
| Kidnapper: lights check | Lethal | 5 | release, then hurry | - |
| Kidnapper: blackout | Lethal | 6 | `AddKidnapperPowerEvent` | power on, main door closed |
| Executioner | Lethal | 6 | patrol stage | hacker at the PC |
| Tanner | Lethal | 6 | the hunt at the door | hacker at the PC |
| Delfalco: stairwell | Lethal | 5 | `ReleaseMe`, chase stage | trap: outside |
| Delfalco: apartment | Lethal | 8 | `CalledDelfalco` | once per run: he knows the apartment from then on |
| New Noir | Lethal | 5 | `Stage8thFloor`, `SpawnOnAlleywayEntry` | trap: dead drop or power cut |

- **Fairness.** Today's rules stay: opening grace, respites, one threat at a time, a cue before deadly cards. New: a card is
  refused while the hacker cannot possibly survive it (no sulphur ever offered, no time to hide).
- **Dead drop.** Breather, New Noir and Delfalco share one slot there. The director picks who is next, or leaves it to WTTG2+.
- **Tarot.** The director cannot draw tarot cards for the hacker (R147). The hacker's own draws are shown to the director.
- **Robot director.** It only uses cards that have been playtested by people; new ones are off for it at first.
- **Twitch.** Polls stay the host's own choice. Their results appear in the director's log. A poll result that starts a threat
  counts as the game's own threat for respites.

## 6. The new director console

The deck is one fixed list of 12 rows in a 372-unit column, and only ten of them have a key (Q to P). About 17 more cards do not
fit, so the console is rebuilt around choosing and watching instead of one long list. It must work the same with only the
original cards.

```
+--------------------------------------------------------------------------------+
| time  difficulty  power   BUDGET ●●●●●○○○   RESPITE 0:42   robot   connection   |
+--------------+-------------------------------------------+---------------------+
| THREAT BOARD |                                           | SCARE  NUISANCE     |
| Lucas  waits |                                           | KILLERS  PC  HOUSE  |
| Tanner asleep|        camera / the hacker's PC           |---------------------|
| Noir   HERE  |                                           | Q card  W card      |
|--------------|                                           | E card  R card  ... |
| MAP  PC  LOG |                                           |---------------------|
|              |                                           | selected card:      |
|              |                                           | what it does,       |
|              |                                           | how he survives,    |
|              |                                           | why not now         |
|              |                                           | AIM  target  SEND   |
+--------------+-------------------------------------------+---------------------+
| cameras 1-9                     | ARMED TRAPS   | FAVOURITES F1-style slots    |
+--------------------------------------------------------------------------------+
```

- **Categories** as tabs with card tiles. Tab switches the category, Q to P pick a tile in it. Favourites get mouse slots; their
  keys are settled later, because F4 to F11 are taken.
- **Detail pane** for the selected card: effect, how the hacker survives, cost, cooldown, and the exact reason when it is blocked.
- **Threat board**: every enemy in this game with its state and its timer (the host can switch the timers off). This also serves the Operator,
  in a version that shows only what the Operator is allowed to know.
- **Map** as the common way to aim: cult spots today; later the alley, floor 8, stairwell, window and door.
- **Hacker card**: location, at the PC or not, coins, sulphur, lights on, keypad, tarot effects. It decides which card makes sense.
- **Log** with filters, replacing short messages that are easy to miss.
- Built from the capability list and the card table: a new card is a table row plus a game call, with no layout work.
- Same style as now (flat dark panels, orange accent), uGUI from code, tested at 1280x720 and 1920x1080 and with the longest texts.

## 7. Phases

Size is relative: S, M, L. Each phase ends with a build that can be merged. "Test" is what must be seen by two people, on top of
unit tests and the hook check on both games.

### P0. Two players on WTTG2+ without breaking (M) - built, not yet played (R148)

- Fix the enemy state range (section 1, item 1) and send all active enemies.
- Hold back the guest's Bomb Maker, Kidnapper, Executioner, Tanner, Delfalco, new Noir, phone, laser, keypad timer, Swan, new
  hacks, Kidnapper roll in `PowerBehaviour`, dead drop rotation, Twitch and date events.
- Send the difficulty. Refuse Hacker Mode with a clear message.
- The guest's statistics, trophies and achievements do not count anything from a mirrored night.
- Capability list, first version.
- **Test:** 45 minutes in Operator and Director. The host meets at least two new killers; the guest stays connected, spawns none
  of its own, and shows a text such as "Tanner is here" even though he is still invisible.

### P1. The building (M)

- Elevator (position, doors, light, who rides), keypad, new doors and lights, the changed rooms in the camera list and map.
- The new items as far as the other player can see or carry them; deliveries in Guard mode.
- **Test:** both ride and call the elevator, the keypad agrees on both PCs, the cameras cover the changed rooms.

### P2. The enemies become visible (L, one step per enemy)

Order, from least to most moving parts: Executioner, Kidnapper, Tanner, Bomb Maker, new Noir pair, Delfalco, then phone and laser.

- Per enemy: adapter, figures and sounds, threat text, kill banner, an entry in the operator's log.
- **Test per enemy:** one survived visit and one death, watched live by the guest.

### P3. The new console (L)

Does not depend on P2 and can be done alongside it. Done on the original cards first.

- Core: card categories, card table by capability, favourites, threat board model. Then the console itself.
- The old deck is removed once the new one has everything it had, including the solo test and the robot switch.
- **Test:** a full Director night on the original game, and one on WTTG2+.

### P4. The director's new cards (L)

- Scares first, then nuisances, then one deadly card per enemy finished in P2. Traps and dead drop choice.
- Costs and cooldowns tuned from the playtests.
- **Test per card:** sent now, sent as a trap, refused with the right reason, cooldown and refund correct.

### P5. The PC and tarot (M)

- PC intel for the operator and director: The Swan, botnet, new hacks and viruses, tarot effects, Twitch results.
- The Assistant learns the new sites, items and killers, in our own words and only what the player has met.
- **Test:** a night with tarot cards and The Swan, compared on both screens.

### P6. Guard mode (L)

- Each enemy decides whether the guard can be a victim. Those that need the PC or the desk only ever target the hacker.
- Suitable for the guard: Delfalco (stairs, alley), new Noir (floor 8, alley), Kidnapper in the building.
- The kill sequences take over the local camera, so they run on the guard's PC, as for the original enemies.
- **Test per enemy:** the guard survives once and dies once; the hacker's game continues correctly.

### P7. Hacker vs Hacker (M)

- Both worlds need the same websites, keys, difficulty and events. Check the shared random seed against WTTG2+'s extra rolls.
- New rival attacks, taken from the P4 cards. Knock-out stays "a death loses" unless WTTG2+'s missing Continue can be replaced.
- **Test:** a full race with both death rules offered correctly.

Operator + anomalies needs no phase of its own; its anomalies must only be checked against the changed rooms, in P1.

## 8. Testing and risks

- **Every phase is also checked on the original game**, because both share the code.
- The smoke scenarios are written for the original game on Windows. P0 adds one for WTTG2+: start, wait, force each enemy, check that
  the guest is still connected.
- The check that resolves every hook against both games lives in the gitignored tool folder. It should become a documented
  developer tool, without any game files.

| Risk | What we do |
|---|---|
| WTTG2+ updates and moves things | capability list, startup hook check, tested version named in the README |
| Several enemies at once, which our "one threat" rules do not expect | the board tracks each; director cards still wait for all to be gone |
| Enemies steer by the *local* player's position and state | fine for the host; the reason P6 is late |
| Delayed timers fire after a visit was ended early | never end a visit halfway; hurry or refuse instead |
| 1 GB of extra assets slows loading on one PC | the guest reports ready; check the timeouts in P0 |
| Balance: too many deadly cards | respites stay global; costs tuned per playtest |
| WTTG2+'s source has no licence that we found | we install nothing and copy nothing; tell Nasko before a release |

## 9. Questions for the owner

Answered on 21 Dec 2026 (R147): the director sees the enemies' timers; WTTG2+'s killers come by themselves unless "only the
director sends threats" is on; the director draws no tarot cards; the new console replaces the old one in the original game too.

Still open:

| # | Question | Default |
|---|---|---|
| 1 | Twitch polls during multiplayer? | allowed, host only |
| 2 | Date events (Halloween and so on) | the host's date counts for both |
| 3 | Elevator's 1 in 100 death ride | off in multiplayer |
| 4 | Hacker Mode in multiplayer? | not supported |
