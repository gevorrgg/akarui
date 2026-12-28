# Making a release

A release is a tag `v<version>` with one download per platform. The file names carry no version, so
that the README's links to `releases/latest/download/<name>` always give the newest build:

| File | Built | How |
| --- | --- | --- |
| `Akarui-windows-x64.zip`, `Akarui-windows-arm64.zip` | GitHub Actions | `.github/workflows/release.yml`, when the tag is pushed |
| `Akarui-linux-x86_64.AppImage` | GitHub Actions | the same workflow |
| `Akarui-macOS.dmg` | on a Mac | below |
| `Akarui-iOS-unsigned.ipa` | on a Mac | below |
| `Akarui-android.apk` | on a Mac (or any computer with the Android SDK) | below; needs the signing key |

Every app carries the reading library and both recorded voices. Verify the APK and IPA contain
the library, both CAF files and their matching indexes. Android must store the CAF files uncompressed
so the player can seek directly to a clip. Keep recordings out of the widget extensions. The packs live in their own
releases, `voices-1` and `reading-1`, and `npm run packs` downloads them (the workflow does too). After
rebuilding a pack, upload it as a new release (`voices-2`, `reading-2`) and update the file names and
SHA-256 in `tools/downloadPacks.ts`.

## 1. Version

Raise the version in all apps, the same everywhere:

- `package.json` and the two root version fields in `package-lock.json`
- `apps/apple/project.yml`: `MARKETING_VERSION`, and `CURRENT_PROJECT_VERSION` by one
- `apps/android/app/build.gradle.kts`: `versionName`, and `versionCode` (major × 10000 + minor × 100 + patch)
- `packaging/windows/Package.ps1` and `packaging/linux/app.akarui.Akarui.metainfo.xml`, when they name it
- `apps/dotnet/Directory.Build.props`, `apps/dotnet/Akarui.Windows/app.manifest` and
  the "About" lines of the Linux and Windows settings (`SettingsView.cs`)

## 2. Check

