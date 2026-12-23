#!/bin/bash
# Builds Akarui as an AppImage: a self-contained .NET publish of the Linux app inside an AppDir.
#
#   packaging/linux/build-appimage.sh            # from the repository root, after npm run build:engine
#
# Needs the .NET 10 SDK. Produces build-appimage/Akarui.AppDir, and Akarui-x86_64.AppImage when
# appimagetool is on PATH (https://github.com/AppImage/appimagetool). The AppImage uses the host's
# GTK 4 (4.14 or newer) and libadwaita (1.5 or newer), which every current GNOME-based distribution
# ships. When this machine has Open JTalk with a dictionary and an HTS voice, they are bundled so
# Japanese speech works on machines without them.
set -euo pipefail

repository_root=$(cd "$(dirname "$0")/../.." && pwd)
output_root="$repository_root/build-appimage"
app_dir="$output_root/Akarui.AppDir"
install_dir="$app_dir/usr/lib/akarui"

find_first_folder() {
  for folder in "$@"; do
    if [ -d "$folder" ]; then
      echo "$folder"
      return
    fi
  done
}

publish_app() {
  rm -rf "$app_dir"
  dotnet publish "$repository_root/apps/dotnet/Akarui.Linux/Akarui.Linux.csproj" \
    -c Release -r linux-x64 --self-contained -nologo -v q -o "$install_dir"
}

add_desktop_integration() {
  mkdir -p "$app_dir/usr/bin" "$app_dir/usr/share/applications" "$app_dir/usr/share/metainfo"
  ln -sf ../lib/akarui/Akarui "$app_dir/usr/bin/akarui"

  cp "$repository_root/packaging/linux/app.akarui.Akarui.desktop" "$app_dir/usr/share/applications/"
  cp "$repository_root/packaging/linux/app.akarui.Akarui.metainfo.xml" "$app_dir/usr/share/metainfo/"
  install -Dm644 "$repository_root/public/icons/icon-512.png" "$app_dir/usr/share/icons/hicolor/512x512/apps/app.akarui.Akarui.png"

  # appimagetool expects the desktop file and icon at the top of the AppDir.
  cp "$repository_root/packaging/linux/app.akarui.Akarui.desktop" "$app_dir/"
  cp "$repository_root/public/icons/icon-512.png" "$app_dir/app.akarui.Akarui.png"

  cat > "$app_dir/AppRun" <<'APPRUN'
#!/bin/sh
here=$(dirname "$(readlink -f "$0")")
exec "$here/usr/lib/akarui/Akarui" "$@"
APPRUN
  chmod +x "$app_dir/AppRun"
}

bundle_speech_when_available() {
  local program dictionary voices
  program=$(command -v open_jtalk || true)
  dictionary=$(find_first_folder /var/lib/mecab/dic/open-jtalk/naist-jdic /usr/share/open-jtalk/dic "$HOME/.local/share/open-jtalk/dic")
  voices=$(find_first_folder /usr/share/hts-voice "$HOME/.local/share/hts-voice")

  if [ -z "$program" ] || [ -z "$dictionary" ] || [ -z "$voices" ]; then
    echo "Open JTalk not found on this machine: the AppImage will use the host's Japanese speech, if any."
    return
  fi

  install -Dm755 "$program" "$install_dir/bin/open_jtalk"
  mkdir -p "$install_dir/share/open-jtalk"
  cp -rL "$dictionary" "$install_dir/share/open-jtalk/dic"
  cp -rL "$voices" "$install_dir/share/hts-voice"
  echo "Bundled Open JTalk from $program"
}

package_when_tool_available() {
  if ! command -v appimagetool >/dev/null; then
    echo "AppDir ready at $app_dir (install appimagetool to produce the .AppImage)."
    return
  fi

  ARCH=x86_64 appimagetool "$app_dir" "$output_root/Akarui-x86_64.AppImage"
  echo "Built $output_root/Akarui-x86_64.AppImage"
}

publish_app
add_desktop_integration
bundle_speech_when_available
package_when_tool_available
