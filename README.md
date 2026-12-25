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

How the pieces fit together is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); what works, what has
been verified and what is still open is in [docs/PROGRESS.md](docs/PROGRESS.md).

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
| `tools/` | Builds the content, the font, the engine test vectors; `tools/reading/` the reading library |
| `tests/` | Unit tests of the logic and the engine |

## Check it

    npm run typecheck
    npm test                     logic, content and the built engine
    dotnet test apps/dotnet/Akarui.Shared.Tests

## Rebuild the content

    npm run data           downloads the datasets once, about 50 MB
    npm run data:everyday  rebuilds only the everyday words written in kana
    npm run font           cuts the font down to the characters in use
    npm run vectors        regenerates spec/vectors after the engine or content changed

Hand-made corrections, such as which reading to teach first, are in `tools/data/curated.ts`.

    npm run reading:acquire   downloads the Aozora Bunko texts once, about 100 MB
    npm run reading           builds content-packs/reading/akarui-reading.sqlite, about 3 minutes
    npm run speech            records content-packs/speech (the apps' two voices), several hours; needs VOICEVOX running and Python (tools/speech/listener.py)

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
| VOICEVOX, voice 四国めたん | The apps' female voice for kana, readings and words (`npm run speech`) | [Terms of the voice](https://zunko.jp/con_ongen_kiyaku.html): free, also commercially, with the credit "VOICEVOX:四国めたん" where users find it easily; some uses are forbidden |
| VOICEVOX, voice 青山龍星 | The apps' male voice for the same | [Terms of the voice](https://www.virvoxproject.com/voicevoxの利用規約): free for individuals, also commercially, with the credit "VOICEVOX:青山龍星"; a company must ask first |
| japanese-hubert-base-phoneme-ctc (prj-beatrice) | Checks the recordings while they are made; not in the apps | [Model page](https://huggingface.co/prj-beatrice/japanese-hubert-base-phoneme-ctc) |
| Kanjium | Pitch accents of the recorded words | CC BY-SA 4.0 |

JLPT levels are community estimates; there is no official list. Keep the credits shown in Settings when
you distribute the app, and share the derived data under the same terms.
