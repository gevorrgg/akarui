#!/bin/sh
# Builds Akarui and starts it: scripts/run.sh macos, ios, linux, web or android.
# Without a name: the app for this computer.
set -eu
cd "$(dirname "$0")/.."

if ! command -v node >/dev/null; then
  echo "Node.js is missing: install it from https://nodejs.org/" >&2
  exit 1
fi

exec node scripts/run.ts "$@"
