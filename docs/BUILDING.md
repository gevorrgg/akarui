# Building Akarui

To build an app and start it in one step, use `scripts/run.cmd` or `scripts/run.sh`: see the
[README](../README.md#build-and-run). This page has the separate steps, the packages and the tests.

Every native app loads the same engine bundle, `engine-dist/akarui-engine.js`, and the same content,
`public/content/`. Build the bundle first, after cloning and after any change in `engine/`:

    npm ci
    npm run engine

After editing the [profile illustrations](../tools/data/avatars/artwork.ts), run
`npm run avatars`. This regenerates the checked-in, offline `public/content/avatars.json`
from the vector drawings. Keep the artwork keys stable: backups store those keys,
not array positions. No image generator or network connection is needed at runtime.

When changing lesson data, run `npm run decks` **before** bundling the engine. It
also rebuilds the [offline topic catalogue](WORD-TOPICS.md), review report and
the widget answer table. Run `npm run vectors` after protocol changes. Ship the
word-topic attribution file with the app content; only the compact character
answers need to be copied to a WidgetKit target.

The two natural voices and the reading library are content packs, not kept in git. Download them once
(about 190 MB; each file is checked against its SHA-256):

    npm run packs

The public `reading-1` pack is a compatibility fallback. For inline hiragana, contextual readings, passage translations
and long beginner texts, [build the current reading library](READING.md#building-it) before packaging.
`npm run packs` preserves a locally built pack when its SHA-256 matches the build report.

Run this before generating the Xcode project or building an APK. Each app offers the bundled voices
in **Settings → Sound → Voice** and uses Japanese system speech for missing clips. A development
build without the recordings can use an installed Japanese voice. The reading library needs its
own pack. To produce the packs from source, see `npm run speech` (needs VOICEVOX) and [READING.md](READING.md).

`npm run packs` extends the original `voices-1` files with [11 starter readings per voice](../tools/speech/starter)
before packaging, including both readings of 日本. It checks the original and combined files and can
upgrade an existing download offline. The addendum was recorded with VOICEVOX 0.26.2, speakers
VOICEVOX:四国めたん and VOICEVOX:青山龍星. To regenerate it with the same models and encoder, run
`npm run speech -- --starter-only`. After intentionally changing the clips, update the combined
hashes in [downloadPacks.ts](../tools/downloadPacks.ts) and the [manifest](../content-packs/speech/manifest.json).

## Windows and Linux

Both are .NET 10 apps that share `apps/dotnet/Akarui.Shared` (engine connection, SQLite progress,
sync, protocol types). The engine runs in Jint, inside the app.

    (cd apps/dotnet && dotnet test --project Akarui.Shared.Tests)

### Windows

Needs Windows 10 build 19041 or later and the .NET 10 SDK. The Windows App SDK comes from NuGet.

    dotnet build apps/dotnet/Akarui.Windows -c Release

To try the app without touching your own progress, set `AKARUI_DATA_FOLDER` to another folder before
starting it. Everything the app saves then goes there. (On Linux, `XDG_DATA_HOME` does the same.)

For the per-user Setup executable, see [Windows Setup](RELEASING.md#windows-setup).
To make an optional MSIX package instead (signed when a certificate is given):

    powershell -File packaging/windows/Package.ps1 [-CertificatePath akarui.pfx -CertificatePassword …]

### Linux

Needs the .NET 10 SDK and GTK 4 with libadwaita (`libadwaita-1-0`, `libgtk-4-1`). Pronunciation uses
Open JTalk with the mei voice when it is installed (`open-jtalk`, `open-jtalk-mecab-naist-jdic`,
`hts-voice-nitech-jp-atr503-m001` or the mei voice from MMDAgent).

    dotnet run --project apps/dotnet/Akarui.Linux

Packages:

    flatpak-builder --user --install build-flatpak packaging/linux/app.akarui.Akarui.yml
    packaging/linux/build-appimage.sh          needs appimagetool on the PATH
    bash packaging/linux/build-deb.sh build-appimage/Akarui.AppDir "$(node -p 'require("./package.json").version')" Akarui-linux-amd64.deb

The [Debian installer](RELEASING.md#debian-package) reuses the AppDir. Producing just the
AppDir and the Debian package does not require appimagetool.

After changing NuGet dependencies, regenerate the offline sources the Flatpak build uses:

    python3 packaging/linux/generate-nuget-sources.py

## Android

Needs the Android SDK with platform 37.1 (AGP installs it on the first build when it may) and JDK 17
or later; Android Studio's bundled JDK works:

    export JAVA_HOME="/Applications/Android Studio.app/Contents/jbr/Contents/Home"   # macOS
    cd apps/android
    ./gradlew assembleDebug        # or assembleRelease: minified with R8, unsigned

The build copies the engine, content, design tokens and font from the repository into the APK, so
`npm run engine` must have run first; the build stops with that advice when the bundle is missing.
The engine runs in QuickJS (quickjs-kt, whose native library is aligned for 16 KB memory pages);
progress is kept with Room. Uses AGP 9 with its built-in Kotlin support, so there is no
`kotlin-android` plugin.

Release builds are signed when the Gradle property or environment variable `AKARUI_SIGNING` names a
properties file outside the repository (`storeFile`, `storePassword`, `keyAlias`, `keyPassword`);
without it they are unsigned. See [RELEASING.md](RELEASING.md).

    AKARUI_SIGNING=~/.akarui/release-signing.properties ./gradlew assembleRelease

Tests:

    ./gradlew testDebugUnitTest            # on the computer
    ./gradlew connectedDebugAndroidTest    # on a running emulator or device

The device tests replay `spec/vectors/study-scenario.json` through QuickJS, study a whole session,
open every page, and lay a session out on a simulated half-opened foldable (book and tabletop) with
`androidx.window:window-testing`. **They erase the app's progress on the device they run on.**

For a focused voice check, run `npm run packs` at the repository root before building. With
only a disposable emulator connected, run from `apps/android`:

    ./gradlew connectedDebugAndroidTest -Pandroid.testInstrumentationRunnerArguments.package=app.akarui.android.audio

The tests check menu selection, restart, non-silent samples and playback position for both voices.
The system synthesis check needs an installed offline Japanese voice; a skip is not a playback pass.

The APK includes the [Card Deck widget](WIDGETS.md). Use a disposable launcher profile for
widget tests. Rebuild the shared answer catalogue with `npm run decks` after content changes.

## Apple

Needs a Mac with Xcode 26 or later (for Liquid Glass and the Icon Composer icon) and
[XcodeGen](https://github.com/yonaskolb/XcodeGen). Run `xcodegen` again after adding or removing a
file; the project is generated and not kept in the repository.

    brew install xcodegen
    cd apps/apple
    xcodegen
    open Akarui.xcodeproj

Both app targets bundle the reading library and voices from `content-packs/`. Neither widget needs them.

One SwiftUI code base builds the iPhone and iPad app (`Akarui-iOS`) and the Mac app (`Akarui-macOS`).
The engine runs in JavaScriptCore; progress is kept in SQLite. Choose your team under Signing before
running on a device. The app icon is `Resources/AppIcon.icon` (Icon Composer: light, dark, tinted and
clear from one file).

XcodeGen embeds a matching `CardWidget-iOS` or `CardWidget-macOS` extension. Set the **same**
`DEVELOPMENT_TEAM` for the app and extension and, if needed, override `AKARUI_APP_ID` at project
level. The extension ID is the app ID plus `.CardDeck`. For iOS devices, enable the App Groups
capability for **both** identifiers and provision `group.<app ID>.cards`. On macOS the signed build
uses the team-prefixed group `<team ID>.<app ID>.cards`. A Mac build without a team uses local
sandbox entitlements instead: bundled decks only, no access to personal data. The iOS simulator
can exercise sharing without a device certificate. See [widget checks and signing](WIDGETS.md).

For release audio checks, run the following on both an isolated iPhone and an iPad simulator
after installing the packs and running XcodeGen. The flag makes a missing pack a test failure.
The hosted tests check the audio output callback and Japanese speech fallback. The UI test
switches voices and relaunches the app with the same temporary learner.

    TEST_RUNNER_AKARUI_EXPECT_VOICES=1 xcodebuild test -project Akarui.xcodeproj -scheme Akarui-iOS \
      -destination "platform=iOS Simulator,id=$SIMULATOR_ID" -parallel-testing-enabled NO \
      -only-testing:AkaruiAudioTests -only-testing:AkaruiUITests/StudyFlowUITests/testMobileVoiceSelection

Full tests:

    xcodebuild test -project Akarui.xcodeproj -scheme Akarui-macOS -destination platform=macOS
    xcodebuild test -project Akarui.xcodeproj -scheme Akarui-iOS -destination 'platform=iOS Simulator,name=iPhone 17e'

The first runs the unit tests (protocol decoding, the progress database, fold geometry, and the
shared engine vectors through JavaScriptCore) and the Mac UI tests of the Settings window, which
drive the real app: macOS asks once to let Xcode's test runner control the computer. Only the unit
tests: add `-only-testing:AkaruiTests`, which also runs with `CODE_SIGNING_ALLOWED=NO`. The second runs the iPhone and iPad UI tests, which study a whole
session, end one early and open every page, keeping a screenshot of each kind of screen in the
result bundle. In Debug builds the launch argument `-AkaruiFreshProgress` opens an empty, temporary
progress database, so the UI tests never touch real progress; `-AkaruiTestProgress <name>` opens a
temporary one by that name, which a test can relaunch the app to find again. With
`-AkaruiFreshProgress`, the environment variable `AKARUI_SAMPLE_BACKUP=<path>` restores that backup
into the temporary database: the README's screenshots show 80 simulated days made with
`node tests/makeSampleBackup.ts <path>` (see [RELEASING.md](RELEASING.md#screenshots)).
Debug builds also open where a screenshot needs them: `-AkaruiStartPage <page>` on a page,
`-AkaruiOpenSettings YES` with the Settings window, `-AkaruiStartSession YES` in a study session and
`-AkaruiOpenCharacter <kanji>` on that character's page.
