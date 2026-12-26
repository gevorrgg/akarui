#!/bin/bash
# The README's screenshots of the Mac app, with 80 days of simulated history.
#
#   tools/screenshots/mac.sh <folder> [names…]   from the repository's root, after npm run engine && npm run packs
#
# With names (such as reader or session), only those screenshots are taken.
#
# Builds the Debug app, then launches it once per screenshot with the Debug launch arguments that open
# a page, a kanji, a session or the Settings window, and captures its windows by number. Nothing is
# clicked, so macOS asks for no permission to control the computer, and nothing but the app's own
# windows is captured. The progress is a temporary copy of a sample backup; the learner's own progress
# is never touched.
set -euo pipefail

mkdir -p "${1:?Give a folder for the screenshots.}"
output_folder=$(cd "$1" && pwd)
shift
chosen_screenshots=" $* "
repository_root=$(cd "$(dirname "$0")/../.." && pwd)
build_folder="${TMPDIR:-/tmp}/akarui-screenshots-build"
app="$build_folder/Build/Products/Debug/Akarui-macOS.app/Contents/MacOS/Akarui-macOS"
# The sandboxed app can only read the backup inside its own container.
sample_backup="$HOME/Library/Containers/app.akarui.Akarui/Data/tmp/akarui-sample-$$.json"
app_process=""

stop_sample() {
  if [ -n "$app_process" ]; then
    kill "$app_process" 2>/dev/null || true
    wait "$app_process" 2>/dev/null || true
    app_process=""
  fi
}
finish_capture() {
  stop_sample
  if [ -f "$sample_backup" ]; then unlink "$sample_backup"; fi
}
trap finish_capture EXIT

make_sample_backup() {
  mkdir -p "$(dirname "$sample_backup")"
  node "$repository_root/tests/makeSampleBackup.ts" "$sample_backup"
  node -e '
    const fs = require("fs");
    const backup = JSON.parse(fs.readFileSync(process.argv[1], "utf8"));
    backup.general.settings.appearance.colorMode = process.argv[2].toLowerCase();
    fs.writeFileSync(process.argv[1], JSON.stringify(backup));
  ' "$sample_backup" "$appearance"
}

build_app() {
  (cd "$repository_root/apps/apple" && xcodegen -q)
  xcodebuild build -quiet -project "$repository_root/apps/apple/Akarui.xcodeproj" -scheme Akarui-macOS \
    -destination platform=macOS -derivedDataPath "$build_folder" -jobs 2 \
    CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM=
}

# Whether the screenshot was asked for: every one, when no names were given.
is_chosen() {
  [ "$chosen_screenshots" = "  " ] || [[ "$chosen_screenshots" == *" $1 "* ]]
}

# take_screenshot <name> <window> <seconds to wait> [launch arguments…]: the window titled <window>,
# or the largest one when it is "main", with any sheet on it. The flag without a value comes last:
# AppKit reads "-name value" pairs, and would take the next argument for its value.
take_screenshot() {
  local name=$1 window_title=$2 seconds=$3
  shift 3
  if ! is_chosen "$name"; then
    return
  fi
  AKARUI_SAMPLE_BACKUP="$sample_backup" "$app" -AppleLanguages "(en)" -AppleLocale en_US \
    -AppleInterfaceStyle "$appearance" "$@" -AkaruiFreshProgress >/dev/null 2>&1 &
  app_process=$!
  sleep "$seconds"

  local windows window_number
  windows=$(swift "$repository_root/tools/screenshots/WindowNumbers.swift" "$app_process")
  if [ "$window_title" = main ]; then
    # Select the main window rather than a smaller sheet.
    window_number=$(echo "$windows" | awk -F'\t' '{ print $2 * $3 "\t" $1 }' | sort -nr | head -1 | cut -f2)
  else
    window_number=$(echo "$windows" | awk -F'\t' -v title="$window_title" '$4 == title { print $1; exit }')
  fi
  if [ -z "$window_number" ]; then
    echo "Could not find $window_title in the sample process for $name." >&2
    return 1
  fi
  screencapture -x -o -l "$window_number" "$output_folder/mac-$name.png"
  sips -Z 1600 "$output_folder/mac-$name.png" >/dev/null
  echo "mac-$name.png"

  stop_sample
}

appearance=Light
make_sample_backup
build_app
take_screenshot learn main 5
take_screenshot cards main 5 -AkaruiStartPage Cards
take_screenshot character main 6 -AkaruiOpenCharacter 水
take_screenshot lessons main 5 -AkaruiStartPage Lessons
take_screenshot reading main 5 -AkaruiStartPage Reading
# The reader, with 蜘蛛の糸 by Akutagawa: furigana over every kanji the learner has not met.
take_screenshot reader main 6 -AkaruiStartPage Reading -AkaruiOpenReadingText aozora:000092
take_screenshot exercises main 5 -AkaruiStartPage Exercises
take_screenshot progress main 5 -AkaruiStartPage Progress
take_screenshot session main 7 -AkaruiStartSession YES
take_screenshot settings-sound Sound 6 -settings.pane sound -AkaruiOpenSettings YES
if is_chosen progress-dark; then
  appearance=Dark
  make_sample_backup
  take_screenshot progress-dark main 5 -AkaruiStartPage Progress
fi
