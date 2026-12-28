#!/bin/bash
# Package an already signed universal release without rebuilding or re-signing it.
# Set AKARUI_INSTALLER_IDENTITY to a Developer ID Installer identity to sign the archive.
set -euo pipefail

fail() {
  echo "build-pkg: $*" >&2
  exit 1
}

[[ $# == 2 ]] || fail "Usage: $0 path/to/Akarui.app path/to/Akarui-macOS.pkg"
source_app=${1%/}
output=$2
[[ -d "$source_app/Contents" && "$source_app" == *.app ]] || fail "Expected a macOS app bundle."
[[ "$output" == *.pkg && ! -d "$output" ]] || fail "Expected a .pkg output file."

bundle_value() {
  plutil -extract "$2" raw "$1/Contents/Info.plist"
}

check_universal_binary() {
  local executable architectures
  executable=$(bundle_value "$1" CFBundleExecutable)
  architectures=$(lipo -archs "$1/Contents/MacOS/$executable")
  [[ " $architectures " == *" arm64 "* && " $architectures " == *" x86_64 "* ]] ||
    fail "$executable must support Apple silicon and Intel."
}

identifier=$(bundle_value "$source_app" CFBundleIdentifier)
version=$(bundle_value "$source_app" CFBundleShortVersionString)
minimum_os=$(bundle_value "$source_app" LSMinimumSystemVersion)
[[ "$identifier" == app.akarui.Akarui ]] || fail "Unexpected bundle identifier: $identifier"
[[ "$version" =~ ^[0-9]+[.][0-9]+[.][0-9]+$ && "$minimum_os" =~ ^[0-9]+([.][0-9]+)*$ ]] ||
  fail "Invalid app version or minimum macOS version."
check_universal_binary "$source_app"
check_universal_binary "$source_app/Contents/PlugIns/CardWidget-macOS.appex"
for resource in akarui-engine.js akarui-reading.sqlite speech/akarui-speech-{female,male}{.caf,-index.json}; do
  [[ -s "$source_app/Contents/Resources/$resource" ]] || fail "Missing release resource: $resource"
done

workspace=$(mktemp -d "${TMPDIR:-/tmp}/akarui-package.XXXXXXXX")
trap 'rm -rf "$workspace"' EXIT
mkdir -m 755 "$workspace/root"
ditto "$source_app" "$workspace/root/Akarui.app"
codesign --verify --deep --strict --all-architectures "$workspace/root/Akarui.app"

# Replace the entire bundle on upgrade, including the widget. Never chase a
# relocated copy into a build folder, another volume or a mounted disk image.
components="$workspace/components.plist"
pkgbuild --analyze --root "$workspace/root" "$components"
[[ $(plutil -extract 0.RootRelativeBundlePath raw "$components") == Akarui.app ]] ||
  fail "Unexpected installer payload."
plutil -replace 0.BundleIsRelocatable -bool false "$components"
plutil -replace 0.BundleIsVersionChecked -bool true "$components"
plutil -replace 0.BundleHasStrictIdentifier -bool true "$components"
plutil -replace 0.BundleOverwriteAction -string upgrade "$components"
pkgbuild --root "$workspace/root" --component-plist "$components" --install-location /Applications \
  --identifier "$identifier.pkg" --version "$version" "$workspace/Akarui.pkg"

# Let Installer handle an open application and unsupported systems without
# any privileged scripts. The only payload is /Applications/Akarui.app.
cat > "$workspace/Distribution.xml" <<XML
<installer-gui-script minSpecVersion="2">
  <title>Akarui $version</title>
  <options customize="never" require-scripts="false" hostArchitectures="x86_64,arm64"/>
  <domains enable_anywhere="false" enable_currentUserHome="false" enable_localSystem="true"/>
  <volume-check>
    <allowed-os-versions><os-version min="$minimum_os"/></allowed-os-versions>
  </volume-check>
  <choices-outline><line choice="app"/></choices-outline>
  <choice id="app" visible="false"><pkg-ref id="$identifier.pkg"/></choice>
  <pkg-ref id="$identifier.pkg" version="$version">Akarui.pkg</pkg-ref>
  <pkg-ref id="$identifier.pkg"><must-close><app id="$identifier"/></must-close></pkg-ref>
</installer-gui-script>
XML

product_options=(--distribution Distribution.xml)
if [[ -n "${AKARUI_INSTALLER_IDENTITY:-}" ]]; then
  product_options+=(--sign "$AKARUI_INSTALLER_IDENTITY" --timestamp)
fi
# productbuild also searches its working directory. Only use this build's payload.
(cd "$workspace" && productbuild "${product_options[@]}" Installer.pkg)
mkdir -p "$(dirname "$output")"
mv "$workspace/Installer.pkg" "$output"
echo "Built $output for Akarui $version"
