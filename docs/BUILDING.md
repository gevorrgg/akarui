# Building Akarui

Every native app loads the same engine bundle, `engine-dist/akarui-engine.js`, and the same content,
`public/content/`. Build the bundle first, after cloning and after any change in `src/`:

    npm ci
    npm run engine

## Windows and Linux

Both are .NET 10 apps that share `apps/dotnet/Akarui.Shared` (engine connection, SQLite progress,
sync, protocol types). The engine runs in Jint, inside the app.

    dotnet test apps/dotnet/Akarui.Shared.Tests

### Windows

Needs Windows 10 1809 or later and the .NET 10 SDK. The Windows App SDK comes from NuGet.

    dotnet build apps/dotnet/Akarui.Windows -c Release

To make an MSIX package (signed when a certificate is given):

    powershell -File packaging/windows/Package.ps1 [-CertificatePath akarui.pfx -CertificatePassword …]

### Linux

Needs the .NET 10 SDK and GTK 4 with libadwaita (`libadwaita-1-0`, `libgtk-4-1`). Pronunciation uses
Open JTalk with the mei voice when it is installed (`open-jtalk`, `open-jtalk-mecab-naist-jdic`,
`hts-voice-nitech-jp-atr503-m001` or the mei voice from MMDAgent).

    dotnet run --project apps/dotnet/Akarui.Linux

Packages:

    flatpak-builder --user --install build-flatpak packaging/linux/app.akarui.Akarui.yml
    packaging/linux/build-appimage.sh          needs appimagetool on the PATH

After changing NuGet dependencies, regenerate the offline sources the Flatpak build uses:

    python3 packaging/linux/generate-nuget-sources.py

## Android

Needs Android Studio (or the Android SDK with JDK 17). Open `apps/android` in Android Studio, or from a
shell create the Gradle wrapper once and build:

    cd apps/android
    gradle wrapper
    ./gradlew assembleDebug

The build copies the engine, content, design tokens and font from the repository into the APK, so
`npm run engine` must have run first. The engine runs in QuickJS; progress is kept with Room.

## Apple

Needs a Mac with Xcode 26 (for Liquid Glass) and [XcodeGen](https://github.com/yonaskolb/XcodeGen):

    brew install xcodegen
    cd apps/apple
    xcodegen
    open Akarui.xcodeproj

One SwiftUI code base builds the iPhone and iPad app (`Akarui-iOS`) and the Mac app (`Akarui-macOS`).
The engine runs in JavaScriptCore; progress is kept in SQLite. Choose your team under Signing before
running on a device.
