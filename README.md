# GTA Vice City Stories · LiveSplit Auto Splitter

**English** · [Русский](README.ru.md) · [Mission IDs / Коды миссий](MISSIONS.md)

LiveSplit auto splitter for **GTA Vice City Stories – 20th Anniversary Edition** on Windows x64. Start the timer when *Soldier* initializes, split on completed missions, and finish when the game registers *Last Stand*.

**Fast Fix 2 and the original December 14 build** use the same ASL file. LiveSplit selects the memory addresses automatically. To update an existing setup, close LiveSplit, replace [LiveSplit.GTAVCSPC.asl](LiveSplit.GTAVCSPC.asl) at the location shown in **Script Path**, then reopen LiveSplit. Keep your saved splits and layouts.

Поддерживаются **Fast Fix 2** и исходная сборка от 14 декабря. Версия определяется автоматически. [Инструкция на русском](README.ru.md)

## Choose a route

| Route | Segments | What happens at a business takeover |
|---|---:|---|
| [Story 59](GTA%20VCS%20PC%20-%20Story%2059.lss) | 59 | Only story missions advance the timer. |
| [NMG 62](GTA%20VCS%20PC%20-%20NMG%2062.lss) | 62 | Three successful attacks are expected at segments 31, 33 and 35. |
| [NMG AutoSkip](GTA%20VCS%20PC%20-%20NMG%20AutoSkip.lsl) | 62 | Use the NMG splits with this layout. A missed takeover stays blank when you pass the next mission. |

For example, the hospital takeover comes before *Brawn of the Dead*. In AutoSkip, passing that mission without a takeover leaves row 31 blank, records the mission time in row 32 and advances to row 33. Buying or defending a site does not count as a successful attack. The location labels are route cues. The script does not check coordinates.

## Set up LiveSplit

You need [LiveSplit for Windows](https://livesplit.org/downloads/) with **Scriptable Auto Splitter** and the PC game. Use **Code → Download ZIP** and extract the archive to a permanent folder. The script reads `gta_vcs.exe` directly. No emulator or game-folder installation is needed.

### Prepare linked files

1. Open PowerShell in the extracted folder and run `.\Prepare-LiveSplit.ps1`.
2. In LiveSplit, select **Open Splits → From File…** and choose one of the three `.lss` files in the newly created `local` folder. Each file opens the appropriate layout and script.
3. Keep the folder in place. If you move it, run the helper again to create a fresh set. Existing runs are preserved in their original folder.

The generated files contain paths for your computer. Share the templates from the repository root and keep your saved runs private.

### Manual setup

If PowerShell scripts are unavailable, open a root `.lss` file, then use **Open Layout → From File…** to select [the standard layout](GTA%20VCS%20PC.lsl) or the NMG AutoSkip layout. In **Edit Layout**, double-click **Scriptable Auto Splitter**, select **Browse…** and locate [LiveSplit.GTAVCSPC.asl](LiveSplit.GTAVCSPC.asl). Save the layout. For an existing layout, add the component once via **+ → Control → Scriptable Auto Splitter**.

## Timing

- Reset the timer before selecting **New Game**. Start fires on the first observation of the initialized `JER_A1` script with the first mission attempt registered. A clock reset alone is ignored. If you attach mid-mission, start manually.
- Use **Real Time**. Loads and cutscenes after the start count. The first split moves to *Cleaning House*. The final split is the completion of *Last Stand*, with no extra credits segment.
- **Start** and **Split** are on. **Reset** is off by default. Enable Reset to restart a running timer on a new game.

## Customize a route

Open the splits first. Under **Edit Layout → Scriptable Auto Splitter**, enable **Custom route**. It overrides the general mission and collectible settings. Leave **Split** enabled. Settings follow segment names, with repeated labels distinguished by their order of appearance.

| Desired behavior | Segment checked | Empire takeover | Skip on next mission |
|---|:---:|:---:|:---:|
| Complete a mission | Yes | No | No |
| Require a successful takeover | Yes | Yes | No |
| Manual split only | No | — | — |
| Manual checkpoint or skip | Yes | No | Yes |
| Takeover or skip | Yes | Yes | Yes |

Several optional rows can be skipped together. A required takeover or a manual-only row blocks the skip. The last row cannot be auto-skipped.

Use the English mission title or prefix a custom name with a [mission ID](MISSIONS.md), such as `[JER_A02] Second job`. Unrecognized names default to manual. Enabling one without either suboption accepts any new story mission. Turn off **Match mission names** to allow a different order. AutoSkip still checks the next known mission before advancing.

Save separate profiles with **Save Layout As…**. After editing segment names or switching routes, reload the layout to rebuild its settings tree. Check renamed rows again.

With **Custom route** off, the standard mode supports strict route order, splitting on the next mission start for Story 59, red balloons (each or every ten plus 99), unique jumps and rampages. For a collectible-only run, disable story missions and provide the matching segments.

## Compatibility and tests

With the game running, check **Edit Layout → Scriptable Auto Splitter → Game Version**. You should see `Fast Fix 2 x64` or `20th Anniversary PC (14.12.2026)`. If you see `Unsupported gta_vcs.exe`, check the game build and ASL path. The script reads only the executable header until the architecture, header location, build stamp and image size match. It also checks the main script size before processing events. The x86 port is unsupported.

| File | SHA-256 |
|---|---|
| Fast Fix 2 · `gta_vcs.exe` | `E8805D4FBB57817C6F020E9368E079344EAE70D9C0323878696F123D7B4F88B7` |
| December 14 · `gta_vcs.exe` | `D16A43D5110F569F1C2B01DABA7B0921E146A375D97525AE03C8C08F562FC947` |
| Both versions · `Data/main.scm` | `2C0B42DD2B9069AC5D781A4EB2D4AF5A6BB542237F538C3FF7F3DBC8A4697369` |

The optional Contact Fix 1.0 and Wreck Sink 1.0 builds retain the original addresses. Wreck Sink 1.1 for Fast Fix 2 retains the Fast Fix 2 addresses. The auto splitter requires no patches. Use the versions allowed by your category.

The original PC start and first split were verified in gameplay. Both builds passed offline checks using actual executable headers and addresses derived from game code. The tests exercise LiveSplit's state selection, auto-start, splits, both routes, custom settings and AutoSkip using simulated gameplay. Fast Fix 2 still needs an in-game run. A complete run and live takeovers remain unverified on both builds.

To run the offline tests on Windows, use Python 3.10+, .NET Framework 4.8 and your own game and LiveSplit directories. Replace the two example paths below. The tests read the game files, compile the ASL, exercise the timer and round-trip the settings without launching the game.

```powershell
python tests/verify.py --game ".\Game" --livesplit ".\LiveSplit"
```

To test two executable files against the same game data, append `--exe ".\Game\gta_vcs.exe" --exe ".\Backup\gta_vcs.exe"`. The offline verifier checks full SHA-256 hashes. It accepts both releases and the specific patch variants listed in [the test code](tests/verify.py).

The [PPSSPP auto splitter by FivEawE](https://github.com/FivEawE/AutoSplitterGTAVCS) inspired the categories and options. This implementation uses the Windows port's own events and memory addresses. See also the [LiveSplit ASL documentation](https://github.com/LiveSplit/LiveSplit.AutoSplitters).
