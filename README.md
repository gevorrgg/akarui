# Akarui

Learn kanji, hiragana and katakana by reading, hearing and writing them. One learning engine runs on
every platform, so scheduling, exercises and judging are identical everywhere; each platform has its
own native interface. Everything stays on the learner's device and works offline. There is no account
and no server: devices sync, if wanted, through a folder that a sync service already shares.

| Platform | Interface | Engine runs in | Folder |
| --- | --- | --- | --- |
| Web (PWA) | React | the browser | `src/` |
| Windows | WinUI 3 (Windows App SDK) | Jint | `apps/dotnet/Akarui.Windows` |
| Linux | GTK 4 and libadwaita (Gir.Core) | Jint | `apps/dotnet/Akarui.Linux` |
| Android | Jetpack Compose, Material 3 | QuickJS | `apps/android` |
| iPhone, iPad, Mac | SwiftUI | JavaScriptCore | `apps/apple` |

The content covers 5,000 kanji (JLPT N5 to N1 and beyond) and about 9,800 words, built from open
dictionaries; see [Data and licences](#data-and-licences).

## Start here

    npm ci
    npm run engine       builds engine-dist/akarui-engine.js, which every native app loads
    npm run dev          the web app, http://localhost:8321/

The engine bundle is a build output and is not kept in the repository: run `npm run engine` once after
cloning, and again after changing anything in `src/`. The native builds copy it from `engine-dist/`.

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
| `src/core/` | Memory model (FSRS-5), settings, statistics, stroke comparison. No interface, no browser. |
| `src/content/` | Types and lookup for the study material |
| `src/exercises/`, `src/questions/`, `src/training/` | Exercises, judging answers, choosing the next question, sessions |
| `src/engine/` | The engine the native apps load: one JSON command interface over the code above |
| `src/app/`, `src/pages/`, `src/components/`, `src/services/`, `src/styles/` | The web app |
| `public/content/` | Generated study material, loaded level by level. Separate from progress. |
| `apps/` | The native apps, and the font they share |
| `spec/` | The engine protocol, the shared design tokens, and test vectors every platform checks |
| `packaging/` | Flatpak, AppImage and MSIX packaging |
| `tools/` | Builds the content, the font, the engine test vectors |
| `tests/`, `e2e/` | Unit tests of the logic and the engine; browser tests of the web app |

## Check it

    npm run typecheck
    npm test                     logic, content and the built engine
    npm run test:browser         the built web app in Chrome
    dotnet test apps/dotnet/Akarui.Shared.Tests

## Rebuild the content

    npm run data           downloads the datasets once, about 50 MB
    npm run font           cuts the font down to the characters in use
    npm run vectors        regenerates spec/vectors after the engine or content changed

Hand-made corrections, such as which reading to teach first, are in `tools/data/curated.ts`.

## Data and licences

| Source | Used for | Licence |
| --- | --- | --- |
| KanjiVG | Strokes and components | CC BY-SA 3.0 |
| KANJIDIC2, JMdict, KRADFILE (EDRDG) | Readings, meanings, words, parts | CC BY-SA 4.0 |
| Tatoeba / Tanaka Corpus | Sentences | CC BY |
| kanji-data (David Luz Gouveia) | Assignment of kanji to JLPT levels | Not yet confirmed: check the repository before distributing |
| Klee One | Character font | SIL OFL, `apps/shared/fonts/OFL.txt` |

JLPT levels are community estimates; there is no official list. Keep the credits shown in Settings when
you distribute the app, and share the derived data under the same terms.
