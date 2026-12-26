#!/bin/bash
# The README's screenshots of the Mac app, in the light theme, of a learner with 80 days of history.
#
#   tools/screenshots/mac.sh <folder>      from the repository's root, after npm run engine && npm run packs
#
# Builds the Debug app, then launches it once per screenshot with the Debug launch arguments that open
# a page, a kanji, a session or the Settings window, and captures its windows by number. Nothing is
# clicked, so macOS asks for no permission to control the computer, and nothing but the app's own
# windows is captured. The progress is a temporary copy of a sample backup; the learner's own progress
# is never touched.
set -euo pipefail

output_folder=$(cd "${1:?Give a folder for the screenshots.}" && pwd)
repository_root=$(cd "$(dirname "$0")/../.." && pwd)
build_folder="${TMPDIR:-/tmp}/akarui-screenshots-build"
app="$build_folder/Build/Products/Debug/Akarui-macOS.app/Contents/MacOS/Akarui-macOS"
# The sandboxed app can only read the backup inside its own container.
sample_backup="$HOME/Library/Containers/app.akarui.Akarui/Data/tmp/akarui-sample-backup.json"

make_light_sample_backup() {
  mkdir -p "$(dirname "$sample_backup")"
  node "$repository_root/tests/makeSampleBackup.ts" "$sample_backup"
  node -e '
    const fs = require("fs");
    const backup = JSON.parse(fs.readFileSync(process.argv[1], "utf8"));
    backup.general.settings.appearance.colorMode = "light";
    fs.writeFileSync(process.argv[1], JSON.stringify(backup));
  ' "$sample_backup"
}

build_app() {
  (cd "$repository_root/apps/apple" && xcodegen -q)
  xcodebuild build -quiet -project "$repository_root/apps/apple/Akarui.xcodeproj" -scheme Akarui-macOS \
    -destination platform=macOS -derivedDataPath "$build_folder" \
    CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM=
}

# take_screenshot <name> <window> <seconds to wait> [launch arguments…]: the window titled <window>,
# or the largest one when it is "main", with any sheet on it. The flag without a value comes last:
# AppKit reads "-name value" pairs, and would take the next argument for its value.
take_screenshot() {
  local name=$1 window_title=$2 seconds=$3
  shift 3
  AKARUI_SAMPLE_BACKUP="$sample_backup" "$app" -AppleLanguages "(en)" -AppleLocale en_US "$@" -AkaruiFreshProgress >/dev/null 2>&1 &
  local app_process=$!
  sleep "$seconds"
  osascript -e 'tell application id "app.akarui.Akarui" to activate' >/dev/null 2>&1 || true
  sleep 1.5

  local windows window_number
  windows=$(swift "$repository_root/tools/screenshots/WindowNumbers.swift" Akarui)
  if [ "$window_title" = main ]; then
    window_number=$(echo "$windows" | sort -t$'\t' -k2,2nr | head -1 | cut -f1)
  else
    window_number=$(echo "$windows" | awk -F'\t' -v title="$window_title" '$4 == title { print $1; exit }')
  fi
  screencapture -x -o -l "$window_number" "$output_folder/mac-$name.png"
  echo "mac-$name.png"

  kill "$app_process"
  wait "$app_process" 2>/dev/null || true
}

make_light_sample_backup
build_app
take_screenshot learn main 12
take_screenshot cards main 12 -AkaruiStartPage Cards
take_screenshot character main 14 -AkaruiOpenCharacter 水
take_screenshot lessons main 12 -AkaruiStartPage Lessons
take_screenshot reading main 12 -AkaruiStartPage Reading
take_screenshot exercises main 12 -AkaruiStartPage Exercises
take_screenshot progress main 12 -AkaruiStartPage Progress
take_screenshot session main 16 -AkaruiStartSession YES
# The Settings window reopens on the pane last used; choose Sound once by hand before.
take_screenshot settings-sound Sound 14 -AkaruiOpenSettings YES
echo "Resize them for the README with: sips -Z 1600 <file>"
