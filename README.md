<div align="center">

<img src="public/icons/icon-512.png" width="128" alt="Akarui icon">

# Akarui

**Learn to read Japanese: kanji, hiragana and katakana, by reading, hearing and writing them.**

A native app for iPhone, iPad, Mac, Android, Windows and Linux. Works offline, needs no account,
and keeps your progress on your own devices.

[![Latest release](https://img.shields.io/github/v/release/gevorrgg/akarui?label=download&color=1360e0)](https://github.com/gevorrgg/akarui/releases/latest)
[![CI](https://github.com/gevorrgg/akarui/actions/workflows/ci.yml/badge.svg)](https://github.com/gevorrgg/akarui/actions/workflows/ci.yml)
![Platforms](https://img.shields.io/badge/platforms-iOS%20·%20macOS%20·%20Android%20·%20Windows%20·%20Linux-555)

<img src="docs/screenshots/mac-progress.png" width="820" alt="Akarui on a Mac: the Progress page">

</div>

## Download

| Platform | File | How to install |
| --- | --- | --- |
| **Android** 8.0 or later | [Akarui-android.apk](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-android.apk) | Open the file on your phone and allow installing from this source when Android asks. |
| **Mac** (macOS 15 or later, Apple silicon and Intel) | [Akarui-macOS.dmg](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-macOS.dmg) | Drag Akarui into Applications. The app is not notarized yet: on first launch open **System Settings › Privacy & Security** and choose **Open Anyway**. |
| **Windows** 10 or 11, x64 | [Akarui-windows-x64.zip](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-x64.zip) | Unzip anywhere and run `Akarui.exe`. If SmartScreen warns, choose **More info › Run anyway**. |
| **Windows** on Arm | [Akarui-windows-arm64.zip](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-arm64.zip) | As above. |
| **Linux** x86-64 (GTK 4.14 and libadwaita 1.5 or newer) | [Akarui-linux-x86_64.AppImage](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-linux-x86_64.AppImage) | `chmod +x Akarui-linux-x86_64.AppImage` and run it. |
| **iPhone and iPad** (iOS 18 or later) | [Akarui-iOS-unsigned.ipa](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-iOS-unsigned.ipa) | Not in the App Store yet. Install with a sideloading tool such as AltStore or Sideloadly, which signs the app with your Apple ID, or [build it with Xcode](docs/BUILDING.md#apple). |

Every download has everything inside: all 5,000 kanji, the two natural voices and the reading library.
Nothing else is downloaded later. All files are on the [releases page](https://github.com/gevorrgg/akarui/releases).

## What makes it different

- **You read real Japanese early.** Kanji come in small themed lessons ("Count 1 to 5", "The
  Elements"), each one soon brings its common words, and a library of 3,201 texts with furigana
  grows with what you know. Quick Reading picks a text that suits you now.
- **You hear every word.** Two natural Japanese voices, a woman's and a man's, are recorded for
  every kana, reading and word (12,276 phrases each). Choose one in **Settings › Sound › Voice**, or
  any Japanese voice of your device.
- **It remembers for you.** The FSRS-5 memory model schedules each kanji's meaning, writing,
  on'yomi and kun'yomi, and the reading of every word, separately. Difficult cards can be marked
  "Repeat more often".
- **You write by hand.** Draw kanji stroke by stroke with your finger, pen or mouse; strokes are
  judged as you draw, and the next stroke is shown when you are stuck. Writing helps you remember,
  but it never holds your reading back.
- **Nothing is asked before it is shown.** Every answer has been introduced first, with its reading,
  meaning, sound and, for 74 simple kanji, a picture. Most kanji show the parts they are made of.
- **Four stars per kanji** (meaning, reading, writing, words) show what you know and what comes next.
- **Private by design.** No account, no server, no tracking. Your progress stays on your device;
  devices sync, if you want, through a folder that Syncthing, iCloud Drive, Dropbox or Nextcloud
  already shares.
- **Native everywhere.** SwiftUI with Liquid Glass on Apple devices, Material 3 on Android, WinUI 3
  on Windows, GTK 4 and libadwaita on Linux. One learning engine runs inside all of them, so
  scheduling, exercises and judging are the same on every device.

The content covers 5,000 kanji, from JLPT N5 to N1 and beyond, and about 11,000 words, built from open
dictionaries; see [Data and licences](#data-and-licences).

## Screenshots

<table>
  <tr>
    <td><img src="docs/screenshots/iphone-learn.png" alt="Learn page on iPhone"></td>
    <td><img src="docs/screenshots/iphone-character.png" alt="A kanji with its picture, readings, stars and stroke order"></td>
    <td><img src="docs/screenshots/iphone-lessons.png" alt="Lessons of JLPT N5"></td>
    <td><img src="docs/screenshots/iphone-settings-voice.png" alt="Choosing the female or male voice"></td>
  </tr>
  <tr>
    <td align="center">Today's study</td>
    <td align="center">Every kanji explained</td>
    <td align="center">Small themed lessons</td>
    <td align="center">Female or male voice</td>
  </tr>
</table>

<img src="docs/screenshots/mac-reader.png" alt="Reading a text on the Mac" width="49%"> <img src="docs/screenshots/mac-session.png" alt="A question on the Mac: the reading of a word in a sentence" width="49%">

<table>
  <tr>
    <td><img src="docs/screenshots/android-progress.png" alt="Progress on Android"></td>
    <td><img src="docs/screenshots/android-voice-menu.png" alt="Voice menu on Android"></td>
    <td width="60%"><img src="docs/screenshots/linux-reading.png" alt="The reading library on Linux"></td>
  </tr>
  <tr>
    <td align="center">Android</td>
    <td align="center">Android</td>
    <td align="center">Linux</td>
  </tr>
</table>

## How it teaches

The aim is to read Japanese as soon as possible with 15 to 30 minutes a day.

1. **Learn** a few new kanji a day, in the order of the lessons; N5 to N2 were put together by hand.
2. **Meet their words** right after: two-kanji compounds first, and 300 everyday words written in kana
   (これ, とても) along the way.
3. **Review** what is due, in short sessions of recognition, reading, listening and writing questions.
4. **Read** texts from the library that use what you know, with furigana where you need it.

The stages, thresholds and the 90-day simulation that checked them are in
[docs/LEARNING.md](docs/LEARNING.md); the reading library is described in [docs/READING.md](docs/READING.md).

## For developers

Akarui is one learning engine in TypeScript (`engine/`) with a native app per platform. The apps only
show what the engine returns and save the changes it reports.

| Platform | Interface | Engine runs in | Folder |
| --- | --- | --- | --- |
| iPhone, iPad, Mac | SwiftUI | JavaScriptCore | `apps/apple` |
| Android | Jetpack Compose, Material 3 | QuickJS | `apps/android` |
| Windows | WinUI 3 (Windows App SDK) | Jint | `apps/dotnet/Akarui.Windows` |
| Linux | GTK 4 and libadwaita (Gir.Core) | Jint | `apps/dotnet/Akarui.Linux` |

### Build and run

    npm ci
    npm run engine     builds engine-dist/akarui-engine.js, which every app loads
    npm run packs      downloads the voices and the reading library (about 190 MB), which are not in git

Then one command builds an app and starts it:

| App | On Windows | On a Mac | On Linux |
| --- | --- | --- | --- |
| Windows | `.\scripts\run windows` | | |
| Linux | `.\scripts\run linux` (in WSL) | | `scripts/run.sh linux` |
| Mac | | `scripts/run.sh macos` | |
| iPhone (simulator) | | `scripts/run.sh ios` | |
| Android | `.\scripts\run android` | `scripts/run.sh android` | `scripts/run.sh android` |

Without a name it runs the app for this computer, and it says what to install when a tool is missing.
The apps also build without the packs: they then speak with the device's voice and have no reading
library. Details per platform are in [docs/BUILDING.md](docs/BUILDING.md); making a release is in
[docs/RELEASING.md](docs/RELEASING.md).

### Where things are

| Folder | Holds |
| --- | --- |
| `engine/core/` | Memory model (FSRS-5), settings, statistics, stroke comparison. No interface, no browser. |
| `engine/content/` | Types and lookup for the study material |
| `engine/exercises/`, `engine/questions/`, `engine/training/` | Exercises, judging answers, choosing the next question, sessions |
| `engine/interface/` | What the native apps talk to: one JSON command interface over the code above |
| `public/content/` | Generated study material, loaded level by level. Separate from progress. |
| `content-sources/reading/` | Akarui's own reading texts and the reading library's exclusions and corrections |
| `content-packs/` | The reading library and the two voices (built or downloaded, not kept in git), with their manifests |
| `apps/` | The native apps, and the font they share |
| `spec/` | The engine protocol, the shared design tokens, and test vectors every platform checks |
| `packaging/` | Flatpak, AppImage and MSIX packaging |
| `scripts/` | Builds and starts each app |
| `tools/` | Builds the content, the font, the voices, the engine test vectors; `tools/reading/` the reading library; `tools/simulation/` 90 days of a simulated learner |
| `tests/` | Unit tests of the logic and the engine |

How the pieces fit together is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); what works, what has
been verified and what is still open is in [docs/PROGRESS.md](docs/PROGRESS.md).

### Check it

    npm run typecheck
    npm test                     logic, content and the built engine
    (cd apps/dotnet && dotnet test --project Akarui.Shared.Tests)

### Rebuild the content

    npm run data              downloads the datasets once, about 50 MB, and builds the content, lessons and parts
    npm run data:everyday     rebuilds only the everyday words written in kana
    npm run decks             rebuilds only the lessons
    npm run breakdowns        rebuilds only the parts of each kanji and their sentences
    npm run pictures          rebuilds only the pictures of simple kanji
    npm run font              cuts the font down to the characters in use
    npm run vectors           regenerates spec/vectors after the engine or content changed
    npm run reading:acquire   downloads the Aozora Bunko texts once, about 100 MB
    npm run reading           builds content-packs/reading/akarui-reading.sqlite, about 3 minutes
    npm run speech            records both voices into content-packs/speech, a few hours; needs VOICEVOX running

Hand-made content is in `tools/data/`: corrections such as which reading to teach first (`curated.ts`),
the lessons of N5 to N2 (`curatedLessons.ts`), the sentences about the parts of kanji (`kanjiStories.ts`)
and the pictures (`pictures.ts`, `picturesOfThings.ts`).

## Data and licences

| Source | Used for | Licence |
| --- | --- | --- |
| KanjiVG | Strokes and components | CC BY-SA 3.0 |
| Akarui | Pictures of kanji and sentences about their parts (`tools/data/pictures.ts`, `kanjiStories.ts`) | Part of this project; the strokes on them are from KanjiVG |
| KANJIDIC2, JMdict, KRADFILE (EDRDG) | Readings, meanings, words, parts | CC BY-SA 4.0 |
| Tatoeba / Tanaka Corpus | Sentences | CC BY |
| kanji-data (David Luz Gouveia) | Assignment of kanji to JLPT levels | Not yet confirmed: check the repository before distributing |
| Klee One | Character font | SIL OFL, `apps/shared/fonts/OFL.txt` |
| Aozora Bunko (青空文庫) | 3,111 reading texts | Public domain: every author and translator died by 1945. Credits kept per text |
| kuromoji with IPADIC | Word analysis and readings while building the reading library (not shipped) | Apache-2.0; IPADIC licence |
| VOICEVOX, voice 四国めたん | The female voice for kana, readings and words | [Terms of the voice](https://zunko.jp/con_ongen_kiyaku.html): free, also commercially, with the credit "VOICEVOX:四国めたん" where users find it easily; some uses are forbidden |
| VOICEVOX, voice 青山龍星 | The male voice for kana, readings and words | [Terms of the voice](https://www.virvoxproject.com/voicevoxの利用規約): with the credit "VOICEVOX:青山龍星" |
| Kanjium | Pitch accents of the recorded words | CC BY-SA 4.0 |

JLPT levels are community estimates; there is no official list. Keep the credits shown in Settings when
you distribute the app, and share the derived data under the same terms.
