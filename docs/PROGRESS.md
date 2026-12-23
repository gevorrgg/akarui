# Progress

What exists, what has been checked, and what is still open. Update this file with every change that
moves a platform forward.

## Status

| Part | Written | Built | Run and looked at | Automated tests |
| --- | --- | --- | --- | --- |
| Engine (`src/engine`) | yes | yes | through every app below | 177 unit tests pass, including the built bundle |
| Web app | yes | yes | earlier | unit tests pass; browser tests (`npm run test:browser`) not rerun after the rename |
| Windows | yes | yes | yes: every page, a session, the title bar, the cards | `Akarui.Shared.Tests`: 14 pass |
| Linux | yes | yes (WSL, Ubuntu 24.04) | yes: every page, a session, settings, a second launch | same shared tests |
| Android | yes | **no** | **no** | none yet |
| iPhone, iPad, Mac | yes | **no** | **no** | `Tests/ProtocolTests.swift`, never run |

## Not verified yet

- **Android has never been compiled.** The Gradle wrapper jar is not in the repository and Android
  Studio was not installed on the machine this was written on. Expect compile errors to fix on the
  first build.
- **The Apple apps have never been compiled.** They need a Mac with Xcode; written without one.
- **Pronunciation has not been heard on any platform.** The development machine has no Japanese voice
  for Windows, and installing Open JTalk in WSL was not possible, so the speech code paths are
  untested beyond "no voice: speaker buttons hidden".
- **Drawing has not been tried with real strokes** on the native apps (mouse, touch or pen). The judge
  itself is covered by the engine tests.
- Desktop transitions (page slides, the cross-fade on theme changes, tile hover) were written after the
  last visual check and have not been watched running.

## Known limitations

- **Mica on Windows.** The brief asks for Mica; the visual direction asks for flat colour without
  glass. Mica is used only behind the title bar and the navigation pane; pages are flat.
- **Packages.** The AppImage needs `appimagetool`, the Flatpak needs `flatpak-builder`; neither was
  available, so only the AppImage folder was built and run. The MSIX script has not been run.
- **Icons.** The Apple app icon's dark and tinted variants are copies of the light one, and the
  icons still show 筆 (brush), from the app's first name. New artwork for "Akarui" is still to be made.
- **JLPT levels** are community estimates; the source's licence must be confirmed before distribution
  (see the README).
- **Sync** depends on the sync service delivering whole files; a file caught mid-copy is skipped and
  merged on the next sync.

## The rename from Fude

Done everywhere in code, ids and packaging (`app.akarui.Akarui`, `app.akarui.android`). Kept on
purpose for existing progress: the web app's IndexedDB name `fude`, and restoring backups that say
`"app": "fude"`. The desktop apps move a `Fude` data folder to `Akarui` on first start. App ids
changed, so an Android or Apple build installs as a new app; no build had been distributed under the
old ids.
