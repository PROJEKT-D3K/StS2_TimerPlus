# Floor Timer

[中文](README.md) | English

A Slay the Spire 2 mod (requires BaseLib `v3.4.10`). It runs on both the `v0.111.1` release branch and the `v0.115` Public Beta branch of the game.

## Features

- Displays both the current floor time and total run time in-game, accurate to hundredths of a second (`0.01` s, two decimal places).
- Two display locations:
  - **Floating overlay**: a HUD panel that can be dragged to move and resized proportionally by dragging its border or corners.
  - **Native top bar**: displays a two-line timer (Floor / Run) in the vanilla timer slot in the top status bar, reusing the vanilla timer icon and font colors.
- In single-player runs, timing freezes while the pause menu is open, matching vanilla single-player pause behavior; in multiplayer runs, opening the local pause menu does not freeze the local timer.
- Records per-floor time for every tracked floor (combat, events, shops, rest sites, chests, etc.) and provides in run history:
  - Longest, shortest, and average floor times plus sample counts by floor type, counting combat floors only:
    - Normal combat (`Monster`)
    - Elite combat (`Elite`)
    - Boss combat (`Boss`)
  - Hovering over a floor node in the native run history shows the floor time in that floor's details.
  - The history screen provides collapsed-by-default timing charts: per-act times, floor time curve for the selected act (solid line connects floor nodes; dashed horizontal line is the average of visible floors after filtering; filter by floor type and switch acts), and cumulative total time trend for the run.
- Floor time starts when entering the floor node and is finalized when choosing the next node or when the run ends, including combat, rewards, and card selection.
- Mod config lets you toggle or adjust display location, timer items, precision, overlay position/scale/opacity, history statistics, and hover display independently.

## Installation

