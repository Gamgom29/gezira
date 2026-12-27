#!/bin/bash
# Builds build/Gezira.app for this Mac. UNIVERSAL=1 builds for Apple silicon and Intel and needs full Xcode.
set -euo pipefail
cd "$(dirname "$0")"
FLAGS=(-c release)
if [ "${UNIVERSAL:-0}" = 1 ]; then FLAGS+=(--arch arm64 --arch x86_64); fi
swift build "${FLAGS[@]}"
APP=build/Gezira.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
if [ ! -f Resources/AppIcon.icns ]; then
  swift Resources/make-brand.swift
fi
cp "$(swift build "${FLAGS[@]}" --show-bin-path)/Gezira" "$APP/Contents/MacOS/"
cp Resources/Info.plist "$APP/Contents/"
cp Resources/AppIcon.icns "$APP/Contents/Resources/"
cp -R Resources/Fonts "$APP/Contents/Resources/"
codesign --force --sign - "$APP"
echo "Built $APP"
