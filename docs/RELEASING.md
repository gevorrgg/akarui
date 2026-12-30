# Making a release

A release is a tag `v<version>` with installers for the desktop platforms. The file names carry no version, so
that the README's links to `releases/latest/download/<name>` always give the newest build:

| File | Built | How |
| --- | --- | --- |
| `Akarui-windows-x64-setup.exe`, `Akarui-windows-arm64-setup.exe` | GitHub Actions | [Windows Setup](#windows-setup) |
| `Akarui-windows-x64.msi`, `Akarui-windows-arm64.msi` | GitHub Actions | [Windows Installer](#windows-installer-msi) |
| `Akarui-linux-amd64.deb` | GitHub Actions | [Debian package](#debian-package) |
| `Akarui-linux-x86_64.AppImage` | GitHub Actions | portable alternative for other distributions |
| `Akarui-macOS.pkg` | on a Mac | [macOS Installer](#macos-installer) |
| `Akarui-iOS-unsigned.ipa` | on a Mac | below |
| `Akarui-android.apk` | on a Mac (or any computer with the Android SDK) | below; needs the signing key |

Every app carries the reading library and both recorded voices. Verify the APK and IPA contain
the library, both CAF files and their matching indexes. Android must store the CAF files uncompressed
so the player can seek directly to a clip. Keep recordings out of the widget extensions. The packs live in their own
releases, `voices-1` and `reading-2`, and `npm run packs` downloads them (the workflow does too). Since 3.5.3 the downloader
checks the original voices, appends the small checked-in starter recordings and validates the
combined audio and index hashes. It can reuse an already verified result. The published
`voices-1` files remain unchanged. After rebuilding a base pack, upload it as a new release
(`voices-2`, `reading-3`) with `--latest=false` and update the file names and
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

## 3. Build the installers

### Windows Setup

The [release workflow](../.github/workflows/release.yml) publishes a self-contained WinUI
build for each CPU. To reproduce it on Windows, install NSIS 3.09 or later, run
`npm run engine && npm run packs` and use a clean output folder per architecture:

    $architecture = 'x64'     # or 'arm64'
    $version = (Get-Content package.json -Raw | ConvertFrom-Json).version
    $build = "build-windows/$architecture"
    dotnet publish apps/dotnet/Akarui.Windows -c Release -r "win-$architecture" --self-contained -o "$build/Akarui"
    node packaging/windows/prepare-installer.mjs $build $architecture $version
    & "${env:ProgramFiles(x86)}\NSIS\makensis.exe" /WX /V3 "$build/Installer.nsi"

The [preparation script](../packaging/windows/prepare-installer.mjs) checks the architecture,
version, WinUI resource index and offline packs. Keep the app's own `Akarui.pri` beside
`Akarui.exe`: the framework indexes alone cannot load the compiled application XAML.
The [Windows publish target](../apps/dotnet/Akarui.Windows/Directory.Build.targets)
includes this file for unpackaged builds, including repackaged tags.

[Setup](../packaging/windows/Installer.nsi) installs under
`%LOCALAPPDATA%\Programs\Akarui`, creates a Start menu shortcut and registers an
uninstaller for this user. Only files from the publish tree are listed for removal.
The learner profile lives separately, in `%LOCALAPPDATA%\Akarui`.

Setup and its uninstaller check the executable behind a visible Akarui window before
changing files. They ask before requesting a normal close. Silent installation stops
with exit code 32 instead of closing a running app. A read-only file or a lock held by
another program is not proof that Akarui is running. If an old uninstaller reports
that warning in error, run the current EXE over it before switching formats.

Test the resulting EXE, not just the publish folder. On a disposable, matching Windows
account with an interactive desktop, use PowerShell 7 to check silent install, startup,
restart, cancellation with an open window, repair while a portable copy is running,
file hashes and removal with a read-only launcher:

    ./packaging/windows/Test-Installer.ps1 -Installer "$build/Akarui-windows-$architecture-setup.exe" -Version $version

The [startup test](../packaging/windows/Test-Startup.ps1) uses Windows PowerShell's UI
Automation client to wait for the enabled Start Learning button on Learn, then closes
and reopens the app with the same temporary profile. A window that immediately closes
or only shows a startup error fails the check. CI runs this on the published x64 app;
the release job also tests the installed x64 copy.

### Windows Installer (MSI)

Run the commands under Windows Setup first. Build the MSI from the same checked directory,
not from the EXE. [Build-Msi.ps1](../packaging/windows/Build-Msi.ps1) installs WiX 5.0.2
and its native dialogs in the build folder. No global WiX installation is needed.

    ./packaging/windows/Build-Msi.ps1 -BuildFolder $build -Architecture $architecture -Version $version

The package embeds its cabinet. Keep the [UpgradeCode](../packaging/windows/Installer.wxs)
and the [component namespace](../packaging/windows/prepare-msi.mjs) stable across releases.
Each file's component ID depends on the target CPU and relative path, not the version
or the order of files. Each component has a current-user registry key path. The application
profile is never an installer component.

Both installers target the current account and the same Start shortcut. Update in place
with the same format. To switch formats, remove the existing installation first; the
installers block mixed ownership. Run silent installation in the target user's session,
not as SYSTEM, for example:

    msiexec.exe /i Akarui-windows-x64.msi /qn /norestart /L*v install.log

Before attaching either installer, the release workflow runs the following check on
matching x64 and Arm64 Windows hosts. Use only a disposable account. Supply
`-PreviousSetup` with the path to an earlier EXE to test an in-place upgrade as well.

    ./packaging/windows/Test-Msi.ps1 -Installer "$build/Akarui-windows-$architecture.msi" -Setup "$build/Akarui-windows-$architecture-setup.exe" -Version $version

Neither installer is Authenticode-signed; disclose this in the notes.

### Debian package

The Linux job builds the AppImage and packages the same AppDir for Debian and Ubuntu.
After [building the AppDir](BUILDING.md#linux), run on Linux with binutils and dpkg:

    version=$(node -p 'require("./package.json").version')
    bash packaging/linux/build-deb.sh build-appimage/Akarui.AppDir "$version" Akarui-linux-amd64.deb

On a disposable amd64 host install with `sudo apt install ./Akarui-linux-amd64.deb`.
Check the menu entry, `/usr/bin/akarui` and both recorded voices, then remove the package
with `sudo apt remove akarui`. The package contains only system files under `/usr`.

### macOS Installer

    npm run engine && npm run packs
    cd apps/apple && xcodegen

Build the universal app (Apple silicon and Intel), then package that signed bundle:

    xcodebuild build -project Akarui.xcodeproj -scheme Akarui-macOS -configuration Release \
      -destination 'generic/platform=macOS' -derivedDataPath build/mac \
      CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM=
    bash ../../packaging/macos/build-pkg.sh build/mac/Build/Products/Release/Akarui-macOS.app Akarui-macOS.pkg
    installer -showChoicesXML -pkg Akarui-macOS.pkg -target /
    pkgutil --expand-full Akarui-macOS.pkg "$(mktemp -d)/expanded"

The package installs one non-relocatable `/Applications/Akarui.app` and replaces the
whole bundle on update. Verify the expanded app with `codesign --verify --deep --strict
--all-architectures`. Without Developer ID, the app is ad hoc signed, the package is
unsigned and neither is notarized. Disclose this in the release notes. With Developer ID,
sign the app and extension with Developer ID Application, set `AKARUI_INSTALLER_IDENTITY`
to the Developer ID Installer certificate name for the packaging step, then notarize
and staple the package.

Ad-hoc Mac packages have **no App Group**. Do not advertise personal widget decks for those
packages. For shared decks, build the app and its embedded Card Deck extension with the same
team and verify both entitlements as described in [WIDGETS.md](WIDGETS.md#packaging-and-verification).

### Mobile packages

From `apps/apple`, build the iPhone and iPad app unsigned for sideloading tools that
sign it with the user's Apple ID:

    xcodebuild build -project Akarui.xcodeproj -scheme Akarui-iOS -configuration Release \
      -destination 'generic/platform=iOS' -derivedDataPath build/ios CODE_SIGNING_ALLOWED=NO
    mkdir -p build/ipa/Payload && ditto build/ios/Build/Products/Release-iphoneos/Akarui-iOS.app build/ipa/Payload/Akarui.app
    (cd build/ipa && zip -qry ../../Akarui-iOS-unsigned.ipa Payload)

On iOS a signing tool must retain and sign the embedded extension and provision the **same**
App Group for both identifiers. An unsigned IPA alone does not demonstrate widget data sharing.

The Android app, minified and signed:

    cd ../android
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

       gh release create v3.6.2 --draft --target "$(git rev-parse HEAD)" --title "Akarui 3.6.2" --notes-file notes.md \
         apps/apple/Akarui-macOS.pkg apps/apple/Akarui-iOS-unsigned.ipa apps/android/Akarui-android.apk

2. Tag and push: `git tag -a v3.6.2 -m "Akarui 3.6.2" && git push origin v3.6.2`. The Release workflow builds
   the Windows and Linux files and attaches them to the draft (about 15 minutes).
3. Check the nine files above and the installer links in the notes. When ready to publish,
   run `gh release edit v3.6.2 --draft=false --latest`.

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
  process. Capture Profile in both light and dark appearances.
- **Android**: push the backup to the emulator's Download folder, restore it in Profile › Data › Restore,
  and take `adb exec-out screencap -p`.
- **Linux**: run the app in Xvfb (the Docker image of [BUILDING.md](BUILDING.md#linux)) and capture
  the window with `import`; `xdotool` clicks through the pages.

Put the final gallery images in `docs/screenshots/`, at most 1,600 pixels wide.
Keep intermediate captures and test recordings outside the repository.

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
