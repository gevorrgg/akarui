# Progress

What exists, what has been checked, and what is still open. Update this file with every change that
moves a platform forward.

## Status

| Part | Written | Built | Run and looked at | Automated tests |
| --- | --- | --- | --- | --- |
| Engine (`engine/interface`) | yes | yes | through every app below | 276 unit tests pass, including the built bundle |
| Windows | yes | yes | yes: every page, a session, the title bar, the cards | `Akarui.Shared.Tests`: 53 pass |
| Linux | yes | yes (WSL, Ubuntu 24.04) | yes: every page, a session, settings, a second launch | same shared tests |
| Android | yes | yes: debug and release (R8) | yes, on an emulator (phone, and a tablet-sized display) | 7 unit tests and 16 of 18 device tests pass (the other two need the reading library) |
| iPhone, iPad | yes | yes: debug and release | yes, in simulators: iPhone 18 Pro, iPhone 17e, iPad Pro 13", iPhone Duo (folded) | 5 UI tests pass on iPhone 18 Pro and iPad Pro 13" |
| Mac | yes | yes: debug and release | yes: main window, sidebar, dark appearance, the Settings window | 21 unit tests pass, including the shared engine vectors; 5 UI tests of the Settings window |
| Mac: Reading | yes | yes: debug (December 2026) | no | none written; no tests were run |

## The learning plan (December 2026)

Sessions follow the plan in [LEARNING.md](LEARNING.md): the engine remembers words, shows everything
before it asks it, and keeps a session to three kinds of exercise. Every app gained word cards, "Write
it in Japanese", "Repeat more often" with the page of difficult cards, "I already know hiragana /
katakana", and a task screen with nothing on it but the task.

| App | Checked after the change |
| --- | --- |
| Windows | run with a separate data folder: each new feature, a whole session, also in a narrow window |
| Android | run on an emulator: a whole session, word cards, writing a word, difficult cards, a known alphabet. The two device tests that open Reading fail where the reading library has not been built (`npm run reading`) |
| Linux | compiled only |
| iPhone, iPad, Mac | built on a Mac (December 2026): the Mac unit tests pass, the shared engine vectors among them, and the iOS app builds. The Mac app was opened on the Lessons page; a whole session has not been studied in it yet |

The everyday kana words came later and live in the engine only. They were looked at in the
Windows app: the word card, recalling a word, a miss and the summary. Linux and Android were built, and later the Apple apps too. The two
recorded voices (female and male, December 2026) have every kana, reading and word, these words among
them: 12,276 phrases each.

The UI tests of the Apple apps were last run before this change.

## Voices

Two recorded voices, female (VOICEVOX:四国めたん) and male (VOICEVOX:青山龍星), chosen in Settings ›
Sound › Voice; the engine names them (`RECORDED_VOICES`) and each app lists those its build has, then
the device's voices. Verified in December 2026: the menu on iPhone, Android and Linux (screenshots),
both voices decoding with sound on Android (device test) and in the .NET shared tests, the Mac and
iOS builds with both packs inside, and the Windows app compiled. Not listened to by a person yet.

## Settings and Exercises

Since December 2026 the Apple and Android apps split what the engine describes by each section's
`scope`. Settings (on the Mac, the Settings window with Appearance, Sound and Data tabs) holds the
app's own settings, the learner's data and the version. A separate Exercises page holds the session
type that Start Learning uses (length, difficulty, recall, mix, characters, and each exercise: on or
off, how often, how many times at least) and, under "All sessions", the learning settings that apply
to every session. Both edit the engine's one configuration, saved in the progress database, so it is
the same on every platform and survives a restart. The Windows and Linux apps still show every section
in their settings page; they have no Exercises page yet.

There is no notifications, language, keyboard-shortcut or update setting, because the app has none of
these features. Trying an exercise on its own and the per-exercise statistics existed only in the web
app, which was removed in December 2026: it had fallen behind the native apps (no Reading, no Decks).

## Reading (Mac)

Since December 2026 the Mac app has a Reading page: a library of 3,201 texts (3,111 public-domain works
from Aozora Bunko by 269 authors, 90 AKARUI texts for beginner to N3), furigana, word and kanji
popovers with Add to My List, reading history, and Quick Reading, which chooses the best text for the
learner from the library without generating anything. The library is built by `npm run reading`
into `content-packs/reading/akarui-reading.sqlite`; how, and every limitation, is in
[READING.md](READING.md). The engine gained one read-only command, `reading.profile`; no other
platform shows Reading yet. The Mac and iOS apps were built after the change; neither was run, and
the Reading page has not been looked at.

## Not verified yet

- **Nothing has run on a physical phone, tablet or Mac other than the development Mac.** Android was
  checked on a software-rendered emulator, the Apple apps in simulators.
- **iPhone Duo opened.** The simulator's fold and poses can only be changed from Xcode's Device Hub
  window, which cannot be scripted, so the side-by-side layouts (`ArrangementView`) for the opened
  device were built from the documentation and are covered only by unit tests of their geometry.
  The folded (outer) display was looked at. The UI tests cannot drive the Duo simulator: XCTest's
  taps never reach the app on it (Xcode 27.2), so they fail there for that reason only.
- **Android foldables** were checked with a simulated hinge on a phone-sized emulator (device tests),
  not on a foldable emulator or device.
- **The Mac Study menu commands** (⌘↩, ⌘., ⌘1…) have not been pressed in a check. The Settings
  window has: ⌘,, Akarui > Settings…, each pane, search, Back and Forward, ⌘W, the pane it reopens on, and settings kept after a
  relaunch are driven by `AkaruiMacUITests`.
- **Pronunciation has not been heard on any platform.** The speaker buttons appear when a Japanese
  voice exists (they do on the Android emulator and the iOS simulator), but the speech was not listened to.
- **Drawing has not been tried by hand** on the native apps. On Windows and Android strokes were sent by
  a script, along the reference lines; the judge itself is covered by the engine tests.
- Desktop transitions (page slides, the cross-fade on theme changes, tile hover) were written after the
  last visual check and have not been watched running.

## Known limitations

- **Mica on Windows.** The brief asks for Mica; the visual direction asks for flat colour without
  glass. Mica is used only behind the title bar and the navigation pane; pages are flat.
- **Packages.** The AppImage needs `appimagetool`, the Flatpak needs `flatpak-builder`; neither was
  available, so only the AppImage folder was built and run. The MSIX script has not been run.
- **Icons.** The Apple icon is now an Icon Composer icon with real dark, tinted and clear variants,
  but every platform's icon still shows 筆 (brush), from the app's first name. New artwork for
  "Akarui" is still to be made.
- **JLPT levels** are community estimates; the source's licence must be confirmed before distribution
  (see the README).
- **Sync** depends on the sync service delivering whole files; a file caught mid-copy is skipped and
  merged on the next sync.

## The rename from Fude

Done everywhere in code, ids and packaging (`app.akarui.Akarui`, `app.akarui.android`). Kept on
purpose for existing progress: restoring backups that say `"app": "fude"`. The desktop apps move a `Fude` data folder to `Akarui` on first start. App ids
changed, so an Android or Apple build installs as a new app; no build had been distributed under the
old ids.