Install [BaseLib 3.4.10](https://github.com/Alchyr/BaseLib-StS2/releases) into the game's `mods/BaseLib/` first.

Copy this mod's build output to `Slay the Spire 2/mods/TimerPlus/`:

```text
mods/
├─ BaseLib/
│  ├─ BaseLib.dll
│  ├─ BaseLib.pck
│  └─ BaseLib.json
└─ TimerPlus/
   ├─ TimerPlus.dll
   ├─ TimerPlus.pck
   └─ TimerPlus.json
```

This mod uses the game's native modded save profile; back up your saves before loading it for the first time.

## Configuration

Open "Mod Config" → "Floor Timer" from the main menu:

| Group | Option | Default |
|---|---|---|
| Timer display | Enable timer display | On |
| Timer display | Timer display location | Floating overlay |
| Timer display | Show current floor time | On |
| Timer display | Show current run time | On |
| Timer display | Show floor time on non-combat floors | On |
| Timer display | Show hundredths (.00) on the timer | On |
| Timer display | Overlay position (floating overlay only) | Top left |
| Timer display | Overlay scale (floating overlay only, 0.75–1.75) | 1.00 |
| Timer display | Overlay opacity (floating overlay only, 0.30–1.00) | 0.90 |
| Run history statistics | Record and show floor timing in run history | On |
| Run history statistics | Show hundredths (.00) in history | On |
| Run history statistics | Show floor time when hovering a floor entry | On |
| Run history statistics | Show normal combat floors | On |
| Run history statistics | Show elite floors | On |
| Run history statistics | Show boss floors | On |

Config is saved to the game's `mod_configs/timertest.cfg`; changes take effect immediately. A custom position after dragging is saved as a normalized coordinate in a hidden config entry and is not shown in the settings UI.

### Display locations

**Floating overlay**: shows the mod's own overlay panel; the vanilla "Show Run Timer" setting keeps its original behavior, so enabling both displays both timers at once.

![Floating overlay timer](screenshots/floating-timer-hud.png)

*Floating overlay: shows current-floor and run times over the game screen; drag to move and scale proportionally.*

- Hold the left mouse button inside the panel and drag to move it; dragging near the border or corners (about an 8 px hit area) scales the whole panel proportionally, from `0.75` to `1.75`, while keeping the opposite edge or corner fixed.
- After dragging or scaling, the panel position is recorded as "Custom" and applied immediately; the position is written back to config on mouse release. When the window size changes, the panel is repositioned within available screen space and clamped inside the viewport.
- Selecting any preset position in config overrides the custom position; adjusting scale or opacity in config still takes effect immediately.
- The panel is visible and interactive only in floating overlay mode; when hidden or switched to the native top bar, it does not intercept mouse input.

**Native top bar**: takes over the vanilla timer slot (left of the map/deck buttons). While active, the vanilla timer is hidden and the vanilla "Show Run Timer" setting has no effect; both floor and run lines are shown, retaining hundredths and non-combat floor display settings. After switching back to the floating overlay, the vanilla timer immediately returns to its original behavior.

![Native top bar timer](screenshots/native-top-bar-timer.png)

*Native top bar: floor and run times in the vanilla timer slot of the top status bar, using the vanilla icon and font colors.*

Turning off "Enable timer display" or turning off both the floor and run timer options restores the vanilla timer.

## Run History

Completed runs show a "Floor Timing" stats table at the top of the vanilla run history screen. Path: "Main Menu" → "Compendium" → "Run History".

![Run history floor timing stats and chart](screenshots/history-floor-timing-chart.png)

*Run history: longest, shortest, and average times plus sample counts by floor type; expanding "Timing charts" shows per-act times and the floor time curve filtered by act and floor type.*

Below the stats table, a **collapsed by default** "Timing charts" bar is added; it stays collapsed when entering or switching runs, takes no chart height, and expands on click:

- **Act times**: recorded time and recorded floor count for each Act; older records missing floors show "Recorded x/y floors".
- **Floor time curve**: shows the recorded floor time curve for the current Act, with adjacent visible floor nodes connected by a solid line; the horizontal dashed line is the average time of **visible floors after the current filter**. You can switch Acts and filter with the "Normal / Elite / Boss / Non-combat" toggles; when all are off, an empty state is shown.
- **Total time trend**: cumulative time curve for the current run across recorded floors, also listing the run total and recorded-floor cumulative total. Older records missing data such as non-combat floors show a notice that the cumulative total includes only recorded floors.

![Run history total time trend](screenshots/history-total-time-trend.png)

*Total time trend: cumulative total time curve for the current run across recorded floors.*

Click "Collapse" again to hide the charts while keeping the Act and filter selections made during this expanded session; switching runs or re-entering the history screen restores the collapsed default.

Hovering over any floor node in run history adds a "Floor time: `MM:SS.CC`" row to the vanilla floor details; if the run has timing data but that floor has no complete timing record, it shows "Floor time: not recorded". Old runs (no timing data recorded by this mod) do not get the hover row and only show the original "No floor timing data was recorded for this run." message.

This mod does not modify vanilla `.run` history files; instead it writes local sidecar files per save profile:

```text
<user data>/steam/<steam id>/modded/profile<N>/TimerPlus/history/<StartTime>.json
```

- Old sidecar records saved before the mod ID was renamed from `timertest` to `TimerPlus` live in the sibling `timertest/history/` directory; when the new directory has no matching file, the mod automatically falls back to reading the old directory without copying or modifying old files.
- Old runs or runs recorded while history statistics were disabled have no sidecar data.
- Sidecar history is stored locally only and is not synced via Steam Cloud.
- In multiplayer, local timing and statistics still run and write only to local sidecar records; nothing is synced to other players, and players without the mod are unaffected.
- Non-combat floors are written to sidecar records to support hover display, but are not counted in combat floor statistics.

## Multiplayer

- This mod is marked as a non-gameplay mod (`affects_gameplay: false`) in its manifest, so it can be played with players who do not have the mod; BaseLib is also a non-gameplay mod.
- In multiplayer, the mod's timers, overlay, and statistics run only on the local machines of players with the mod installed; it sends no mod state and does not change game sync data. Players without the mod keep vanilla behavior.
- In multiplayer, the local pause menu does not freeze timing, matching the game's native multiplayer total-time convention; floor time runs from when the local player enters the floor node until the local player enters the next node.
- When joining mid-run, reconnecting, or loading a multiplayer save without a local timing snapshot, total time is seeded from the vanilla run time, the current floor is excluded from statistics, and complete recording starts on the next floor.
- Whenever any other gameplay-affecting mod depending on BaseLib is detected, this mod skips BaseLib extended-save registration to avoid adding extra fields that unmodded players cannot read in multiplayer packets. Single-player timing and history still work normally, except that "Save & Quit" falls back to the vanilla total-time seed.

## Known Behavior

- This mod does not replace the game's native timer (in floating overlay mode). If "Show Run Timer" in vanilla settings is also enabled, it is displayed alongside the mod's run timer; turn it off in vanilla settings if desired.
- When no other gameplay mods depending on BaseLib are loaded, in-progress high-precision timing is saved in the native save via BaseLib extended fields. The game's "Save & Quit" keeps its native checkpoint behavior: returning to the latest checkpoint (usually the current or previous floor entrance) also restores timing to that checkpoint's value.
- `0.01` s is the display and statistics precision; the underlying monotonic clock accumulates in microseconds. At 60 FPS, the last two digits advance by about 1–2 hundredths per frame, which is normal step behavior.
- Sidecar records saved by older versions of the mod contain only combat floors; when loading these old records, non-combat floor hover details show "not recorded", and chart act cards, floor curves, and averages count only recorded floors and show a missing-floor notice.

## Building and Testing

Before building locally, configure `GodotPath` and `Sts2Path` in `Directory.Build.props`.

```powershell
dotnet build TimerPlus.sln
dotnet run --project tests/TimerCoreTests/TimerCoreTests.csproj
dotnet publish TimerPlus.csproj -c Release
```

`dotnet publish` exports `TimerPlus.pck` and copies it along with the `.dll` and `.json` into the game's `mods/TimerPlus/`. The test project is excluded from mod packaging (`tests/` is excluded from the csproj and PCK export).

## License

The mod's code and its own assets are released under the [MIT License](LICENSE), Copyright © 2026 PROJEKT.D3K.

- See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): the project scaffold comes from Alchyr's [ModTemplate-StS2](https://github.com/Alchyr/ModTemplate-StS2) (MIT), and those files keep their original license and copyright notice.
- Game screenshots in this documentation contain content from Slay the Spire 2, which is copyrighted by Mega Crit and is not covered by the MIT License above.
- This mod is unofficial and is not affiliated with, endorsed by, or supported by Mega Crit. When distributing this mod, follow Mega Crit's [Content Policy](https://www.megacrit.com/content-policy), which does not allow monetizing mods in any way beyond accepting donations.
