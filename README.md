# Akarui

Learn kanji, hiragana and katakana by reading, hearing and writing them. One learning engine runs on
every platform, so scheduling, exercises and judging are identical everywhere; each platform has its
own native interface. Everything stays on the learner's device and works offline. There is no account
and no server: devices sync, if wanted, through a folder that a sync service already shares.

| Platform | Interface | Engine runs in | Folder |
| --- | --- | --- | --- |
| Windows | WinUI 3 (Windows App SDK) | Jint | `apps/dotnet/Akarui.Windows` |
| Linux | GTK 4 and libadwaita (Gir.Core) | Jint | `apps/dotnet/Akarui.Linux` |
| Android | Jetpack Compose, Material 3 | QuickJS | `apps/android` |
| iPhone, iPad, Mac | SwiftUI | JavaScriptCore | `apps/apple` |

The content covers 5,000 kanji (JLPT N5 to N1 and beyond) and about 9,800 words, built from open
dictionaries; see [Data and licences](#data-and-licences). The Mac app also has a reading library of
3,201 Japanese texts (public-domain literature from Aozora Bunko and AKARUI's own graded texts) with
furigana and Quick Reading; see [docs/READING.md](docs/READING.md).

## How it teaches

The aim is to read Japanese as soon as possible with 15 to 30 minutes a day. Writing by hand is part
of it, because it helps to remember, but trouble with writing never holds reading back.

- **Shown before asked.** Every answer has been shown first: a character on its card, a word on its
  own short card with its reading, meaning and sound.
- **Lessons.** Every kanji belongs to one lesson of 3 to 12 kanji, such as "Count 1 to 5" or
  "The Elements"; N5 to N2 were put together by hand. New kanji come in the order of the lessons.
- **Words early.** A kanji soon brings its common words, two-kanji compounds first, and 300 everyday
  words written in kana (これ, とても) come along with the kanji.
- **Memory.** FSRS-5 decides when each memory is due: a kanji's meaning, writing, on'yomi and kun'yomi,
  and the reading of each word. "Repeat more often" brings difficult cards back sooner.
- **Stars.** Each kanji has four, for its meaning, reading, writing and words, so the learner sees what
  comes next.
- **Memory aids.** 74 simple kanji have a picture on their card, and most kanji show the parts they are
  made of; for N5 to N3 a sentence joins them.

The stages, thresholds and the simulation that checked them are in [docs/LEARNING.md](docs/LEARNING.md).

## Build and run

One command builds an app and starts it:

| App | On Windows | On a Mac | On Linux |
| --- | --- | --- | --- |
| Windows | `.\scripts\run windows` | | |
| Linux | `.\scripts\run linux` (in WSL) | | `scripts/run.sh linux` |
| Mac | | `scripts/run.sh macos` | |
| iPhone (simulator) | | `scripts/run.sh ios` | |
| Android | `.\scripts\run android` | `scripts/run.sh android` | `scripts/run.sh android` |

Without a name it runs the app for this computer. It builds the engine first and says what to install
when a tool is missing. Android uses a connected phone, or else an emulator, which it creates the first
time. The steps are in `scripts/`.

## Start here

    npm ci
    npm run engine       builds engine-dist/akarui-engine.js, which every app loads

The engine bundle is a build output and is not kept in the repository: run `npm run engine` once after
cloning, and again after changing anything in `engine/`. The native builds copy it from `engine-dist/`.

| To build | See |
| --- | --- |
| Windows, Linux | [docs/BUILDING.md](docs/BUILDING.md#windows-and-linux) |
| Android | [docs/BUILDING.md](docs/BUILDING.md#android) |
| Apple | [docs/BUILDING.md](docs/BUILDING.md#apple) |

How the pieces fit together is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); how the engine teaches
is in [docs/LEARNING.md](docs/LEARNING.md); what works, what has been verified and what is still open is
in [docs/PROGRESS.md](docs/PROGRESS.md).

## Where things are

| Folder | Holds |
| --- | --- |
| `engine/core/` | Memory model (FSRS-5), settings, statistics, stroke comparison. No interface, no browser. |
| `engine/content/` | Types and lookup for the study material |
| `engine/exercises/`, `engine/questions/`, `engine/training/` | Exercises, judging answers, choosing the next question, sessions |
| `engine/interface/` | What the native apps talk to: one JSON command interface over the code above |
| `public/content/` | Generated study material, loaded level by level. Separate from progress. |
| `content-sources/reading/` | AKARUI's own reading texts and the reading library's exclusions and corrections |
| `content-packs/reading/` | The reading pack the Mac app bundles (built, not kept in git), its manifest and build report |
| `apps/` | The native apps, and the font they share |
| `spec/` | The engine protocol, the shared design tokens, and test vectors every platform checks |
| `packaging/` | Flatpak, AppImage and MSIX packaging |
| `scripts/` | Builds and starts each app: `run.cmd`, `run.sh` and their steps |
| `tools/` | Builds the content, the font, the engine test vectors; `tools/reading/` the reading library; `tools/simulation/` 90 days of a simulated learner |
| `tests/` | Unit tests of the logic and the engine |

## Check it

    npm run typecheck
    npm test                     logic, content and the built engine
    (cd apps/dotnet && dotnet test --project Akarui.Shared.Tests)

## Rebuild the content

    npm run data           downloads the datasets once, about 50 MB, and builds the content, lessons and parts
    npm run data:everyday  rebuilds only the everyday words written in kana
    npm run decks          rebuilds only the lessons
    npm run breakdowns     rebuilds only the parts of each kanji and their sentences
    npm run pictures       rebuilds only the pictures of simple kanji
    npm run font           cuts the font down to the characters in use
    npm run vectors        regenerates spec/vectors after the engine or content changed

Hand-made content is in `tools/data/`: corrections such as which reading to teach first (`curated.ts`),
the lessons of N5 to N2 (`curatedLessons.ts`), the sentences about the parts of kanji (`kanjiStories.ts`)
and the pictures (`pictures.ts`, `picturesOfThings.ts`).

    npm run reading:acquire   downloads the Aozora Bunko texts once, about 100 MB
    npm run reading           builds content-packs/reading/akarui-reading.sqlite, about 3 minutes
    npm run speech            records content-packs/speech (the apps' voice), about an hour; needs VOICEVOX running

## Data and licences

| Source | Used for | Licence |
| --- | --- | --- |
| KanjiVG | Strokes and components | CC BY-SA 3.0 |
| Akarui | Pictures of kanji and sentences about their parts (`tools/data/pictures.ts`, `kanjiStories.ts`) | part of this project; the strokes on them are from KanjiVG |
| KANJIDIC2, JMdict, KRADFILE (EDRDG) | Readings, meanings, words, parts | CC BY-SA 4.0 |
| Tatoeba / Tanaka Corpus | Sentences | CC BY |
| kanji-data (David Luz Gouveia) | Assignment of kanji to JLPT levels | Not yet confirmed: check the repository before distributing |
| Klee One | Character font | SIL OFL, `apps/shared/fonts/OFL.txt` |
| Aozora Bunko (青空文庫) | 3,111 reading texts | Public domain: every author and translator died by 1945. Credits kept per text |
| kuromoji with IPADIC | Word analysis and readings while building the reading library (not shipped) | Apache-2.0; IPADIC licence |
| VOICEVOX, voice 四国めたん | The apps' recorded voice for kana, readings and words (`npm run speech`) | [Terms of the voice](https://zunko.jp/con_ongen_kiyaku.html): free, also commercially, with the credit "VOICEVOX:四国めたん" where users find it easily; some uses are forbidden |
| Kanjium | Pitch accents of the recorded words | CC BY-SA 4.0 |

JLPT levels are community estimates; there is no official list. Keep the credits shown in Settings when
you distribute the app, and share the derived data under the same terms.
