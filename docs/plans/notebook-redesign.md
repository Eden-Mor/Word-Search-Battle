# Plan: Notebook redesign (light + dark)

Status: **approved direction, ready to build**. Design: concept B "Notebook" on the canvas
<https://claude.ai/artifact/6uXHaFGrhk7rLbPtPgVHNV> (rows "B · Notebook, light" and "B · Notebook, dark").
Screenshots of today's UI: `design/screenshots/` in the main checkout (master, untracked).

Base branch: **`claude/leftover-fixes-ca0edc`** (7867aa8). It is the tip of the local stack
(issues #1, #6/#10, #18/#22, #8/#9/#11/#12, #7, the e2e fixes and the leftover fixes), none of it on master yet.
Work on a new local branch cut from it. Commit locally per phase; **do not push, merge or open a PR**.

---

## 1. Goal and scope

Reskin the Unity WebGL client as a graph-paper notebook, with a Day (light) and Night (dark) paper,
and add the screens the game is missing (a real Results screen, a merged Home). Gameplay, networking and
the server protocol stay as they are, apart from the small server change in §6.

In scope:
- Theme system (Day / Night / Match my device) replacing the free font- and background-colour settings.
- Fonts: Kalam (hand lettering), IBM Plex Mono (letters, codes), Inter (small body text).
- Screens: Home (Landing + ServerSelect merged), Lobby, Battle, Results, Settings,
  plus restyled countdown, error toast and reconnect banner.
- Player colours become six highlighter "markers" (§5).

Out of scope (leave as is, note in the final report): per-player "ready" states (the server has none; Ready still starts
the round), host-only settings and telling clients who the host is (that is #19, plan in
`docs/plans/issue-19-game-master-settings.md` on `claude/plans-19-15-39fd25`), accounts (#15),
phone-portrait layout, the Arcade and Party concepts.

## 2. Boards to build from

Each board is 1280×720 (16:9, the WebGL canvas). Light and dark are the same layout with different tokens.

| Board (canvas file) | Replaces | Notes |
|---|---|---|
| `NotebookHome` | Landing + ServerSelect | Name, "Start a new room", join by code, open rooms on a sticky note, settings button top right. |
| `NotebookLobby` | RoomSetup | Room code highlighted, theme checklist (12), word count circled (8/10/12/15), player roster with marker swatches, marker picker, "I'm ready!" (= start, see scope). |
| `NotebookBattle` | Game | Board card, marker strokes for finds, pen ellipse around the current drag, 2-column word checklist, tally per player, Leave. |
| `NotebookResults` | GameEndOverlay results | Winner circled, per-player bar + words found, round notes sticky, "New page, same friends" (= Restart), Back to lobby, Leave. |
| `NotebookSettings` | GameSettings (SettingsScreen) | Paper: Day / Night / Match my device; Sound: volume + mute. |
| `NotebookStates` | Countdown, ErrorToast, ReconnectBanner | Tape-strip reconnect banner, pink sticky error toast, circled 3-2-1 over a dimmed board. |

Copy on the boards is final unless it states something the client can't know (see §7 notes).

## 3. Theme tokens

| Token | Day | Night | Used for |
|---|---|---|---|
| paper | `#FBFCFE` | `#151B27` | full-screen background |
| grid | `#E3EBF5` | `#202939` | 1 px graph lines every 28 px |
| margin | `#F2A0A0` | `#7A3946` | 2 px vertical margin line at x = 88 |
| holes | `#E9EDF3` | `#0D1119` | punched holes (Home only) |
| ink | `#1F2A44` | `#E7ECF5` | main text, headings |
| soft | `#3E4A66` | `#B8C2D6` | secondary text |
| muted | `#556079` | `#93A0B8` | hints, status, labels |
| faint | `#7A849B` | `#76839B` | placeholders, empty seats |
| letter | `#1F2A44` | `#D5DCEA` | board letters (not found) |
| card | `#FFFFFF` | `#1C2433` | cards, inputs, secondary buttons |
| rule | `#C9D6E8` | `#2C3748` | ruled lines inside cards |
| border | `#1F2A44` | `#C9D2E3` | 2 px outlines on cards, buttons, inputs |
| shadow | `#1F2A44` | `#3A4660` | hard offset shadow (4,5) on buttons/cards |
| sticky | `#FFF6C2` | `#E9D98A` | sticky notes (text on them is always `onMarker`) |
| stickyRule | `#E5D88A` | `#CDBE6E` | lines on sticky notes |
| tape | `rgba(214,225,240,.85)` | `rgba(150,165,190,.9)` | tape strips |
| pen | `#2F5BEA` | `#8FB0FF` | circled choices, current-selection ellipse, typed name |
| ok | `#15803D` | `#6EE7A0` | "ready ✓" |
| empty | `#EEF2F7` | `#263042` | empty seat swatch |
| onMarker | `#1F2A44` | `#1F2A44` | any text on a marker, sticky or highlighter colour |
| markerAlpha | 0.70 | 0.90 | opacity of highlighter strokes on the board |
| errorSticky | `#FBC4C4` | `#FBC4C4` | error toast |

Primary button = marker fill (yellow `#FDE047`, or green `#86EFAC` for Ready) + border + offset shadow, text `onMarker`.
In Night, found letters on the board switch to `onMarker` (dark) so they stay readable on the stronger strokes.

## 4. Type

| Role | Font | Size at 1280×720 |
|---|---|---|
| Display (title, winner) | Kalam Bold | 76–84 |
| Screen headings | Kalam Bold | 40–52 |
| Section headings | Kalam Bold | 26–34 |
| Hand body, buttons | Kalam Regular/Bold | 18–28 |
| Board letters | IBM Plex Mono Medium | 19 (36 px cells, 16×16) |
| Codes, word list | IBM Plex Mono SemiBold | 15–40 |
| Small print | Inter Regular/Medium | 14–18 |

All three are SIL OFL. Put the TTFs under `Assets/Fonts/<Family>/` with their `OFL.txt`, and make TMP **dynamic**
font assets from them (an editor script, `TMP_FontAsset.CreateFontAsset`, is fine and works in batchmode).
Kalam lacks some symbols (✓ ← …): give each Kalam asset a fallback to Inter.

## 5. Markers (player colours)

The server keeps `KnownColor`. The client offers six, one per seat, and draws each as a marker:

| Marker | KnownColor sent | Hex drawn |
|---|---|---|
| Yellow | `Yellow` | `#FDE047` |
| Green | `LightGreen` | `#86EFAC` |
| Pink | `HotPink` | `#F9A8D4` |
| Blue | `LightSkyBlue` | `#93C5FD` |
| Orange | `Orange` | `#FDBA74` |
| Purple | `MediumPurple` | `#C4B5FD` |

- `ColorPickerManager`'s list of 16 becomes these 6. Rendering always goes through one lookup
  `MarkerPalette.ToColor(KnownColor)`; an unknown value falls back to the `System.Drawing` colour lerped 45% toward white.
- Server: `GameRoomManager` gives colourless players a random `KnownColor` from the whole enum at game start
  (around line 789 of `GameRoomManager.cs` on the base branch). Pick a free one from the same six instead,
  and only fall back to the whole enum if all six are taken. Put the six in one shared list (the shared project
  `WordSearchBattleShared` is the natural home, so client and server agree).

## 6. Architecture

The UI is UGUI (`TextMeshProUGUI`, `Image`), mostly in `GameScene.unity`, with some panels built at runtime
(`SettingsScreen`, `GameEndOverlay`, `ErrorToast`, `ReconnectBanner`). Keep that split, but **prefer prefabs and
runtime-built UI over large `GameScene.unity` edits**: the scene YAML is hard to review.

1. **Theme** – `NotebookTheme` (plain C#): two palettes holding the §3 tokens, `ThemeMode { Day, Night, MatchDevice }`,
   `Current` palette, and a `Changed` event. Mode is saved through `SettingsManager` (new key `Settings.Theme`,
   default `MatchDevice`). Remove the font-colour and background-colour settings, their keys, and
   `HighlightColor` once nothing reads them (`GridCell`, `WordListManager`, `PlayerListManager`, `BoardView` do today).
2. **Match my device** – a WebGL `.jslib` in `Assets/Plugins/WebGL/` exposing
   `matchMedia('(prefers-color-scheme: dark)')` and a change listener that calls back into Unity; in the editor
   and other platforms it reports Day.
3. **Themed components** – `ThemedGraphic` (on an `Image`/`RawImage`, a token role) and `ThemedText`
   (on TMP text, a token role). They subscribe to `NotebookTheme.Changed`. Most restyling is adding these.
4. **Paper** – one full-screen `RawImage` behind every canvas state with a generated tiling grid texture
   (28 px cells, `grid` lines on `paper`) plus the margin line `Image`. This replaces painting the camera clear colour.
5. **Widgets** (prefabs under `Assets/Prefab/Notebook/`): `NbButton` (primary / secondary / icon; rounded
   9-slice body, 2 px border, offset shadow `Image`), `NbInput` (underline and dashed-box variants, wraps the existing
   WebGL input support), `NbCard`, `NbSticky` (tilted, tape), `NbTape`, `NbCheckbox`.
   Rough shapes (marker stroke, pen ellipse, circled number) are sprites: draw them once as white PNGs with
   alpha and tint them at runtime.
6. **Canvas states** – keep `CanvasStateController`; Landing shows Home, and ServerSelect is folded into it
   (the enum value can stay as an alias so existing calls still work).

## 7. Screens: data each one needs

- **Home**: name → `GameDataObject.SetPlayerName`; "Start a new room" → `GameClient.CreateRoom`, with the existing
  public/private choice (`SetIsPublicRoom`) shown as an `NbCheckbox` "Private room" under the button;
  code + Join → `SetRoomCode` + `JoinRoomCode`; open rooms from `GameApiService.PopulatePublicServerList`
  (`PublicGameInfo`: code, count/max, **player names**). The board shows a theme column, but the API has no theme
  for a room in its lobby, so **show player names there instead**. Full rooms show a disabled "Full".
  Make the first-run name field obvious: the test run joined as "DEFAULT".
- **Lobby**: room code (+ "public"/"private"), roster from `PlayerListManager` (marker swatch, name, "(you)",
  "host" for the creator if the client knows it; otherwise omit), marker picker (§5, taken ones at 35% opacity with
  the owner's name), theme checklist + word count. Send the choice in `GameClient.SendGameStart`
  (`GameSettingsItem.Theme` uses the server's names, e.g. `FantasyCreatures` shown as "Fantasy";
  `WordCount` 8/10/12/15). Drop the "Only the host can change these" line unless #19 lands first.
  Button "I'm ready!" calls `SendGameStart` as today.
- **Battle**: board from `GridManager` in a card; found words draw a marker stroke (`HighlightBarController`) in the
  finder's marker colour at `markerAlpha` with a ±1° tilt; diagonal and vertical words use the same sprite rotated.
  The current drag draws the pen ellipse. Word list: 2 columns, found words struck through on the finder's marker
  with their name. Tally: words per player, counted client-side from `OnWordComplete`. Header: theme name and
  "n of m found · room CODE". Keep sound cues.
- **Results**: from the `End` message (per-player `WordsCorrect`, winner/tie already computed in
  `GameEndOverlay`): winner circled (tie → "Maya and Leo tie!"), one bar per player (72 px per word), words each
  player found (client-side list from `OnWordComplete`), round notes = longest find and first find (both
  client-side). Buttons: Restart, back to lobby, Leave.
- **Settings**: Paper (3 cards), volume slider + mute (existing `SettingsManager.Volume` / `Muted`), Back.
- **States**: restyle `ReconnectBanner` (tape strip, live seconds left), `ErrorToast` (pink sticky, title +
  message + "Got it"), and the 3-2-1 countdown (circled number over the board at 30% letter opacity).

## 8. Phases (one local commit each, or more)

0. Copy this plan to `docs/plans/notebook-redesign.md` on the new branch and commit it.
1. Fonts, `NotebookTheme`, Match-device `.jslib`, paper background, Settings screen; remove the colour settings.
2. Widgets (§6.5) and sprites.
3. Home.
4. Lobby, marker palette (client side).
5. Battle.
6. Results, countdown, toast, reconnect banner.
7. Server: random colour from the six (§5). Build the API (`dotnet build WordSearchBattleAPI`) to check it compiles.

After every phase: compile the client in batchmode, then fix every error and new warning.
Check each screen in **both** Day and Night before moving on.

## 9. How to check the work

- Unity 2022.3.62f3 is installed (`C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe`).
  Compile / build in batchmode against the worktree:
  `Unity.exe -batchmode -quit -projectPath <worktree>/WordSearchBattleGame -buildTarget WebGL -executeMethod WebGLBuilder.Build -outputPath <scratch>/web -logFile <scratch>/build.log`.
  The first import of a fresh worktree takes a while; run it in the background. The user may have the editor open on
  the main checkout. That's a different folder, so it doesn't block a worktree.
- Serve the build locally and play it in the browser pane. The client talks to `wordsearch-api.xennso.net`
  (`Assets/Scripts/API/Constants.cs`). Making a throwaway room there is fine. Don't change the constant.
- Unity WebGL ignores instant synthetic clicks: press and release over a couple of pixels (a 1–2 px drag) to click,
  and drag slowly across letters to select a word.
- Take a screenshot of each screen in Day and Night and compare with the canvas boards; list differences you chose
  to keep.

## 10. Done when

- Every screen in §2 matches its board in Day and Night, Match my device follows the OS setting in a WebGL build.
- Create, join by code, join from the list, pick marker, pick theme/word count, play a round, see Results,
  Restart and Leave all work, with two browser tabs as two players.
- The old colour settings are gone and nothing references them. The WebGL build succeeds with no new warnings.
- Final report: branch name, commit SHAs, what differs from the boards and why, anything left for #19.
