#!/bin/bash
# Renders every screen with sample data into docs/screenshots. Needs Python 3 with Pillow.
set -euo pipefail
cd "$(dirname "$0")/.."
swift build
RAW=$(mktemp -d)
trap 'rm -r "$RAW"' EXIT
GEZIRA_SNAPSHOT="$RAW/snap" .build/debug/Gezira
# The live run opens the real island for about two minutes, for the parts that need the window server.
GEZIRA_SELFTEST="$RAW/live" .build/debug/Gezira
python3 docs/trim-screenshots.py "$RAW" docs/screenshots