Run every check of [AGENTS.md](../AGENTS.md#checking-a-change), with the packs in place
(`npm run engine && npm run packs`).

## 3. Build on a Mac

    npm run engine && npm run packs
    cd apps/apple && xcodegen

The Mac app, universal (Apple silicon and Intel), signed ad hoc, as a disk image:

    xcodebuild build -project Akarui.xcodeproj -scheme Akarui-macOS -configuration Release \
      -destination 'generic/platform=macOS' -derivedDataPath build/mac \
      CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM=
    mkdir -p build/dmg && ditto build/mac/Build/Products/Release/Akarui-macOS.app build/dmg/Akarui.app
    ln -s /Applications build/dmg/Applications
    hdiutil create -volname Akarui -srcfolder build/dmg -format UDZO -fs HFS+ Akarui-macOS.dmg

Without a Developer ID the app is not notarized, so the first launch needs **Open Anyway** in System
Settings › Privacy & Security, as the README says. With a Developer ID, sign with it and notarize
(`xcrun notarytool submit … --wait`, then `xcrun stapler staple`), and drop that line from the README.

Ad-hoc Mac packages have **no App Group**. Do not advertise personal widget decks for those
packages. For shared decks, build the app and its embedded Card Deck extension with the same
team and verify both entitlements as described in [WIDGETS.md](WIDGETS.md#packaging-and-verification).

The iPhone and iPad app, unsigned, for sideloading tools that sign it with the user's Apple ID:

    xcodebuild build -project Akarui.xcodeproj -scheme Akarui-iOS -configuration Release \
      -destination 'generic/platform=iOS' -derivedDataPath build/ios CODE_SIGNING_ALLOWED=NO
    mkdir -p build/ipa/Payload && ditto build/ios/Build/Products/Release-iphoneos/Akarui-iOS.app build/ipa/Payload/Akarui.app
    (cd build/ipa && zip -qry ../../Akarui-iOS-unsigned.ipa Payload)

On iOS a signing tool must retain and sign the embedded extension and provision the **same**
App Group for both identifiers. An unsigned IPA alone does not demonstrate widget data sharing.

The Android app, minified and signed:

    cd apps/android
    AKARUI_SIGNING=~/.akarui/release-signing.properties ./gradlew assembleRelease
    cp app/build/outputs/apk/release/app-release.apk Akarui-android.apk

Check the **final files**, not just the build directories. Run this in Bash from the repository
root after `npm run packs` has verified the originals. The two Android CAF entries must both say
`Stored`: the player needs a seekable file descriptor. Run the [playback checks](BUILDING.md#android)
on a disposable Android emulator and [both Apple form factors](BUILDING.md#apple).

    (
      set -e
      apk=apps/android/Akarui-android.apk
      ipa=apps/apple/Akarui-iOS-unsigned.ipa
      for pack in content-packs/speech/akarui-speech-*; do
        cmp "$pack" <(unzip -p "$apk" "assets/speech/${pack##*/}")
        cmp "$pack" <(unzip -p "$ipa" "Payload/Akarui.app/speech/${pack##*/}")
      done
      test "$(unzip -lv "$apk" | grep -c 'Stored.*assets/speech/.*[.]caf$')" -eq 2
      test "$(unzip -Z1 "$ipa" | grep -c '[.]caf$')" -eq 2
    )

### The Android signing key

`~/.akarui/akarui-release.jks` and `~/.akarui/release-signing.properties` (its passwords) are the
app's identity on Android: a phone installs an update only when it is signed with the same key. They
are not in git. **Keep a copy somewhere safe**: if the key is lost, users have to uninstall the app
(and lose its progress, unless they made a backup) to install a newer version.

## 4. Publish

1. Commit and push the tested change to main. Check the CI run, write the release notes
   and create a draft for the exact commit to be tagged:

       gh release create v3.5.1 --draft --target "$(git rev-parse HEAD)" --title "Akarui 3.5.1" --notes-file notes.md \
         Akarui-macOS.dmg Akarui-iOS-unsigned.ipa Akarui-android.apk

2. Tag and push: `git tag -a v3.5.1 -m "Akarui 3.5.1" && git push origin v3.5.1`. The Release workflow builds
   the Windows and Linux files and attaches them to the draft (about 15 minutes).
3. When the release has all six files, publish it: `gh release edit v3.5.1 --draft=false --latest`.

The workflow can also be started by hand for a tag that exists (Actions › Release › Run workflow).

## Screenshots

The README uses isolated test profiles and a learner with 80 simulated days of history.
To make the latter for other devices:

    node tests/makeSampleBackup.ts /tmp/sample-backup.json

- **iPhone**: with the simulator in English and its status bar set
  (`xcrun simctl status_bar booted override --time 9:41 …`), run the UI test
  `StudyFlowUITests/testScreenshotsOfALearnerWithHistory` with `TEST_RUNNER_AKARUI_SAMPLE_BACKUP`
  (the backup) and `TEST_RUNNER_AKARUI_SHOTS` (a folder for the screenshots).
- **Mac**: `tools/screenshots/mac.sh <folder>` builds a Debug app, restores the
  sample into a temporary progress database, opens each page with the launch arguments of
  [BUILDING.md](BUILDING.md#apple) and captures only the launched process's windows
  (`screencapture -l`). The script sets the appearance and the Sound pane for that
  process, including a separate dark Progress capture.
- **Android**: push the backup to the emulator's Download folder, restore it in Settings › Restore,
  and take `adb exec-out screencap -p`.
- **Linux**: run the app in Xvfb (the Docker image of [BUILDING.md](BUILDING.md#linux)) and capture
  the window with `import`; `xdotool` clicks through the pages.

Put dedicated captures in `docs/screenshots/`, at most 1,600 pixels wide. Link to existing
UI-test images under `docs/checks/` directly when they are already suitable for the gallery.

Capture a Mac window by ID with `screencapture -x -o -l`, not a desktop rectangle.
Keep the native alpha channel through resizing. If XCTest has flattened a window,
recapture it or use the compositor's coverage from a matching window at the same
backing scale. For mobile gallery images, use the outer corners of the simulator
framebuffer or emulator skin, without adding a bezel or a camera cutout.
Keep the source captures for test comparisons.

Run `swift tools/screenshots/CheckGallery.swift` from the repository root. It checks
all four corners of each README screenshot, including linked PNGs and the dark
hero. Inspect the results on white and dark backgrounds as well: an alpha check
alone cannot reveal a dark fringe or a piece of the desktop inside the edge.
