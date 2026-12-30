#!/bin/bash
# Package the same self-contained publish as the AppImage. Run on Linux after
# build-appimage.sh, or supply the root of a previously extracted AppImage.
#   bash packaging/linux/build-deb.sh build-appimage/Akarui.AppDir 3.6.2 Akarui-linux-amd64.deb
set -euo pipefail
export LC_ALL=C

if [[ $# != 3 || ! $2 =~ ^[0-9]+\.[0-9]+\.[0-9]+$ || $3 != *.deb ]]; then
  echo "Usage: $0 APPDIR VERSION OUTPUT.deb" >&2
  exit 2
fi

repository_root=$(cd "$(dirname "$0")/../.." && pwd)
app_dir=$1
version=$2
destination=$3
application=usr/lib/akarui
metadata=usr/share/metainfo/app.akarui.Akarui.metainfo.xml

fail() {
  echo "Cannot package Akarui: $*" >&2
  exit 1
}

# Refuse incomplete local publishes or mismatched release tags before building.
check_payload() {
  local file
  for file in "$metadata" usr/share/applications/app.akarui.Akarui.desktop \
    usr/share/icons/hicolor/512x512/apps/app.akarui.Akarui.png \
    "$application"/{Akarui,Akarui.dll,libcoreclr.so,Engine/akarui-engine.js,Content/akarui-reading.sqlite} \
    "$application"/Speech/akarui-speech-{female,male}{.caf,-index.json}; do
    [[ -s "$app_dir/$file" ]] || fail "missing $file"
  done

  [[ -x "$app_dir/usr/bin/akarui" && "$app_dir/usr/bin/akarui" -ef "$app_dir/$application/Akarui" ]] ||
    fail "invalid launcher in usr/bin"
  readelf -h "$app_dir/$application/Akarui" | grep -q 'Machine:.*X86-64' || fail "expected an x86-64 executable"
  local release
  release=$(sed -n 's/.*<release version="\([^"]*\)".*/\1/p' "$app_dir/$metadata" | head -n 1)
  [[ "$release" == "$version" ]] || fail "requested $version but the application metadata says $release"
}

write_package_metadata() {
  local installed_size
  installed_size=$(du -sk "$package_root/usr" | cut -f1)
  # GTK acquired a built-in media backend in 4.19.2. Earlier versions use
  # a separate plugin for the WAV files played by Gtk.MediaFile.
  cat > "$package_root/DEBIAN/control" <<CONTROL
Package: akarui
Version: $version
Section: education
Priority: optional
Architecture: amd64
Maintainer: gevorrgg <gevorrgg@users.noreply.github.com>
Homepage: https://github.com/gevorrgg/akarui
Installed-Size: $installed_size
Depends: libadwaita-1-0 (>= 1.5), libgtk-4-1 (>= 4.14), libgtk-4-1 (>= 4.19.2) | libgtk-4-media-gstreamer,
 gstreamer1.0-plugins-base, gstreamer1.0-plugins-good, libfontconfig1, libhtsengine1,
 libc6 (>= 2.38), libgcc-s1, libstdc++6 (>= 13.1), libssl3t64, libicu74 | libicu76 | libicu77 | libicu78,
 ca-certificates, libgssapi-krb5-2, tzdata, zlib1g
Description: Learn Japanese kana, kanji and vocabulary
 Study with spaced repetition, handwriting exercises, recorded Japanese
 voices and an offline reading library. Progress stays in your own profile.
CONTROL
  (cd "$package_root" && find usr -type f -print0 | sort -z | xargs -0 md5sum > DEBIAN/md5sums)
}

check_payload
workspace=$(mktemp -d)
trap 'rm -rf "$workspace"' EXIT
package_root="$workspace/package"
mkdir -p "$package_root/DEBIAN" "$(dirname "$destination")"
# Only usr/ belongs on the host. The AppImage launcher and its root-level
# desktop files stay out of the package. No install or removal script touches home.
cp -a "$app_dir/usr" "$package_root/"
install -Dm644 "$repository_root/LICENSE.md" "$package_root/usr/share/doc/akarui/copyright"
write_package_metadata
chmod -R u=rwX,go=rX "$package_root"

dpkg-deb --root-owner-group -Zgzip -z6 --build "$package_root" "$workspace/akarui.deb"
[[ $(dpkg-deb --field "$workspace/akarui.deb" Version) == "$version" ]] || fail "incorrect package version"
dpkg-deb --contents "$workspace/akarui.deb" > /dev/null
mv "$workspace/akarui.deb" "$destination"
echo "Built $destination"
