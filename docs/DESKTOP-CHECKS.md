# Desktop checks: dashboard, practice and exams

Both clients use the [shared engine bridge](../apps/dotnet/Akarui.Shared/EngineConnection.cs).
See [Building Akarui](BUILDING.md#windows-and-linux) for the build and test commands.
Run the checks with a fresh data directory (`XDG_DATA_HOME` on Linux, `AKARUI_DATA_FOLDER`
on Windows). An Ubuntu installation made without recommended packages also needs
`librsvg2-common` for GTK's symbolic SVG icons and a font with Japanese glyphs.

## Repeatable checks

- **Learn:** on a fresh profile look for the A row, あ and the four default shortcuts.
  Reorder Words, save, reopen, then reset. A disabled voice should disable Listening, not
  remove it from the saved order. Check both narrow and wide layouts and long pinned names.
- **Practice:** mark the first five hiragana known, open Words and answer a meaning
  question. Check the short result and the return page. Start a lesson with きゅ: the card,
  stroke directions, empty unaided pad and four choices must refer to the same sound.
- **Cards:** start a three-question custom exam and finish it. Done should return to
  the same category and show its score. On a Match exam, swap two answers and finish
  without correcting them. Check the two mistaken labels and the correct partners.
  In normal study the same mismatch should still prompt a correction.
- **Lessons:** create and edit a lesson in each script, including mixed pasted input.
  Search and launch the edited lesson; きゃ and キャ must remain single tiles.
  Switch scripts rapidly and verify the final selection and the stationary header.
- **Settings:** change the speed and a learning limit. Reset only the speed with its
  Recommended button and verify that the learning limit stays changed. Check that
  all the sliders in Exercise Settings have recommendations.
- **Progress and Reading:** inspect the script totals, known versus readable words,
  exam history and the reader's text-specific counts. Text practice must not open an
  empty session when no vocabulary is eligible.

The [shared tests](../apps/dotnet/Akarui.Shared.Tests/) cover persistence and isolation
with temporary SQLite files. They supplement, not replace, native UI checks.

## What was verified on 26 December 2026

- All 83 shared tests passed on ARM64 .NET 10. The Linux Debug build and separate
  type-checking build of the Windows C# views both completed without warnings or errors.
  This was **not** a full Windows build: the Windows App SDK's native XAML compiler
  cannot run on Linux ARM64. The C# check excluded XAML and the app entry point;
  the packaged app, pointer drag and visuals still need a Windows host.
- A temporary GTK harness used a new SQLite file and data directory on Ubuntu 24.04
  under Xvfb. It attached the production views to a window, drove native buttons and
  inspected the matching board and saved results. It used the real engine for sessions,
  including the two wrong Match choices; it supplied an example confusion pair for the
  Compare page. The harness used the editor arrows rather than simulating pointer drag.
  It did not assess pronunciation quality or handwriting by a person.
- Screenshots covered the fresh and returning dashboard, pin editing, long and short
  labels in light and dark windows, a word and a character, guided and blank writing,
  choices, results, both kana shelves, custom lesson editors, exam setup and score,
  Compare, Progress, both settings screens, the library and an open reading text.
  Visual review led to two-by-two wrapping at compact widths, a single-line score,
  centred result chips, and removing the previous question's count from the summary.

## Timing boundaries

The GTK checks timed loading and attaching a view, not animation or the time until it was
painted. Engine lookups exclude the typing debounce. These were single Debug runs, not a
controlled benchmark. Host load matters: the first Learn view took 58 ms on a lighter run
and 502 ms while other native checks were running.

The earlier desktop baseline constructed cached Cards views in 23–36 ms and Lessons in
8–10 ms. The first dashboard run measured 26–60 ms and 5–11 ms respectively. Retrieval of
the two cached engine responses took under 1 ms in both runs. This is not evidence of a
general speed-up: constructing the tiles is still the larger cost. Two later optimizations
changed the lookup cost, not the cost of constructing GTK widgets. The global Cards search
uses a compact character index instead of loading all levels. A prefix-and-stem index reduces
the number of lessons that need the full search scorer. Recorded with the same harness:

| Operation (ms) | Before indexes | With indexes |
| --- | ---: | ---: |
| First global Cards query | 2964.6 | 24.1 |
| Next Cards query | 235.0 | 1.6 |
| Kanji lesson search | 393.6 | 23.3 |
| Progress, first load + attach | 276.3 | 125.4 |
| Progress, warm load + attach | 24.5 | 21.7 |

An intervening run before the lesson index took 1490.4 ms on Kanji lesson search. Do not
interpret isolated outliers as a reliable ratio. The final run attached Learn in 69.4 ms,
Cards in 56.2, Lessons in 15.6, Exercises in 13.7, Reading in 46.8 and settings in 12.1.
Guided and independent drawing transitions took 34.0 and 22.8 ms; three exam transitions
took 1.6–3.1 ms. This does not measure pen latency, frame rate or slow storage. All 31
activations passed and the corrected short romaji labels remained on one line.
