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

Every app carries the two voices and the reading library. They are not in git: they live in their own
releases, `voices-1` and `reading-1`, and `npm run packs` downloads them (the workflow does too). After
rebuilding a pack, upload it as a new release (`voices-2`, `reading-2`) and update the file names and
SHA-256 in `tools/downloadPacks.ts`.

## 1. Version

Raise the version in all apps, the same everywhere:

- `apps/apple/project.yml`: `MARKETING_VERSION`, and `CURRENT_PROJECT_VERSION` by one
- `apps/android/app/build.gradle.kts`: `versionName`, and `versionCode` (major × 10000 + minor × 100 + patch)
- `packaging/windows/Package.ps1` and `packaging/linux/app.akarui.Akarui.metainfo.xml`, when they name it
- the "About" lines of the Linux and Windows settings (`SettingsView.cs`), which say "Akarui 3.0"

## 2. Check

Run every check of [CLAUDE.md](../CLAUDE.md#checking-a-change), with the packs in place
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

The iPhone and iPad app, unsigned, for sideloading tools that sign it with the user's Apple ID:

    xcodebuild build -project Akarui.xcodeproj -scheme Akarui-iOS -configuration Release \
      -destination 'generic/platform=iOS' -derivedDataPath build/ios CODE_SIGNING_ALLOWED=NO
    mkdir -p build/ipa/Payload && ditto build/ios/Build/Products/Release-iphoneos/Akarui-iOS.app build/ipa/Payload/Akarui.app
    (cd build/ipa && zip -qry ../../Akarui-iOS-unsigned.ipa Payload)

The Android app, minified and signed:

    cd apps/android
    AKARUI_SIGNING=~/.akarui/release-signing.properties ./gradlew assembleRelease
    cp app/build/outputs/apk/release/app-release.apk Akarui-android.apk

### The Android signing key

`~/.akarui/akarui-release.jks` and `~/.akarui/release-signing.properties` (its passwords) are the
app's identity on Android: a phone installs an update only when it is signed with the same key. They
are not in git. **Keep a copy somewhere safe**: if the key is lost, users have to uninstall the app
(and lose its progress, unless they made a backup) to install a newer version.

## 4. Publish

1. Write the release notes, then create the release as a draft with the Mac-built files:

       gh release create v3.0.0 --draft --title "Akarui 3.0.0" --notes-file notes.md \
         Akarui-macOS.dmg Akarui-iOS-unsigned.ipa Akarui-android.apk

2. Commit, tag and push: `git tag v3.0.0 && git push origin main v3.0.0`. The Release workflow builds
   the Windows and Linux files and attaches them to the draft (about 15 minutes).
3. When the release has all six files, publish it: `gh release edit v3.0.0 --draft=false --latest`.

The workflow can also be started by hand for a tag that exists (Actions › Release › Run workflow).

## Screenshots

The README's screenshots show a learner with 80 simulated days of history. Make the sample once:

    node tests/makeSampleBackup.ts /tmp/sample-backup.json

- **iPhone**: with the simulator in English and its status bar set
  (`xcrun simctl status_bar booted override --time 9:41 …`), run the UI test
  `StudyFlowUITests/testScreenshotsOfALearnerWithHistory` with `TEST_RUNNER_AKARUI_SAMPLE_BACKUP`
  (the backup) and `TEST_RUNNER_AKARUI_SHOTS` (a folder for the screenshots).
- **Mac**, in the light theme: `tools/screenshots/mac.sh <folder>` builds a Debug app, restores the
  sample into a temporary progress database, opens each page with the launch arguments of
  [BUILDING.md](BUILDING.md#apple) and captures only Akarui's own window (`screencapture -l`).
  Set System Settings › Appearance to Light first, and pick the Sound pane in Settings once by hand:
  the Settings window reopens on the pane last used. The UI test `ReadmeScreenshotsUITests` does the
  same through Xcode, once UI automation is allowed (`sudo automationmodetool
  enable-automationmode-without-authentication`).
- **Android**: push the backup to the emulator's Download folder, restore it in Settings › Restore,
  and take `adb exec-out screencap -p`.
- **Linux**: run the app in Xvfb (the Docker image of [BUILDING.md](BUILDING.md#linux)) and capture
  the window with `import`; `xdotool` clicks through the pages.

They go in `docs/screenshots/`, at most 1,600 pixels wide.
